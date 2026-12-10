using TourneyHub.Tournaments.Api.Domain;

namespace TourneyHub.Tournaments.Api.Dtos;

public static class TournamentMappings
{
    public static TournamentDetailsDto ToDetailsDto(this Tournament t) => new(
        t.Id, t.Name, t.Format, t.Status, t.MaxParticipants, t.Participants.Count, t.SwissRounds, t.SeasonId,
        t.OrganizerId, t.WinnerId, t.CreatedAt,
        t.Participants
            .OrderBy(p => p.Seed ?? int.MaxValue)
            .ThenBy(p => p.RegisteredAt)
            .Select(p => p.ToDto())
            .ToList());

    public static ParticipantDto ToDto(this Participant p) =>
        new(p.PlayerId, p.DisplayName, p.Seed, p.RatingAtStart, p.RegisteredAt);

    public static BracketDto ToBracketDto(this Tournament t) => new(
        t.Id,
        t.Format,
        t.Pairings
            .GroupBy(p => p.Round)
            .OrderBy(g => g.Key)
            .Select(g => new RoundDto(
                g.Key,
                RoundStatus(g.ToList()),
                g.OrderBy(p => p.Position).Select(p => p.ToDto(t)).ToList()))
            .ToList());

    public static IReadOnlyList<StandingDto> ToStandingsDto(this Tournament t) =>
        t.Standings()
            .Select(r => new StandingDto(
                r.Rank, r.PlayerId, t.NameOf(r.PlayerId), r.Points, r.Wins, r.Draws, r.Losses, r.Buchholz))
            .ToList();

    private static PairingDto ToDto(this Pairing p, Tournament t) => new(
        p.Id, p.Position,
        p.PlayerAId, NameOrNull(t, p.PlayerAId),
        p.PlayerBId, NameOrNull(t, p.PlayerBId),
        p.WinnerId, p.ScoreA, p.ScoreB,
        HasMatch(p) ? p.Id : null, // Id матча совпадает с Id пары
        p.Status, p.IsBye);

    private static string? NameOrNull(Tournament t, Guid? playerId) =>
        playerId is null ? null : t.NameOf(playerId.Value);

    private static bool HasMatch(Pairing p) => !p.IsBye && p.Status != PairingStatus.Pending;

    private static string RoundStatus(IReadOnlyCollection<Pairing> round) =>
        round.All(p => p.Status == PairingStatus.Completed) ? "Completed"
        : round.Any(p => p.Status != PairingStatus.Pending) ? "InProgress"
        : "Pending";
}