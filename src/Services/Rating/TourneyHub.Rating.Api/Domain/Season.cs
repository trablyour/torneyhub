namespace TourneyHub.Rating.Api.Domain;

public class Season
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    public bool IsActiveOn(DateOnly date) => StartsOn <= date && date <= EndsOn;
}