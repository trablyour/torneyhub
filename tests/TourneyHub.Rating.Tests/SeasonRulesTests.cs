using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

public class SeasonRulesTests
{
    private static readonly Season Winter = new()
    {
        Name = "Зима",
        StartsOn = new DateOnly(2026, 12, 1),
        EndsOn = new DateOnly(2027, 2, 28)
    };

    [Fact]
    public void End_before_start_is_invalid()
    {
        var result = SeasonRules.Validate(new DateOnly(2027, 5, 1), new DateOnly(2027, 4, 1), []);

        Assert.Equal(SeasonValidation.InvalidDates, result);
    }

    [Fact]
    public void Overlapping_season_is_rejected()
    {
        var result = SeasonRules.Validate(new DateOnly(2027, 2, 15), new DateOnly(2027, 5, 31), [Winter]);

        Assert.Equal(SeasonValidation.Overlaps, result);
    }

    [Fact]
    public void Season_starting_right_after_previous_is_accepted()
    {
        var result = SeasonRules.Validate(new DateOnly(2027, 3, 1), new DateOnly(2027, 5, 31), [Winter]);

        Assert.Equal(SeasonValidation.Ok, result);
    }
}