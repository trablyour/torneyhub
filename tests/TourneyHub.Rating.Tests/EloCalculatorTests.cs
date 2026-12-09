using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

public class EloCalculatorTests
{
    [Fact]
    public void Equal_newcomers_winner_gains_20_and_loser_loses_20()
    {
        var (deltaA, deltaB) = EloCalculator.Calculate(1500, 0, 1500, 0, MatchOutcome.PlayerAWins);

        Assert.Equal(20, deltaA);
        Assert.Equal(-20, deltaB);
    }

    [Fact]
    public void Draw_between_equal_players_changes_nothing()
    {
        var (deltaA, deltaB) = EloCalculator.Calculate(1500, 0, 1500, 0, MatchOutcome.Draw);

        Assert.Equal(0, deltaA);
        Assert.Equal(0, deltaB);
    }

    [Fact]
    public void Underdog_win_gives_more_points_than_favourite_win()
    {
        // 1500 против 1700: ожидаемый результат слабого ≈ 0.24
        var (underdogGain, favouriteLoss) = EloCalculator.Calculate(1500, 0, 1700, 0, MatchOutcome.PlayerAWins);
        var (favouriteGain, _) = EloCalculator.Calculate(1700, 0, 1500, 0, MatchOutcome.PlayerAWins);

        Assert.Equal(30, underdogGain);
        Assert.Equal(-30, favouriteLoss);
        Assert.Equal(10, favouriteGain);
    }

    [Fact]
    public void Draw_with_stronger_opponent_raises_weaker_player()
    {
        var (deltaA, deltaB) = EloCalculator.Calculate(1500, 0, 1700, 0, MatchOutcome.Draw);

        Assert.Equal(10, deltaA);
        Assert.Equal(-10, deltaB);
    }

    [Theory]
    [InlineData(1500, 0, 40)]    // новичок
    [InlineData(2500, 5, 40)]    // новичок важнее высокого рейтинга
    [InlineData(1800, 50, 20)]   // обычный игрок
    [InlineData(2400, 100, 10)]  // мастер
    public void K_factor_depends_on_experience_and_rating(int rating, int games, int expectedK)
    {
        Assert.Equal(expectedK, EloCalculator.KFactor(rating, games));
    }

    [Fact]
    public void Expected_scores_of_both_players_sum_to_one()
    {
        var sum = EloCalculator.ExpectedScore(1620, 1480) + EloCalculator.ExpectedScore(1480, 1620);

        Assert.Equal(1.0, sum, precision: 10);
    }
}