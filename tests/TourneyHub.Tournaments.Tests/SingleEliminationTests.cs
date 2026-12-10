using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class SingleEliminationTests
{
    [Fact]
    public void Eight_players_give_three_rounds_and_seven_pairings()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(8));

        Assert.Equal(7, pairings.Count);
        Assert.Equal(new[] { 4, 2, 1 }, pairings.GroupBy(p => p.Round).OrderBy(g => g.Key).Select(g => g.Count()));
        Assert.Null(pairings.Single(p => p.Round == 3).NextPosition);
    }

    [Fact]
    public void First_round_follows_standard_seeding()
    {
        var firstRound = SingleEliminationGenerator.Generate(TestData.Entrants(8))
            .Where(p => p.Round == 1)
            .OrderBy(p => p.Position)
            .Select(TestData.Seeds);

        // Первый и второй посев могут встретиться только в финале
        Assert.Equal(new[] { (1, 8), (4, 5), (2, 7), (3, 6) }, firstRound);
    }

    [Fact]
    public void With_six_players_top_two_seeds_get_byes_and_start_in_second_round()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(6));

        var byes = pairings.Where(p => p.IsBye).Select(p => TestData.SeedOf(p.PlayerAId)).Order();
        Assert.Equal(new[] { 1, 2 }, byes);

        var secondRound = pairings.Where(p => p.Round == 2).ToList();
        Assert.Contains(TestData.PlayerId(1), secondRound.Select(p => p.PlayerAId ?? Guid.Empty));
        Assert.Contains(TestData.PlayerId(2), secondRound.Select(p => p.PlayerAId ?? Guid.Empty));
        Assert.All(secondRound, p => Assert.Equal(PairingStatus.Pending, p.Status));
    }

    [Fact]
    public void Winner_moves_forward_and_next_match_is_scheduled_when_both_players_known()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(4)).ToList();
        var semiA = pairings.Single(p => p.Round == 1 && p.Position == 0); // 1 vs 4
        var semiB = pairings.Single(p => p.Round == 1 && p.Position == 1); // 2 vs 3

        var afterFirst = BracketProgress.RecordResult(pairings, semiA.Id, 1, 2, allowDraws: false);
        var afterSecond = BracketProgress.RecordResult(pairings, semiB.Id, 3, 0, allowDraws: false);

        Assert.Empty(afterFirst); // финал ещё ждёт второго соперника
        var final = Assert.Single(afterSecond);
        Assert.Equal((4, 2), TestData.Seeds(final));
        Assert.Equal(PairingStatus.Scheduled, final.Status);
    }

    [Fact]
    public void Draw_is_not_allowed()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(2)).ToList();

        Assert.Throws<BracketException>(() =>
            BracketProgress.RecordResult(pairings, pairings[0].Id, 1, 1, allowDraws: false));
    }

    [Fact]
    public void Same_result_twice_is_ignored_but_different_result_is_rejected()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(4)).ToList();
        var semi = pairings.Single(p => p.Round == 1 && p.Position == 0);
        BracketProgress.RecordResult(pairings, semi.Id, 2, 0, allowDraws: false);

        var repeat = BracketProgress.RecordResult(pairings, semi.Id, 2, 1, allowDraws: false);

        Assert.Empty(repeat);
        Assert.Throws<BracketException>(() =>
            BracketProgress.RecordResult(pairings, semi.Id, 0, 2, allowDraws: false));
    }

    [Fact]
    public void Result_cannot_change_after_next_round_is_played()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(4)).ToList();
        TestData.PlayRound(pairings, 1);
        TestData.PlayRound(pairings, 2);

        var semi = pairings.Single(p => p.Round == 1 && p.Position == 0);
        semi.Status = PairingStatus.Scheduled; // имитируем попытку переиграть полуфинал

        Assert.Throws<BracketException>(() =>
            BracketProgress.RecordResult(pairings, semi.Id, 0, 2, allowDraws: false));
    }

    [Fact]
    public void Top_seed_wins_whole_bracket_of_eleven_players()
    {
        var pairings = SingleEliminationGenerator.Generate(TestData.Entrants(11)).ToList();

        for (var round = 1; round <= SingleEliminationGenerator.RoundsCount(11); round++)
        {
            TestData.PlayRound(pairings, round);
        }

        Assert.Equal(4, SingleEliminationGenerator.RoundsCount(11));
        Assert.All(pairings, p => Assert.Equal(PairingStatus.Completed, p.Status));
        Assert.Equal(TestData.PlayerId(1), pairings.Single(p => p.Round == 4).WinnerId);
    }
}