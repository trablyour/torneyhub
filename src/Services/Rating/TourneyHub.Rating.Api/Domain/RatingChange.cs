namespace TourneyHub.Rating.Api.Domain;

public class RatingChange
{
    public Guid Id { get; set; }
    public Guid MatchId { get; set; }
    public Guid PlayerId { get; set; }
    public Guid SeasonId { get; set; }
    public int Before { get; set; }
    public int After { get; set; }
    public int Delta { get; set; }

    /// <summary>Очки игрока в матче: 1 / 0.5 / 0. Нужны, чтобы корректно откатить счётчики побед.</summary>
    public double Score { get; set; }

    public bool Reverted { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}