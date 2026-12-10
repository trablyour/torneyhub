using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class SeedingTests
{
    [Fact]
    public void Higher_rating_gets_higher_seed_and_earlier_registration_breaks_ties()
    {
        var start = new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
        var (low, late, early) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var seeds = Seeding.Assign(
        [
            new SeedCandidate(low, 1400, start),
            new SeedCandidate(late, 1600, start.AddMinutes(5)),
            new SeedCandidate(early, 1600, start)
        ]);

        Assert.Equal(new[] { early, late, low }, seeds.Select(s => s.PlayerId));
        Assert.Equal(new[] { 1, 2, 3 }, seeds.Select(s => s.Seed));
    }
}