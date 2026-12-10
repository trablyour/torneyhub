using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class SwissTests
{
    private static List<Pairing> PlaySwiss(int players, int rounds)
    {
        var entrants = TestData.Entrants(players);
        var all = SwissPairing.FirstRound(entrants).ToList();
        TestData.PlayRound(all, 1, allowDraws: true);

        for (var round = 2; round <= rounds; round++)
        {
            all.AddRange(SwissPairing.NextRound(round, entrants, all));
            TestData.PlayRound(all, round, allowDraws: true);
        }

        return all;
    }

    [Fact]
    public void Default_rounds_is_log2_rounded_up()
    {
        Assert.Equal(
            new[] { 1, 2, 3, 3, 4 },
            new[] { 2, 4, 5, 8, 9 }.Select(SwissPairing.DefaultRounds));
    }

    [Fact]
    public void First_round_pairs_top_half_with_bottom_half()
    {
        var round = SwissPairing.FirstRound(TestData.Entrants(8)).Select(TestData.Seeds);

        Assert.Equal(new[] { (1, 5), (2, 6), (3, 7), (4, 8) }, round);
    }

    [Fact]
    public void First_round_with_odd_count_gives_bye_to_lowest_seed()
    {
        var round = SwissPairing.FirstRound(TestData.Entrants(5));

        var bye = Assert.Single(round, p => p.IsBye);
        Assert.Equal(5, TestData.SeedOf(bye.PlayerAId));
        Assert.Equal(PairingStatus.Completed, bye.Status);
    }

    [Fact]
    public void Second_round_pairs_players_with_equal_points()
    {
        var all = PlaySwiss(players: 8, rounds: 2);

        var second = all.Where(p => p.Round == 2).Select(TestData.Seeds);

        // После 1-го тура победили 1–4: лидеры играют между собой, проигравшие — между собой
        Assert.Equal(new[] { (1, 2), (3, 4), (5, 6), (7, 8) }, second);
    }

    [Fact]
    public void Full_tournament_has_no_rematches()
    {
        foreach (var players in new[] { 6, 8, 10 })
        {
            var all = PlaySwiss(players, SwissPairing.DefaultRounds(players));

            var games = all.Where(p => !p.IsBye).Select(p =>
            {
                var (a, b) = TestData.Seeds(p);
                return a < b ? (a, b) : (b, a);
            }).ToList();

            Assert.Equal(games.Count, games.Distinct().Count());
        }
    }

    [Fact]
    public void Bye_is_never_given_twice_to_the_same_player()
    {
        var all = PlaySwiss(players: 5, rounds: 4);

        var byePlayers = all.Where(p => p.IsBye).Select(p => p.PlayerAId).ToList();
        Assert.Equal(4, byePlayers.Count);
        Assert.Equal(4, byePlayers.Distinct().Count());
    }

    [Fact]
    public void Next_round_requires_previous_round_to_be_completed()
    {
        var entrants = TestData.Entrants(4);
        var first = SwissPairing.FirstRound(entrants).ToList();

        Assert.Throws<BracketException>(() => SwissPairing.NextRound(2, entrants, first));
    }
}