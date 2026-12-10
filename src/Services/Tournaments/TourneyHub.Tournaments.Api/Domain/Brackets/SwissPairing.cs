namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>
/// Швейцарская система: каждый тур игроки с близким числом очков играют друг с другом,
/// без повторных встреч. Туры генерируются по одному — следующий после завершения текущего.
/// </summary>
public static class SwissPairing
{
    public const decimal ByePoints = 1m;

    public static int DefaultRounds(int participants) =>
        participants < 2 ? 0 : (int)Math.Ceiling(Math.Log2(participants));

    /// <summary>Первый тур: верхняя половина посева против нижней (1–5, 2–6, 3–7, 4–8). Bye — слабейшему.</summary>
    public static IReadOnlyList<Pairing> FirstRound(IReadOnlyList<Entrant> entrants)
    {
        if (entrants.Count < 2)
        {
            throw new BracketException("Для турнира нужно минимум два участника.");
        }

        var ordered = entrants.OrderBy(e => e.Seed).Select(e => e.PlayerId).ToList();
        var pairings = new List<Pairing>();

        if (ordered.Count % 2 == 1)
        {
            pairings.Add(Pairing.Bye(1, ordered.Count / 2, ordered[^1]));
            ordered.RemoveAt(ordered.Count - 1);
        }

        var half = ordered.Count / 2;
        for (var i = 0; i < half; i++)
        {
            pairings.Add(Pairing.Game(1, i, ordered[i], ordered[i + half]));
        }

        return pairings.OrderBy(p => p.Position).ToList();
    }

    /// <summary>Следующий тур по результатам всех завершённых пар.</summary>
    public static IReadOnlyList<Pairing> NextRound(int round, IReadOnlyList<Entrant> entrants, IReadOnlyCollection<Pairing> played)
    {
        if (played.Any(p => p.Status != PairingStatus.Completed))
        {
            throw new BracketException("Предыдущий тур ещё не завершён.");
        }

        var points = entrants.ToDictionary(e => e.PlayerId, _ => 0m);
        var hadBye = new HashSet<Guid>();
        var met = new HashSet<(Guid, Guid)>();

        foreach (var p in played)
        {
            if (p.IsBye)
            {
                points[p.PlayerAId!.Value] += ByePoints;
                hadBye.Add(p.PlayerAId.Value);
                continue;
            }

            var (a, b) = (p.PlayerAId!.Value, p.PlayerBId!.Value);
            points[a] += p.ScoreA ?? 0;
            points[b] += p.ScoreB ?? 0;
            met.Add(Key(a, b));
        }

        var ordered = entrants
            .OrderByDescending(e => points[e.PlayerId])
            .ThenBy(e => e.Seed)
            .Select(e => e.PlayerId)
            .ToList();

        var pairings = new List<Pairing>();

        if (ordered.Count % 2 == 1)
        {
            // Bye получает самый слабый по таблице из тех, кто его ещё не получал
            var byePlayer = ordered.LastOrDefault(id => !hadBye.Contains(id));
            if (byePlayer == Guid.Empty)
            {
                byePlayer = ordered[^1];
            }

            ordered.Remove(byePlayer);
            pairings.Add(Pairing.Bye(round, ordered.Count / 2, byePlayer));
        }

        // Сначала строго без повторных встреч; если это невозможно (мало игроков) — допускаем повтор
        var games = PairUp(ordered, met, allowRematch: false) ?? PairUp(ordered, met, allowRematch: true)!;

        pairings.AddRange(games.Select((g, i) => Pairing.Game(round, i, g.A, g.B)));
        return pairings.OrderBy(p => p.Position).ToList();
    }

    /// <summary>Перебор с возвратом: первый свободный игрок берёт ближайшего по таблице допустимого соперника.</summary>
    private static List<(Guid A, Guid B)>? PairUp(IReadOnlyList<Guid> players, HashSet<(Guid, Guid)> met, bool allowRematch)
    {
        if (players.Count == 0)
        {
            return [];
        }

        var first = players[0];
        for (var i = 1; i < players.Count; i++)
        {
            var candidate = players[i];
            if (!allowRematch && met.Contains(Key(first, candidate)))
            {
                continue;
            }

            var rest = players.Where((_, index) => index != 0 && index != i).ToList();
            var tail = PairUp(rest, met, allowRematch);
            if (tail is not null)
            {
                tail.Insert(0, (first, candidate));
                return tail;
            }
        }

        return null;
    }

    private static (Guid, Guid) Key(Guid a, Guid b) => a.CompareTo(b) < 0 ? (a, b) : (b, a);
}