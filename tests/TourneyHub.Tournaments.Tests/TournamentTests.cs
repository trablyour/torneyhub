using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

public class TournamentTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);
    private static readonly Dictionary<Guid, int> NoRatings = [];

    private static Tournament NewTournament(TournamentFormat format, int players, int max = 16, int? swissRounds = null)
    {
        var tournament = Tournament.Create("Кубок", format, max, swissRounds, null, Guid.NewGuid(), Now);
        for (var seed = 1; seed <= players; seed++)
        {
            tournament.Register(TestData.PlayerId(seed), $"P{seed}", Now.AddMinutes(seed));
        }

        return tournament;
    }

    /// <summary>Играет все назначенные матчи, пока турнир не завершится. Побеждает более высокий посев.</summary>
    private static void PlayUntilFinished(Tournament tournament)
    {
        for (var guard = 0; guard < 1000 && tournament.Status == TournamentStatus.InProgress; guard++)
        {
            var pairing = tournament.Pairings.First(p => p.Status == PairingStatus.Scheduled);
            var aIsStronger = TestData.SeedOf(pairing.PlayerAId) < TestData.SeedOf(pairing.PlayerBId);
            tournament.RecordResult(pairing.Id, aIsStronger ? 2 : 0, aIsStronger ? 0 : 2, Now);
        }
    }

    [Fact]
    public void Registration_rejects_duplicates_and_respects_limit()
    {
        var tournament = NewTournament(TournamentFormat.SingleElimination, players: 2, max: 3);

        Assert.Throws<TournamentRuleException>(() => tournament.Register(TestData.PlayerId(1), "P1", Now));
        tournament.Register(TestData.PlayerId(3), "P3", Now);
        Assert.Throws<TournamentRuleException>(() => tournament.Register(TestData.PlayerId(4), "P4", Now));
    }

    [Fact]
    public void Start_requires_two_participants_and_closes_registration()
    {
        var lonely = NewTournament(TournamentFormat.RoundRobin, players: 1);
        Assert.Throws<TournamentRuleException>(() => lonely.Start(NoRatings, Now));

        var tournament = NewTournament(TournamentFormat.RoundRobin, players: 2);
        tournament.Start(NoRatings, Now);

        Assert.Equal(TournamentStatus.InProgress, tournament.Status);
        Assert.Throws<TournamentRuleException>(() => tournament.Register(TestData.PlayerId(9), "P9", Now));
        Assert.Throws<TournamentRuleException>(() => tournament.Start(NoRatings, Now));
    }

    [Fact]
    public void Start_seeds_by_rating_and_schedules_first_round()
    {
        var tournament = NewTournament(TournamentFormat.SingleElimination, players: 4);
        // Игрок, записавшийся последним, — сильнейший по рейтингу
        var ratings = new Dictionary<Guid, int> { [TestData.PlayerId(4)] = 1900, [TestData.PlayerId(1)] = 1700 };

        var scheduled = tournament.Start(ratings, Now);

        var seedOf = tournament.Participants.ToDictionary(p => p.PlayerId, p => p.Seed);
        Assert.Equal(1, seedOf[TestData.PlayerId(4)]);
        Assert.Equal(2, seedOf[TestData.PlayerId(1)]);
        Assert.Equal(2, scheduled.Count);
        Assert.Equal(1900, tournament.Participants.Single(p => p.PlayerId == TestData.PlayerId(4)).RatingAtStart);
    }

    [Fact]
    public void Single_elimination_ends_with_final_winner()
    {
        var tournament = NewTournament(TournamentFormat.SingleElimination, players: 5);
        tournament.Start(NoRatings, Now);

        PlayUntilFinished(tournament);

        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(TestData.PlayerId(1), tournament.WinnerId);
    }

    [Fact]
    public void Swiss_creates_next_round_after_current_one_and_finishes_after_last()
    {
        var tournament = NewTournament(TournamentFormat.Swiss, players: 6, swissRounds: 3);
        tournament.Start(NoRatings, Now);
        var firstRound = tournament.Pairings.Where(p => p.Round == 1).ToList();

        AdvanceResult last = new([], false);
        foreach (var pairing in firstRound)
        {
            last = tournament.RecordResult(pairing.Id, 1, 0, Now);
        }

        Assert.Equal(3, last.NewlyScheduled.Count);          // 2-й тур появился после последнего матча 1-го
        Assert.All(last.NewlyScheduled, p => Assert.Equal(2, p.Round));

        PlayUntilFinished(tournament);

        Assert.Equal(3, tournament.Pairings.Max(p => p.Round));
        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(tournament.Standings()[0].PlayerId, tournament.WinnerId);
    }

    [Fact]
    public void Round_robin_winner_is_standings_leader()
    {
        var tournament = NewTournament(TournamentFormat.RoundRobin, players: 4);
        tournament.Start(NoRatings, Now);

        PlayUntilFinished(tournament);

        Assert.Equal(TournamentStatus.Completed, tournament.Status);
        Assert.Equal(TestData.PlayerId(1), tournament.WinnerId);
        Assert.Equal(3m, tournament.Standings()[0].Points);
    }

    [Fact]
    public void Result_is_rejected_for_cancelled_tournament_without_changing_bracket()
    {
        var tournament = NewTournament(TournamentFormat.SingleElimination, players: 2);
        var pairing = tournament.Start(NoRatings, Now)[0];
        tournament.Cancel(Now);

        Assert.Throws<TournamentRuleException>(() => tournament.RecordResult(pairing.Id, 2, 0, Now));
        Assert.Equal(PairingStatus.Scheduled, pairing.Status);
    }

    [Fact]
    public void Repeated_result_after_completion_is_ignored()
    {
        var tournament = NewTournament(TournamentFormat.SingleElimination, players: 2);
        var final = tournament.Start(NoRatings, Now)[0];
        var first = tournament.RecordResult(final.Id, 2, 1, Now);

        var repeat = tournament.RecordResult(final.Id, 2, 1, Now);

        Assert.True(first.TournamentCompleted);
        Assert.False(repeat.TournamentCompleted);
        Assert.Empty(repeat.NewlyScheduled);
        Assert.Throws<TournamentRuleException>(() => tournament.RecordResult(final.Id, 0, 2, Now));
    }
}