using System.ComponentModel.DataAnnotations;

namespace TourneyHub.Rating.Api.Dtos;

public sealed record PlayerRatingShortDto(Guid PlayerId, int Rating);

public sealed record RatingValueDto(
    Guid? SeasonId, int Value, int GamesPlayed, int Wins, int Draws, int Losses);

public sealed record RatingChangeDto(
    Guid MatchId, Guid? SeasonId, int Before, int After, int Delta, bool Reverted, DateTimeOffset CreatedAt);

public sealed record PlayerRatingDto(
    Guid PlayerId,
    string DisplayName,
    RatingValueDto Overall,
    RatingValueDto? CurrentSeason,
    IReadOnlyList<RatingChangeDto> History);

public sealed record LeaderboardEntryDto(
    int Rank, Guid PlayerId, string DisplayName, int Rating, int GamesPlayed, int Wins, int Draws, int Losses);

public sealed record SeasonDto(Guid Id, string Name, DateOnly StartsOn, DateOnly EndsOn, bool IsActive);

public sealed record CreateSeasonRequest(
    [Required, StringLength(50, MinimumLength = 3)] string Name,
    DateOnly StartsOn,
    DateOnly EndsOn);