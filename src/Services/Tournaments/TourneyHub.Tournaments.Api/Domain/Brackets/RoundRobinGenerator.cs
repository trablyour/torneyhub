namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>
/// Круговая система методом круга (таблицы Бергера): первый участник неподвижен, остальные
/// сдвигаются на одну позицию каждый тур. При нечётном числе участников в каждом туре один отдыхает (bye).
/// </summary>
public static class RoundRobinGenerator
{
    public static IReadOnlyList<Pairing> Generate(IReadOnlyList<Entrant> entrants)
    {
        if (entrants.Count < 2)
        {
            throw new BracketException("Для турнира нужно минимум два участника.");
        }

        var circle = entrants.OrderBy(e => e.Seed).Select(e => (Guid?)e.PlayerId).ToList();
        if (circle.Count % 2 == 1)
        {
            circle.Add(null); // «пустой» участник: кто играет с ним — отдыхает
        }

        var n = circle.Count;
        var pairings = new List<Pairing>();

        for (var round = 1; round <= n - 1; round++)
        {
            for (var i = 0; i < n / 2; i++)
            {
                var a = circle[i];
                var b = circle[n - 1 - i];

                // Неподвижный участник чередует сторону, чтобы не быть всегда игроком A
                if (i == 0 && round % 2 == 0)
                {
                    (a, b) = (b, a);
                }

                if (a is null)
                {
                    (a, b) = (b, a);
                }

                pairings.Add(b is null
                    ? Pairing.Bye(round, i, a!.Value)
                    : Pairing.Game(round, i, a!.Value, b.Value));
            }

            // Поворот: последний встаёт на место второго, первый остаётся на месте
            var last = circle[n - 1];
            circle.RemoveAt(n - 1);
            circle.Insert(1, last);
        }

        return pairings;
    }

    public static int RoundsCount(int participants) => participants % 2 == 0 ? participants - 1 : participants;
}