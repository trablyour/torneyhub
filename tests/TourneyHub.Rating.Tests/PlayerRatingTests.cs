using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

public class PlayerRatingTests
{
    [Theory]
    [InlineData(1.0)]
    [InlineData(0.5)]
    [InlineData(0.0)]
    public void Revert_restores_state_after_apply(double score)
    {
        var rating = new PlayerRating { Value = 1600, GamesPlayed = 10, Wins = 5, Draws = 2, Losses = 3 };

        rating.Apply(15, score);
        rating.Revert(15, score);

        Assert.Equal(1600, rating.Value);
        Assert.Equal(10, rating.GamesPlayed);
        Assert.Equal((5, 2, 3), (rating.Wins, rating.Draws, rating.Losses));
    }

    [Fact]
    public void Apply_counts_win_draw_and_loss()
    {
        var rating = new PlayerRating();

        rating.Apply(20, 1.0);
        rating.Apply(0, 0.5);
        rating.Apply(-15, 0.0);

        Assert.Equal(1505, rating.Value);
        Assert.Equal(3, rating.GamesPlayed);
        Assert.Equal((1, 1, 1), (rating.Wins, rating.Draws, rating.Losses));
    }
}