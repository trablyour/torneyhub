namespace TourneyHub.Tournaments.Api.Domain.Brackets;

/// <summary>Нарушение правил сетки: недопустимый результат, конфликт с уже записанным и т.п.</summary>
public sealed class BracketException(string message) : Exception(message);