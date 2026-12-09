namespace TourneyHub.Rating.Api.Domain;

/// <summary>
/// Рейтинг Эло по правилам, близким к FIDE:
/// E = 1 / (1 + 10^((Rb - Ra) / 400)),  R' = R + K * (S - E).
/// </summary>
public static class EloCalculator
{
    public const int InitialRating = 1500;
    public const int ProvisionalGames = 30;
    public const int MasterThreshold = 2400;

    public static double ExpectedScore(int rating, int opponentRating) =>
        1.0 / (1.0 + Math.Pow(10, (opponentRating - rating) / 400.0));

    /// <summary>40 — новичок (меньше 30 партий), 10 — рейтинг от 2400, иначе 20.</summary>
    public static int KFactor(int rating, int gamesPlayed) =>
        gamesPlayed < ProvisionalGames ? 40
        : rating >= MasterThreshold ? 10
        : 20;

    public static int Delta(int rating, int opponentRating, int gamesPlayed, double score) =>
        (int)Math.Round(
            KFactor(rating, gamesPlayed) * (score - ExpectedScore(rating, opponentRating)),
            MidpointRounding.AwayFromZero);

    public static (int DeltaA, int DeltaB) Calculate(
        int ratingA, int gamesA, int ratingB, int gamesB, MatchOutcome outcome)
    {
        var scoreA = ScoreOfA(outcome);
        return (
            Delta(ratingA, ratingB, gamesA, scoreA),
            Delta(ratingB, ratingA, gamesB, 1 - scoreA));
    }

    public static double ScoreOfA(MatchOutcome outcome) => outcome switch
    {
        MatchOutcome.PlayerAWins => 1.0,
        MatchOutcome.PlayerBWins => 0.0,
        MatchOutcome.Draw => 0.5,
        _ => throw new ArgumentOutOfRangeException(nameof(outcome), outcome, null)
    };
}