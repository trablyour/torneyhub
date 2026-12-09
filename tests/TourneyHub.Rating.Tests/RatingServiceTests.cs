using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using TourneyHub.Rating.Api.Application;
using TourneyHub.Rating.Api.Data;
using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

public sealed class RatingServiceTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static RatingService CreateService(RatingDbContext db, IDistributedCache cache) =>
        new(db,
            new DistributedLeaderboardCache(cache, NullLogger<DistributedLeaderboardCache>.Instance),
            new FixedTimeProvider(PostgresFixture.Now),
            NullLogger<RatingService>.Instance);

    private static IDistributedCache NewCache() =>
        new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));

    private static ApplyMatchRequest Match(Guid a, Guid b, MatchOutcome outcome, Guid? seasonId = null) =>
        new(Guid.NewGuid(), a, "A", b, "B", outcome, seasonId);

    [Fact]
    public async Task Apply_updates_overall_and_current_season_ratings()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        await using var db = fixture.CreateDbContext();

        var result = await CreateService(db, NewCache()).ApplyMatchAsync(Match(a, b, MatchOutcome.PlayerAWins));

        Assert.Equal(20, result.DeltaA);
        Assert.Equal(-20, result.DeltaB);

        await using var check = fixture.CreateDbContext();
        var ratingsOfA = await check.PlayerRatings.Where(r => r.PlayerId == a).ToListAsync();
        Assert.Equal(2, ratingsOfA.Count); // общий + сезонный
        Assert.Contains(ratingsOfA, r => r.SeasonId == PostgresFixture.SeasonId);
        Assert.All(ratingsOfA, r => Assert.Equal(1520, r.Value));
    }

    [Fact]
    public async Task Applying_same_match_twice_changes_rating_only_once()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        var request = Match(a, b, MatchOutcome.PlayerAWins);
        await using var db = fixture.CreateDbContext();
        var service = CreateService(db, NewCache());

        await service.ApplyMatchAsync(request);
        var second = await service.ApplyMatchAsync(request);

        Assert.True(second.AlreadyApplied);
        await using var check = fixture.CreateDbContext();
        var overallA = await check.PlayerRatings.SingleAsync(r => r.PlayerId == a && r.SeasonId == PlayerRating.OverallScope);
        Assert.Equal(1520, overallA.Value);
        Assert.Equal(4, await check.RatingChanges.CountAsync(c => c.MatchId == request.MatchId));
    }

    [Fact]
    public async Task Revert_restores_ratings_and_is_idempotent()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        var request = Match(a, b, MatchOutcome.Draw);
        await using var db = fixture.CreateDbContext();
        var service = CreateService(db, NewCache());
        await service.ApplyMatchAsync(request);

        Assert.True(await service.RevertMatchAsync(request.MatchId));
        Assert.False(await service.RevertMatchAsync(request.MatchId));

        await using var check = fixture.CreateDbContext();
        var ratings = await check.PlayerRatings.Where(r => r.PlayerId == a || r.PlayerId == b).ToListAsync();
        Assert.All(ratings, r =>
        {
            Assert.Equal(1500, r.Value);
            Assert.Equal(0, r.GamesPlayed);
        });
        Assert.All(await check.RatingChanges.Where(c => c.MatchId == request.MatchId).ToListAsync(),
            c => Assert.True(c.Reverted));
    }

    [Fact]
    public async Task Leaderboard_cache_is_invalidated_after_new_match()
    {
        var season = Guid.NewGuid(); // отдельная область, чтобы не мешали другие тесты
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        await using var db = fixture.CreateDbContext();
        var service = CreateService(db, NewCache());

        await service.ApplyMatchAsync(Match(a, b, MatchOutcome.PlayerAWins, season));
        var before = await service.GetLeaderboardAsync(season, 10); // попадает в кэш

        await service.ApplyMatchAsync(Match(a, b, MatchOutcome.PlayerBWins, season));
        var after = await service.GetLeaderboardAsync(season, 10);

        Assert.Equal(new[] { a, b }, before.Select(e => e.PlayerId));
        Assert.Equal(new[] { b, a }, after.Select(e => e.PlayerId)); // 1502 против 1498
    }
}