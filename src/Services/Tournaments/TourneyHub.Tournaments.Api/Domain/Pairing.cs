
namespace TourneyHub.Tournaments.Api.Domain;

public enum PairingStatus
{
    /// <summary>Соперники ещё не определены (олимпийская система, следующие раунды).</summary>
    Pending,

    /// <summary>Оба соперника известны, матч должен быть сыгран.</summary>
    Scheduled,

    /// <summary>Результат зафиксирован (или пара — bye).</summary>
    Completed
}

/// <summary>Куда проходит победитель пары в олимпийской системе.</summary>
public enum PairingSlot
{
    A,
    B
}

/// <summary>
/// Пара в сетке турнира. ScoreA/ScoreB — очки для турнирной таблицы (1 / 0.5 / 0), а не счёт матча.
/// </summary>
public sealed class Pairing
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public Guid TournamentId { get; set; }
    public int Round { get; set; }
    public int Position { get; set; }
    public Guid? PlayerAId { get; set; }
    public Guid? PlayerBId { get; set; }

    /// <summary>Пропуск тура: игрок A проходит без игры, соперника нет.</summary>
    public bool IsBye { get; set; }

    public int? NextPosition { get; set; }
    public PairingSlot? NextSlot { get; set; }
    public Guid? WinnerId { get; set; }
    public decimal? ScoreA { get; set; }
    public decimal? ScoreB { get; set; }
    public Guid? MatchId { get; set; }
    public PairingStatus Status { get; set; }

    public bool Involves(Guid playerId) => PlayerAId == playerId || PlayerBId == playerId;

    internal static Pairing Bye(int round, int position, Guid playerId) => new()
    {
        Round = round,
        Position = position,
        PlayerAId = playerId,
        IsBye = true,
        WinnerId = playerId,
        Status = PairingStatus.Completed
    };

    internal static Pairing Game(int round, int position, Guid playerA, Guid playerB) => new()
    {
        Round = round,
        Position = position,
        PlayerAId = playerA,
        PlayerBId = playerB,
        Status = PairingStatus.Scheduled
    };
}