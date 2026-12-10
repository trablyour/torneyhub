namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>Запись результатов и продвижение по сетке.</summary>
public static class BracketProgress
{
    /// <summary>
    /// Записывает результат пары по счёту матча. Идемпотентно: повтор с тем же результатом ничего не меняет.
    /// </summary>
    /// <returns>Пары, у которых после этого стали известны оба соперника (их матчи нужно создать).</returns>
    public static IReadOnlyList<Pairing> RecordResult(
        IList<Pairing> pairings, Guid pairingId, int gamesA, int gamesB, bool allowDraws)
    {
        var pairing = pairings.SingleOrDefault(p => p.Id == pairingId)
            ?? throw new BracketException($"Пара {pairingId} не найдена.");

        if (pairing.IsBye)
        {
            throw new BracketException("У пары с bye нет матча.");
        }

        if (gamesA < 0 || gamesB < 0)
        {
            throw new BracketException("Счёт не может быть отрицательным.");
        }

        if (gamesA == gamesB && !allowDraws)
        {
            throw new BracketException("В этом формате ничья невозможна.");
        }

        var (scoreA, scoreB) = gamesA > gamesB ? (1m, 0m) : gamesA < gamesB ? (0m, 1m) : (0.5m, 0.5m);

        if (pairing.Status == PairingStatus.Completed)
        {
            if (pairing.ScoreA == scoreA && pairing.ScoreB == scoreB)
            {
                return []; // повтор того же результата
            }

            throw new BracketException("Результат пары уже записан и отличается от нового.");
        }

        if (pairing.Status != PairingStatus.Scheduled)
        {
            throw new BracketException("Соперники в паре ещё не определены.");
        }

        // Все проверки — до изменений: при ошибке сетка остаётся нетронутой
        var next = FindNext(pairings, pairing);
        if (next is { Status: PairingStatus.Completed })
        {
            throw new BracketException("Следующий матч уже сыгран — сетку изменить нельзя.");
        }

        pairing.ScoreA = scoreA;
        pairing.ScoreB = scoreB;
        pairing.WinnerId = scoreA > scoreB ? pairing.PlayerAId : scoreB > scoreA ? pairing.PlayerBId : null;
        pairing.Status = PairingStatus.Completed;

        next = MoveWinnerForward(pairings, pairing);
        return next is { Status: PairingStatus.Scheduled } ? [next] : [];
    }

    /// <summary>Олимпийская система: ставит победителя в слот следующей пары.</summary>
    internal static Pairing? MoveWinnerForward(IList<Pairing> pairings, Pairing pairing)
    {
        if (pairing.NextPosition is null || pairing.WinnerId is null)
        {
            return null;
        }

        var next = FindNext(pairings, pairing)!;

        if (next.Status == PairingStatus.Completed)
        {
            throw new BracketException("Следующий матч уже сыгран — сетку изменить нельзя.");
        }

        if (pairing.NextSlot == PairingSlot.A)
        {
            next.PlayerAId = pairing.WinnerId;
        }
        else
        {
            next.PlayerBId = pairing.WinnerId;
        }

        if (next.PlayerAId is not null && next.PlayerBId is not null)
        {
            next.Status = PairingStatus.Scheduled;
        }

        return next;
    }

    private static Pairing? FindNext(IList<Pairing> pairings, Pairing pairing) =>
        pairing.NextPosition is null
            ? null
            : pairings.Single(p => p.Round == pairing.Round + 1 && p.Position == pairing.NextPosition);

    public static bool IsRoundCompleted(IEnumerable<Pairing> pairings, int round) =>
        pairings.Where(p => p.Round == round).All(p => p.Status == PairingStatus.Completed);
}