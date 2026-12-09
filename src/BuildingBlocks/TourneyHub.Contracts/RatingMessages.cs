namespace TourneyHub.Contracts;

/// <summary>Команда: применить результат матча к рейтингу. Saga → Rating.</summary>
public sealed record ApplyRating(
    Guid MatchId,
    Guid TournamentId,
    Guid? SeasonId,
    Guid PlayerAId,
    string PlayerAName,
    Guid PlayerBId,
    string PlayerBName,
    MatchResult Result);

/// <summary>Команда-компенсация: откатить изменение рейтинга по матчу. Saga → Rating.</summary>
public sealed record RevertRating(Guid MatchId);

/// <summary>Рейтинг по матчу применён (в том числе повторно — идемпотентно). Rating → Saga.</summary>
public sealed record RatingApplied(Guid MatchId, int DeltaA, int DeltaB);

/// <summary>Изменение рейтинга по матчу откачено. Rating → Saga.</summary>
public sealed record RatingReverted(Guid MatchId);

/// <summary>Рейтинги игроков изменились (только при первом применении). Rating → Feed.</summary>
public sealed record RatingChanged(
    Guid MatchId,
    Guid TournamentId,
    Guid PlayerAId,
    string PlayerAName,
    int DeltaA,
    Guid PlayerBId,
    string PlayerBName,
    int DeltaB);