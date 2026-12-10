using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Api.Domain;

public enum TournamentStatus
{
    Registration,
    InProgress,
    Completed,
    Cancelled
}

/// <summary>Нарушение правил турнира: регистрация закрыта, мест нет, турнир уже запущен и т.п.</summary>
public sealed class TournamentRuleException(string message) : Exception(message);

public sealed class Participant
{
    public Guid TournamentId { get; set; }
    public Guid PlayerId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public int? Seed { get; set; }
    public int? RatingAtStart { get; set; }
    public DateTimeOffset RegisteredAt { get; set; }
}

/// <summary>Итог записи результата: пары, которым теперь нужен матч, и завершился ли турнир.</summary>
public sealed record AdvanceResult(IReadOnlyList<Pairing> NewlyScheduled, bool TournamentCompleted);

/// <summary>
/// Агрегат турнира. Все изменения участников и сетки идут через его методы,
/// поэтому правила проверяются в одном месте и тестируются без БД.
/// </summary>
public sealed class Tournament
{
    public const int MinParticipants = 2;
    public const int MaxAllowedParticipants = 128;
    public const int DefaultRating = 1500;

    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public TournamentFormat Format { get; set; }
    public TournamentStatus Status { get; set; }
    public int MaxParticipants { get; set; }
    public int? SwissRounds { get; set; }
    public Guid? SeasonId { get; set; }
    public Guid OrganizerId { get; set; }
    public Guid? WinnerId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }

    /// <summary>Меняется при любом изменении агрегата — чтобы сработала оптимистичная блокировка по xmin.</summary>
    public DateTimeOffset UpdatedAt { get; set; }

    public uint Version { get; set; }
    public List<Participant> Participants { get; set; } = [];
    public List<Pairing> Pairings { get; set; } = [];

    public bool AllowsDraws => Format != TournamentFormat.SingleElimination;

    public static Tournament Create(
        string name, TournamentFormat format, int maxParticipants, int? swissRounds,
        Guid? seasonId, Guid organizerId, DateTimeOffset now)
    {
        var tournament = new Tournament
        {
            Id = Guid.CreateVersion7(),
            OrganizerId = organizerId,
            Status = TournamentStatus.Registration,
            CreatedAt = now
        };

        tournament.ApplySettings(name, format, maxParticipants, swissRounds, seasonId, now);
        return tournament;
    }

    public void UpdateSettings(
        string name, TournamentFormat format, int maxParticipants, int? swissRounds, Guid? seasonId, DateTimeOffset now)
    {
        EnsureStatus(TournamentStatus.Registration, "Изменить турнир можно только до старта.");

        if (maxParticipants < Participants.Count)
        {
            throw new TournamentRuleException("Уже записано больше участников, чем новый лимит.");
        }

        ApplySettings(name, format, maxParticipants, swissRounds, seasonId, now);
    }

    public Participant Register(Guid playerId, string displayName, DateTimeOffset now)
    {
        EnsureStatus(TournamentStatus.Registration, "Регистрация на турнир закрыта.");

        if (Participants.Any(p => p.PlayerId == playerId))
        {
            throw new TournamentRuleException("Игрок уже записан на турнир.");
        }

        if (Participants.Count >= MaxParticipants)
        {
            throw new TournamentRuleException("Свободных мест нет.");
        }

        var participant = new Participant
        {
            TournamentId = Id,
            PlayerId = playerId,
            DisplayName = displayName,
            RegisteredAt = now
        };

        Participants.Add(participant);
        UpdatedAt = now;
        return participant;
    }

    public void Unregister(Guid playerId, DateTimeOffset now)
    {
        EnsureStatus(TournamentStatus.Registration, "После старта отказаться от участия нельзя.");

        var participant = Participants.SingleOrDefault(p => p.PlayerId == playerId)
            ?? throw new TournamentRuleException("Игрок не записан на турнир.");

        Participants.Remove(participant);
        UpdatedAt = now;
    }

    public void Cancel(DateTimeOffset now)
    {
        if (Status is TournamentStatus.Completed or TournamentStatus.Cancelled)
        {
            throw new TournamentRuleException("Турнир уже завершён или отменён.");
        }

        Status = TournamentStatus.Cancelled;
        UpdatedAt = now;
    }

    /// <summary>Посев по рейтингам и генерация сетки.</summary>
    /// <returns>Пары, для которых нужно создать матчи.</returns>
    public IReadOnlyList<Pairing> Start(IReadOnlyDictionary<Guid, int> ratings, DateTimeOffset now)
    {
        EnsureStatus(TournamentStatus.Registration, "Турнир уже запущен или завершён.");

        if (Participants.Count < MinParticipants)
        {
            throw new TournamentRuleException("Для старта нужно минимум два участника.");
        }

        int RatingOf(Guid playerId) => ratings.GetValueOrDefault(playerId, DefaultRating);

        var entrants = Seeding.Assign(Participants.Select(p =>
            new SeedCandidate(p.PlayerId, RatingOf(p.PlayerId), p.RegisteredAt)));

        foreach (var entrant in entrants)
        {
            var participant = Participants.Single(p => p.PlayerId == entrant.PlayerId);
            participant.Seed = entrant.Seed;
            participant.RatingAtStart = RatingOf(entrant.PlayerId);
        }

        if (Format == TournamentFormat.Swiss)
        {
            SwissRounds ??= SwissPairing.DefaultRounds(Participants.Count);
        }

        var pairings = Format switch
        {
            TournamentFormat.SingleElimination => SingleEliminationGenerator.Generate(entrants),
            TournamentFormat.RoundRobin => RoundRobinGenerator.Generate(entrants),
            TournamentFormat.Swiss => SwissPairing.FirstRound(entrants),
            _ => throw new TournamentRuleException($"Неизвестный формат {Format}.")
        };

        AddPairings(pairings);
        Status = TournamentStatus.InProgress;
        UpdatedAt = now;

        return pairings.Where(p => p.Status == PairingStatus.Scheduled).ToList();
    }

    /// <summary>
    /// Записывает результат матча, продвигает сетку, создаёт следующий тур швейцарки
    /// и завершает турнир, если всё сыграно. Повтор уже записанного результата ничего не меняет.
    /// </summary>
    public AdvanceResult RecordResult(Guid pairingId, int gamesA, int gamesB, DateTimeOffset now)
    {
        if (Status == TournamentStatus.Completed && IsAlreadyRecorded(pairingId, gamesA, gamesB))
        {
            return new AdvanceResult([], TournamentCompleted: false);
        }

        EnsureStatus(TournamentStatus.InProgress, "Турнир не проводится — результат не может быть записан.");

        var newlyScheduled = BracketProgress
            .RecordResult(Pairings, pairingId, gamesA, gamesB, AllowsDraws)
            .ToList();

        if (Format == TournamentFormat.Swiss)
        {
            var round = Pairings.Max(p => p.Round);
            if (BracketProgress.IsRoundCompleted(Pairings, round) && round < SwissRounds)
            {
                var nextRound = SwissPairing.NextRound(round + 1, Entrants(), Pairings);
                AddPairings(nextRound);
                newlyScheduled.AddRange(nextRound.Where(p => p.Status == PairingStatus.Scheduled));
            }
        }

        var completed = TryComplete();
        UpdatedAt = now;

        return new AdvanceResult(newlyScheduled, completed);
    }

    public IReadOnlyList<Entrant> Entrants() =>
        Participants
            .Where(p => p.Seed is not null)
            .Select(p => new Entrant(p.PlayerId, p.Seed!.Value))
            .OrderBy(e => e.Seed)
            .ToList();

    public IReadOnlyList<StandingRow> Standings() =>
        StandingsCalculator.Calculate(Entrants(), Pairings, StandingsCalculator.ByePointsFor(Format));

    public string NameOf(Guid playerId) =>
        Participants.SingleOrDefault(p => p.PlayerId == playerId)?.DisplayName ?? string.Empty;

    private bool TryComplete()
    {
        if (Pairings.Count == 0)
        {
            return false;
        }

        var lastRound = Pairings.Max(p => p.Round);
        var allPlayed = Pairings.All(p => p.Status == PairingStatus.Completed);

        Guid? winner = Format switch
        {
            TournamentFormat.SingleElimination => Pairings.Single(p => p.Round == lastRound).WinnerId,
            TournamentFormat.RoundRobin when allPlayed => Standings()[0].PlayerId,
            TournamentFormat.Swiss when allPlayed && lastRound >= SwissRounds => Standings()[0].PlayerId,
            _ => null
        };

        if (winner is null)
        {
            return false;
        }

        WinnerId = winner;
        Status = TournamentStatus.Completed;
        return true;
    }

    private bool IsAlreadyRecorded(Guid pairingId, int gamesA, int gamesB)
    {
        var pairing = Pairings.SingleOrDefault(p => p.Id == pairingId);
        if (pairing is not { Status: PairingStatus.Completed })
        {
            return false;
        }

        var scoreA = gamesA > gamesB ? 1m : gamesA < gamesB ? 0m : 0.5m;
        return pairing.ScoreA == scoreA;
    }

    private void AddPairings(IEnumerable<Pairing> pairings)
    {
        foreach (var pairing in pairings)
        {
            pairing.TournamentId = Id;
            Pairings.Add(pairing);
        }
    }

    private void ApplySettings(
        string name, TournamentFormat format, int maxParticipants, int? swissRounds, Guid? seasonId, DateTimeOffset now)
    {
        if (maxParticipants is < MinParticipants or > MaxAllowedParticipants)
        {
            throw new TournamentRuleException($"Лимит участников — от {MinParticipants} до {MaxAllowedParticipants}.");
        }

        if (swissRounds is not null && format != TournamentFormat.Swiss)
        {
            throw new TournamentRuleException("Число туров задаётся только для швейцарской системы.");
        }

        if (swissRounds is < 1)
        {
            throw new TournamentRuleException("Число туров должно быть положительным.");
        }

        Name = name.Trim();
        Format = format;
        MaxParticipants = maxParticipants;
        SwissRounds = swissRounds;
        SeasonId = seasonId;
        UpdatedAt = now;
    }

    private void EnsureStatus(TournamentStatus expected, string message)
    {
        if (Status != expected)
        {
            throw new TournamentRuleException(message);
        }
    }
}