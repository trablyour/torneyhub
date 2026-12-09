namespace TourneyHub.Contracts;

/// <summary>Зарегистрирован новый игрок. Identity → Rating.</summary>
public sealed record PlayerRegistered(Guid PlayerId, string DisplayName, DateTimeOffset RegisteredAt);