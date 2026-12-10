namespace TourneyHub.Tournaments.Api.Domain.Brackets;

public sealed record StandingRow(
    int Rank, Guid PlayerId, decimal Points, int Wins, int Draws, int Losses, decimal Buchholz);

/// <summary>
/// Турнирная таблица: очки (победа 1, ничья 0.5, bye — по правилам формата),
/// тай-брейки — коэффициент Бухгольца (сумма очков соперников), число побед, номер посева.
/// </summary>
public static class StandingsCalculator
{
    public static decimal ByePointsFor(TournamentFormat format) =>
        format == TournamentFormat.Swiss ? SwissPairing.ByePoints : 0m;

    public static IReadOnlyList<StandingRow> Calculate(
        IReadOnlyList<Entrant> entrants, IEnumerable<Pairing> pairings, decimal byePoints)
    {
        var stats = entrants.ToDictionary(e => e.PlayerId, _ => new Stats());
        var opponents = entrants.ToDictionary(e => e.PlayerId, _ => new List<Guid>());

        foreach (var p in pairings.Where(p => p.Status == PairingStatus.Completed))
        {
            if (p.IsBye)
            {
                stats[p.PlayerAId!.Value].Points += byePoints;
                continue;
            }

            var (a, b) = (p.PlayerAId!.Value, p.PlayerBId!.Value);
            stats[a].Add(p.ScoreA!.Value, p.ScoreB!.Value);
            stats[b].Add(p.ScoreB.Value, p.ScoreA.Value);
            opponents[a].Add(b);
            opponents[b].Add(a);
        }

        return entrants
            .Select(e => new
            {
                Entrant = e,
                Stats = stats[e.PlayerId],
                Buchholz = opponents[e.PlayerId].Sum(o => stats[o].Points)
            })
            .OrderByDescending(x => x.Stats.Points)
            .ThenByDescending(x => x.Buchholz)
            .ThenByDescending(x => x.Stats.Wins)
            .ThenBy(x => x.Entrant.Seed)
            .Select((x, index) => new StandingRow(
                index + 1, x.Entrant.PlayerId, x.Stats.Points, x.Stats.Wins, x.Stats.Draws, x.Stats.Losses, x.Buchholz))
            .ToList();
    }

    private sealed class Stats
    {
        public decimal Points { get; set; }
        public int Wins { get; private set; }
        public int Draws { get; private set; }
        public int Losses { get; private set; }

        public void Add(decimal own, decimal opponent)
        {
            Points += own;
            if (own > opponent)
            {
                Wins++;
            }
            else if (own < opponent)
            {
                Losses++;
            }
            else
            {
                Draws++;
            }
        }
    }
}