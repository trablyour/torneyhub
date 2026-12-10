namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>Участник с номером посева: 1 — сильнейший.</summary>
public sealed record Entrant(Guid PlayerId, int Seed);

public sealed record SeedCandidate(Guid PlayerId, int Rating, DateTimeOffset RegisteredAt);

public static class Seeding
{
    /// <summary>Посев по рейтингу; при равенстве выше тот, кто раньше записался.</summary>
    public static IReadOnlyList<Entrant> Assign(IEnumerable<SeedCandidate> candidates) =>
        candidates
            .OrderByDescending(c => c.Rating)
            .ThenBy(c => c.RegisteredAt)
            .ThenBy(c => c.PlayerId)
            .Select((c, index) => new Entrant(c.PlayerId, index + 1))
            .ToList();
}