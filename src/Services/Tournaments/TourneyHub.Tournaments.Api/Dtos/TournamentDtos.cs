using System.ComponentModel.DataAnnotations;
using TourneyHub.Tournaments.Api.Domain;

namespace TourneyHub.Tournaments.Api.Dtos;

public sealed record CreateTournamentRequest(
    [Required, StringLength(100, MinimumLength = 3)] string Name,
    TournamentFormat Format,
    [Range(Tournament.MinParticipants, Tournament.MaxAllowedParticipants)] int MaxParticipants,
    [Range(1, 20)] int? SwissRounds,
    Guid? SeasonId);

public sealed record TournamentDto(
    Guid Id, string Name, TournamentFormat Format, TournamentStatus Status,
    int MaxParticipants, int ParticipantsCount, int? SwissRounds, Guid? SeasonId,
    Guid OrganizerId, Guid? WinnerId, DateTimeOffset CreatedAt);

public sealed record ParticipantDto(
    Guid PlayerId, string DisplayName, int? Seed, int? RatingAtStart, DateTimeOffset RegisteredAt);

public sealed record TournamentDetailsDto(
    Guid Id, string Name, TournamentFormat Format, TournamentStatus Status,
    int MaxParticipants, int ParticipantsCount, int? SwissRounds, Guid? SeasonId,
    Guid OrganizerId, Guid? WinnerId, DateTimeOffset CreatedAt,
    IReadOnlyList<ParticipantDto> Participants);

public sealed record TournamentPage(IReadOnlyList<TournamentDto> Items, int Total, int Page, int PageSize);

public sealed record PairingDto(
    Guid Id, int Position,
    Guid? PlayerAId, string? PlayerAName, Guid? PlayerBId, string? PlayerBName,
    Guid? WinnerId, decimal? ScoreA, decimal? ScoreB, Guid? MatchId, PairingStatus Status, bool IsBye);

public sealed record RoundDto(int Number, string Status, IReadOnlyList<PairingDto> Pairings);

public sealed record BracketDto(Guid TournamentId, TournamentFormat Format, IReadOnlyList<RoundDto> Rounds);

public sealed record StandingDto(
    int Rank, Guid PlayerId, string DisplayName, decimal Points, int Wins, int Draws, int Losses, decimal Buchholz);