namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>
/// Олимпийская система. Размер сетки — ближайшая степень двойки; недостающие места — bye,
/// которые достаются сильнейшим посеянным (стандартная расстановка 1–16, 8–9, 4–13 ...).
/// Генерируются все раунды сразу, у каждой пары известно, куда проходит победитель.
/// </summary>
public static class SingleEliminationGenerator
{
    public static IReadOnlyList<Pairing> Generate(IReadOnlyList<Entrant> entrants)
    {
        if (entrants.Count < 2)
        {
            throw new BracketException("Для турнира нужно минимум два участника.");
        }

        var size = BracketSize(entrants.Count);
        var rounds = RoundsCount(entrants.Count);
        var bySeed = entrants.ToDictionary(e => e.Seed, e => e.PlayerId);
        var order = SeedOrder(size);
        var pairings = new List<Pairing>();

        for (var round = 1; round <= rounds; round++)
        {
            var count = size >> round;
            for (var position = 0; position < count; position++)
            {
                var pairing = new Pairing { Round = round, Position = position, Status = PairingStatus.Pending };

                if (round == 1)
                {
                    var playerA = bySeed[order[2 * position]];
                    if (bySeed.TryGetValue(order[2 * position + 1], out var playerB))
                    {
                        pairing = Pairing.Game(round, position, playerA, playerB);
                    }
                    else
                    {
                        pairing = Pairing.Bye(round, position, playerA);
                    }
                }

                if (round < rounds)
                {
                    pairing.NextPosition = position / 2;
                    pairing.NextSlot = position % 2 == 0 ? PairingSlot.A : PairingSlot.B;
                }

                pairings.Add(pairing);
            }
        }

        // Игроки с bye сразу проходят во второй раунд
        foreach (var bye in pairings.Where(p => p.IsBye).ToList())
        {
            BracketProgress.MoveWinnerForward(pairings, bye);
        }

        return pairings;
    }

    public static int BracketSize(int participants)
    {
        var size = 1;
        while (size < participants)
        {
            size *= 2;
        }

        return size;
    }

    public static int RoundsCount(int participants) => (int)Math.Log2(BracketSize(participants));

    /// <summary>Порядок номеров посева в первом раунде: для 8 — [1, 8, 4, 5, 2, 7, 3, 6].</summary>
    public static IReadOnlyList<int> SeedOrder(int size)
    {
        var order = new List<int> { 1, 2 };
        while (order.Count < size)
        {
            var next = order.Count * 2 + 1;
            order = order.SelectMany(seed => new[] { seed, next - seed }).ToList();
        }

        return order;
    }
}