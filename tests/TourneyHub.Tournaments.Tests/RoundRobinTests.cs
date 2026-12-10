using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class RoundRobinTests
{
    private static IEnumerable<(int, int)> Games(IEnumerable<Pairing> pairings) =>
        pairings.Where(p => !p.IsBye).Select(p =>
        {
            var (a, b) = TestData.Seeds(p);
            return a < b ? (a, b) : (b, a);
        });

    [Fact]
    public void Even_count_everyone_meets_everyone_exactly_once()
    {
        var pairings = RoundRobinGenerator.Generate(TestData.Entrants(6));

        var games = Games(pairings).ToList();
        Assert.Equal(5, pairings.Max(p => p.Round));
        Assert.Equal(15, games.Count);                 // 6 * 5 / 2
        Assert.Equal(15, games.Distinct().Count());    // без повторов
        Assert.DoesNotContain(pairings, p => p.IsBye);
    }

    [Fact]
    public void Odd_count_each_player_rests_exactly_once()
    {
        var pairings = RoundRobinGenerator.Generate(TestData.Entrants(5));

        Assert.Equal(5, pairings.Max(p => p.Round));
        Assert.Equal(10, Games(pairings).Distinct().Count()); // 5 * 4 / 2
        var restCounts = pairings.Where(p => p.IsBye).GroupBy(p => p.PlayerAId).Select(g => g.Count());
        Assert.Equal(new[] { 1, 1, 1, 1, 1 }, restCounts);
    }

    [Fact]
    public void Nobody_plays_twice_in_one_round()
    {
        var pairings = RoundRobinGenerator.Generate(TestData.Entrants(7));

        foreach (var round in pairings.GroupBy(p => p.Round))
        {
            var players = round.SelectMany(p => new[] { p.PlayerAId, p.PlayerBId }).Where(id => id is not null).ToList();
            Assert.Equal(7, players.Count);
            Assert.Equal(7, players.Distinct().Count());
        }
    }
}