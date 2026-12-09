using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TourneyHub.Rating.Api.Application;
using TourneyHub.Rating.Api.Dtos;

namespace TourneyHub.Rating.Api.Controllers;

[ApiController]
[Route("api/ratings")]
[Authorize]
public sealed class RatingsController(RatingService ratings) : ControllerBase
{
    private const int MaxPlayers = 128;

    /// <summary>Рейтинги списка игроков: ?playerIds=id1,id2,... Используется для посева в Tournaments.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PlayerRatingShortDto>>> GetMany(
        [FromQuery] string playerIds,
        [FromQuery] Guid? seasonId,
        CancellationToken ct)
    {
        var ids = new List<Guid>();
        foreach (var part in playerIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Guid.TryParse(part, out var id))
            {
                ModelState.AddModelError(nameof(playerIds), $"Некорректный идентификатор: {part}");
                return ValidationProblem(ModelState);
            }

            ids.Add(id);
        }

        if (ids.Count is 0 or > MaxPlayers)
        {
            ModelState.AddModelError(nameof(playerIds), $"Нужно от 1 до {MaxPlayers} идентификаторов.");
            return ValidationProblem(ModelState);
        }

        return Ok(await ratings.GetRatingsAsync(ids, seasonId, ct));
    }

    [HttpGet("leaderboard")]
    public async Task<IReadOnlyList<LeaderboardEntryDto>> GetLeaderboard(
        [FromQuery] Guid? seasonId,
        [FromQuery, Range(1, 100)] int top = 20,
        CancellationToken ct = default) =>
        await ratings.GetLeaderboardAsync(seasonId, top, ct);

    [HttpGet("players/{playerId:guid}")]
    public async Task<ActionResult<PlayerRatingDto>> GetPlayer(
        Guid playerId,
        [FromQuery, Range(1, 200)] int historyTake = 50,
        CancellationToken ct = default)
    {
        var player = await ratings.GetPlayerAsync(playerId, historyTake, ct);
        if (player is null)
        {
            return NotFound();
        }

        return player;
    }
}