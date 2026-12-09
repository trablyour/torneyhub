namespace TourneyHub.Rating.Api.Domain;

public enum SeasonValidation
{
    Ok,
    InvalidDates,
    Overlaps
}

public static class SeasonRules
{
    public static SeasonValidation Validate(DateOnly startsOn, DateOnly endsOn, IEnumerable<Season> existing)
    {
        if (endsOn <= startsOn)
        {
            return SeasonValidation.InvalidDates;
        }

        var overlaps = existing.Any(s => startsOn <= s.EndsOn && s.StartsOn <= endsOn);
        return overlaps ? SeasonValidation.Overlaps : SeasonValidation.Ok;
    }
}