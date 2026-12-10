using TourneyHub.Contracts;
using TourneyHub.Tournaments.Api.Domain;

namespace TourneyHub.Tournaments.Api.Application;

/// <summary>Сборка сообщений из состояния турнира.</summary>
public static class TournamentEvents
{
    public static TournamentStarted Started(Tournament t) =>
        new(t.Id, t.Name, t.Format.ToString(), t.Participants.Count);

    /// <summary>По одному RoundCreated на каждый тур среди новых пар.</summary>
    public static IReadOnlyList<RoundCreated> RoundsCreated(Tournament t, IEnumerable<Pairing> scheduled) =>
        scheduled
            .GroupBy(p => p.Round)
            .OrderBy(g => g.Key)
            .Select(g => new RoundCreated(
                t.Id, t.Name, t.SeasonId, t.OrganizerId, g.Key, t.AllowsDraws,
                g.OrderBy(p => p.Position)
                    .Select(p => new ScheduledPairing(
                        p.Id,
                        p.PlayerAId!.Value, t.NameOf(p.PlayerAId.Value),
                        p.PlayerBId!.Value, t.NameOf(p.PlayerBId.Value)))
                    .ToList()))
            .ToList();

    public static TournamentCompleted Completed(Tournament t) =>
        new(t.Id, t.Name, t.WinnerId!.Value, t.NameOf(t.WinnerId.Value));
}