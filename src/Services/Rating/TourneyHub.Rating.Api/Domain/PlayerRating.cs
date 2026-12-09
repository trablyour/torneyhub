namespace TourneyHub.Rating.Api.Domain;

public class PlayerRating
{
    /// <summary>SeasonId для общего (несезонного) рейтинга.</summary>
    public static readonly Guid OverallScope = Guid.Empty;

    public Guid PlayerId { get; set; }
    public Guid SeasonId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public int Value { get; set; } = EloCalculator.InitialRating;
    public int GamesPlayed { get; set; }
    public int Wins { get; set; }
    public int Draws { get; set; }
    public int Losses { get; set; }

    /// <summary>Токен оптимистичной блокировки (системный столбец xmin в PostgreSQL).</summary>
    public uint Version { get; set; }

    public void Apply(int delta, double score)
    {
        Value += delta;
        GamesPlayed++;
        CountResult(score, +1);
    }

    public void Revert(int delta, double score)
    {
        Value -= delta;
        GamesPlayed--;
        CountResult(score, -1);
    }

    private void CountResult(double score, int step)
    {
        if (score >= 1)
        {
            Wins += step;
        }
        else if (score <= 0)
        {
            Losses += step;
        }
        else
        {
            Draws += step;
        }
    }
}