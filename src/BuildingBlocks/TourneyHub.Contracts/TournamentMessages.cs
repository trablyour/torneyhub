namespace TourneyHub.Contracts;

/// <summary>Пара, для которой нужно создать матч. Id матча = PairingId.</summary>
public sealed record ScheduledPairing(
    Guid PairingId,
    Guid PlayerAId,
    string PlayerAName,
    Guid PlayerBId,
    string PlayerBName);

/// <summary>Появились пары с известными соперниками. Tournaments → Matches, Feed.</summary>
public sealed record RoundCreated(
    Guid TournamentId,
    string TournamentName,
    Guid? SeasonId,
    Guid OrganizerId,
    int RoundNumber,
    bool AllowDraws,
    IReadOnlyList<ScheduledPairing> Pairings);

/// <summary>Турнир запущен. Tournaments → Feed.</summary>
public sealed record TournamentStarted(Guid TournamentId, string TournamentName, string Format, int ParticipantsCount);

/// <summary>Турнир завершён. Tournaments → Feed.</summary>
public sealed record TournamentCompleted(Guid TournamentId, string TournamentName, Guid WinnerId, string WinnerName);

/// <summary>Команда: записать результат матча в сетку. Saga → Tournaments.</summary>
public sealed record AdvanceBracket(Guid MatchId, Guid TournamentId, Guid PairingId, int ScoreA, int ScoreB);

/// <summary>Результат записан в сетку. Tournaments → Saga.</summary>
public sealed record BracketAdvanced(Guid MatchId, Guid TournamentId);

/// <summary>Результат нельзя записать (турнир отменён, конфликт с сеткой). Tournaments → Saga, запускает компенсацию.</summary>
public sealed record BracketAdvanceFailed(Guid MatchId, Guid TournamentId, string Reason);