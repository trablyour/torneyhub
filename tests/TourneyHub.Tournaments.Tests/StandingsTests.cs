using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class StandingsTests
{
    private static Pairing Played(int round, int seedA, int seedB, decimal scoreA, decimal scoreB) => new()
    {
        Round = round,
        PlayerAId = TestData.PlayerId(seedA),
        PlayerBId = TestData.PlayerId(seedB),
        ScoreA = scoreA,
        ScoreB = scoreB,
        Status = PairingStatus.Completed
    };

    [Fact]
    public void Points_decide_first_and_buchholz_breaks_ties()
    {
        // У 1 и 2 по одной победе, но 2 обыграл сильного соперника (3), а 1 — слабого (5).
        // Так же 5 выше 4: оба без очков, но соперники 5 набрали больше.
        var pairings = new[]
        {
            Played(1, 1, 5, 1, 0),
            Played(1, 2, 3, 1, 0),
            Played(2, 3, 4, 1, 0),
            Played(3, 3, 5, 1, 0)
        };

        var table = StandingsCalculator.Calculate(TestData.Entrants(5), pairings, byePoints: 0);

        Assert.Equal(new[] { 3, 2, 1, 5, 4 }, table.Select(r => TestData.SeedOf(r.PlayerId)));
        var second = table[1];
        Assert.Equal((1m, 1, 0, 0), (second.Points, second.Wins, second.Draws, second.Losses));
        Assert.Equal(2m, second.Buchholz); // единственный соперник (3) набрал 2 очка
        Assert.Equal(0m, table[2].Buchholz);
    }

    [Fact]
    public void Bye_gives_a_point_in_swiss_but_not_in_round_robin()
    {
        var bye = new Pairing { Round = 1, PlayerAId = TestData.PlayerId(1), IsBye = true, Status = PairingStatus.Completed };
        var entrants = TestData.Entrants(1);

        var swiss = StandingsCalculator.Calculate(entrants, [bye], StandingsCalculator.ByePointsFor(TournamentFormat.Swiss));
        var roundRobin = StandingsCalculator.Calculate(entrants, [bye], StandingsCalculator.ByePointsFor(TournamentFormat.RoundRobin));

        Assert.Equal(1m, swiss[0].Points);
        Assert.Equal(0m, roundRobin[0].Points);
        Assert.Equal(0, swiss[0].Wins); // bye — не победа
    }
}