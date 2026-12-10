using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Tests;

internal static class TestData
{
    /// <summary>Участники с посевом 1..count и предсказуемыми Id (последние цифры = номер посева).</summary>
    public static IReadOnlyList<Entrant> Entrants(int count) =>
        Enumerable.Range(1, count).Select(seed => new Entrant(PlayerId(seed), seed)).ToList();

    public static Guid PlayerId(int seed) => Guid.Parse($"00000000-0000-0000-0000-{seed:D12}");

    public static int SeedOf(Guid playerId) => int.Parse(playerId.ToString()[^12..]);

    public static int SeedOf(Guid? playerId) => SeedOf(playerId!.Value);

    /// <summary>Сыграть все назначенные пары тура: всегда побеждает более высокий посев.</summary>
    public static void PlayRound(List<Pairing> pairings, int round, bool allowDraws = false)
    {
        foreach (var p in pairings.Where(p => p.Round == round && p.Status == PairingStatus.Scheduled).ToList())
        {
            var aIsStronger = SeedOf(p.PlayerAId) < SeedOf(p.PlayerBId);
            BracketProgress.RecordResult(pairings, p.Id, aIsStronger ? 2 : 0, aIsStronger ? 0 : 2, allowDraws);
        }
    }

    public static (int, int) Seeds(Pairing p) => (SeedOf(p.PlayerAId), SeedOf(p.PlayerBId));
}