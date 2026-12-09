using Microsoft.EntityFrameworkCore;
using Npgsql;
using TourneyHub.Rating.Api.Data;
using TourneyHub.Rating.Api.Domain;
using TourneyHub.Rating.Api.Dtos;

namespace TourneyHub.Rating.Api.Application;

public sealed record ApplyMatchRequest(
    Guid MatchId,
    Guid PlayerAId,
    string PlayerAName,
    Guid PlayerBId,
    string PlayerBName,
    MatchOutcome Outcome,
    Guid? SeasonId);

public sealed record MatchRatingResult(Guid MatchId, int DeltaA, int DeltaB, bool AlreadyApplied);

public sealed class RatingService(
    RatingDbContext db,
    ILeaderboardCache cache,
    TimeProvider timeProvider,
    ILogger<RatingService> logger)
{
    private const int MaxAttempts = 3;
    private const int LeaderboardCacheSize = 100;
    private static readonly Guid Overall = PlayerRating.OverallScope;

    /// <summary>Создаёт стартовый общий рейтинг нового игрока (по событию PlayerRegistered).</summary>
    public async Task EnsurePlayerAsync(Guid playerId, string displayName, CancellationToken ct = default)
    {
        var exists = await db.PlayerRatings.AnyAsync(r => r.PlayerId == playerId && r.SeasonId == Overall, ct);
        if (exists)
        {
            return;
        }

        db.PlayerRatings.Add(new PlayerRating { PlayerId = playerId, SeasonId = Overall, DisplayName = displayName });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            db.ChangeTracker.Clear(); // параллельно уже создали — это не ошибка
        }

        await cache.InvalidateAsync(Overall, ct);
    }

    /// <summary>
    /// Применяет результат матча к общему и сезонному рейтингу.
    /// Идемпотентно: повторный вызов для того же матча ничего не меняет.
    /// </summary>
    public async Task<MatchRatingResult> ApplyMatchAsync(ApplyMatchRequest request, CancellationToken ct = default)
    {
        if (request.PlayerAId == request.PlayerBId)
        {
            throw new ArgumentException("Игрок не может играть сам с собой.", nameof(request));
        }

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryApplyAsync(request, ct);
            }
            catch (DbUpdateConcurrencyException) when (attempt < MaxAttempts)
            {
                logger.LogInformation("Конфликт версий при расчёте рейтинга матча {MatchId}, попытка {Attempt}",
                    request.MatchId, attempt);
                db.ChangeTracker.Clear();
            }
            catch (DbUpdateException ex) when (IsUniqueViolation(ex))
            {
                // Параллельный обработчик уже применил этот матч
                db.ChangeTracker.Clear();
                return await ExistingResultAsync(request, ct)
                    ?? throw new InvalidOperationException("Нарушение уникальности без существующих записей.");
            }
        }
    }

    /// <summary>Откатывает изменения рейтинга по матчу (компенсация саги). Идемпотентно.</summary>
    /// <returns>true — откат выполнен, false — откатывать нечего.</returns>
    public async Task<bool> RevertMatchAsync(Guid matchId, CancellationToken ct = default)
    {
        var changes = await db.RatingChanges
            .Where(c => c.MatchId == matchId && !c.Reverted)
            .ToListAsync(ct);

        if (changes.Count == 0)
        {
            return false;
        }

        foreach (var change in changes)
        {
            var rating = await db.PlayerRatings.FindAsync([change.PlayerId, change.SeasonId], ct)
                ?? throw new InvalidOperationException($"Нет рейтинга игрока {change.PlayerId}.");

            rating.Revert(change.Delta, change.Score);
            change.Reverted = true;
        }

        await db.SaveChangesAsync(ct);

        foreach (var scope in changes.Select(c => c.SeasonId).Distinct())
        {
            await cache.InvalidateAsync(scope, ct);
        }

        return true;
    }

    public async Task<Guid?> CurrentSeasonIdAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        return await db.Seasons
            .Where(s => s.StartsOn <= today && today <= s.EndsOn)
            .Select(s => (Guid?)s.Id)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<PlayerRatingShortDto>> GetRatingsAsync(
        IReadOnlyCollection<Guid> playerIds, Guid? seasonId, CancellationToken ct = default)
    {
        var scope = seasonId ?? Overall;
        var found = await db.PlayerRatings.AsNoTracking()
            .Where(r => r.SeasonId == scope && playerIds.Contains(r.PlayerId))
            .ToDictionaryAsync(r => r.PlayerId, r => r.Value, ct);

        return playerIds
            .Distinct()
            .Select(id => new PlayerRatingShortDto(id, found.GetValueOrDefault(id, EloCalculator.InitialRating)))
            .ToList();
    }

    public async Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboardAsync(
        Guid? seasonId, int top, CancellationToken ct = default)
    {
        var scope = seasonId ?? Overall;
        var entries = await cache.GetAsync(scope, ct);

        if (entries is null)
        {
            var rows = await db.PlayerRatings.AsNoTracking()
                .Where(r => r.SeasonId == scope)
                .OrderByDescending(r => r.Value)
                .ThenBy(r => r.DisplayName)
                .Take(LeaderboardCacheSize)
                .ToListAsync(ct);

            entries = rows
                .Select((r, index) => new LeaderboardEntryDto(
                    index + 1, r.PlayerId, r.DisplayName, r.Value, r.GamesPlayed, r.Wins, r.Draws, r.Losses))
                .ToList();

            await cache.SetAsync(scope, entries, ct);
        }

        return entries.Take(top).ToList();
    }

    public async Task<PlayerRatingDto?> GetPlayerAsync(Guid playerId, int historyTake, CancellationToken ct = default)
    {
        var rows = await db.PlayerRatings.AsNoTracking()
            .Where(r => r.PlayerId == playerId)
            .ToListAsync(ct);

        var overall = rows.FirstOrDefault(r => r.SeasonId == Overall);
        if (overall is null)
        {
            return null;
        }

        var currentSeasonId = await CurrentSeasonIdAsync(ct);
        var season = rows.FirstOrDefault(r => r.SeasonId == currentSeasonId);

        var history = await db.RatingChanges.AsNoTracking()
            .Where(c => c.PlayerId == playerId)
            .OrderByDescending(c => c.CreatedAt)
            .Take(historyTake)
            .Select(c => new RatingChangeDto(
                c.MatchId,
                c.SeasonId == Overall ? (Guid?)null : c.SeasonId,
                c.Before, c.After, c.Delta, c.Reverted, c.CreatedAt))
            .ToListAsync(ct);

        return new PlayerRatingDto(
            overall.PlayerId,
            overall.DisplayName,
            ToDto(overall),
            season is null ? null : ToDto(season),
            history);
    }

    private async Task<MatchRatingResult> TryApplyAsync(ApplyMatchRequest request, CancellationToken ct)
    {
        var existing = await ExistingResultAsync(request, ct);
        if (existing is not null)
        {
            return existing;
        }

        var seasonId = request.SeasonId ?? await CurrentSeasonIdAsync(ct);
        Guid[] scopes = seasonId is { } season ? [Overall, season] : [Overall];
        var scoreA = EloCalculator.ScoreOfA(request.Outcome);
        var now = timeProvider.GetUtcNow();
        var (overallDeltaA, overallDeltaB) = (0, 0);

        foreach (var scope in scopes)
        {
            var a = await GetOrCreateAsync(request.PlayerAId, request.PlayerAName, scope, ct);
            var b = await GetOrCreateAsync(request.PlayerBId, request.PlayerBName, scope, ct);

            var (deltaA, deltaB) = EloCalculator.Calculate(a.Value, a.GamesPlayed, b.Value, b.GamesPlayed, request.Outcome);

            AddChange(request.MatchId, a, deltaA, scoreA, scope, now);
            AddChange(request.MatchId, b, deltaB, 1 - scoreA, scope, now);

            if (scope == Overall)
            {
                (overallDeltaA, overallDeltaB) = (deltaA, deltaB);
            }
        }

        await db.SaveChangesAsync(ct);

        foreach (var scope in scopes)
        {
            await cache.InvalidateAsync(scope, ct);
        }

        return new MatchRatingResult(request.MatchId, overallDeltaA, overallDeltaB, AlreadyApplied: false);
    }

    private async Task<MatchRatingResult?> ExistingResultAsync(ApplyMatchRequest request, CancellationToken ct)
    {
        var changes = await db.RatingChanges.AsNoTracking()
            .Where(c => c.MatchId == request.MatchId && c.SeasonId == Overall)
            .ToListAsync(ct);

        if (changes.Count == 0)
        {
            return null;
        }

        return new MatchRatingResult(
            request.MatchId,
            changes.First(c => c.PlayerId == request.PlayerAId).Delta,
            changes.First(c => c.PlayerId == request.PlayerBId).Delta,
            AlreadyApplied: true);
    }

    private async Task<PlayerRating> GetOrCreateAsync(Guid playerId, string displayName, Guid scope, CancellationToken ct)
    {
        var rating = await db.PlayerRatings.FindAsync([playerId, scope], ct);

        if (rating is null)
        {
            // Новый игрок и новый сезон стартуют с 1500
            rating = new PlayerRating { PlayerId = playerId, SeasonId = scope, DisplayName = displayName };
            db.PlayerRatings.Add(rating);
        }
        else if (!string.IsNullOrWhiteSpace(displayName))
        {
            rating.DisplayName = displayName;
        }

        return rating;
    }

    private void AddChange(Guid matchId, PlayerRating rating, int delta, double score, Guid scope, DateTimeOffset now)
    {
        var before = rating.Value;
        rating.Apply(delta, score);

        db.RatingChanges.Add(new RatingChange
        {
            Id = Guid.CreateVersion7(),
            MatchId = matchId,
            PlayerId = rating.PlayerId,
            SeasonId = scope,
            Before = before,
            After = rating.Value,
            Delta = delta,
            Score = score,
            CreatedAt = now
        });
    }

    private static RatingValueDto ToDto(PlayerRating r) => new(
        r.SeasonId == Overall ? null : r.SeasonId,
        r.Value, r.GamesPlayed, r.Wins, r.Draws, r.Losses);

    private static bool IsUniqueViolation(DbUpdateException ex) =>
        ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation };
}