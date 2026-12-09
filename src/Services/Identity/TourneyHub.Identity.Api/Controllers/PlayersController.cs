using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Identity.Api.Data;
using TourneyHub.Identity.Api.Dtos;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Api.Controllers;

[ApiController]
[Route("api/players")]
[Authorize]
public sealed class PlayersController(AppIdentityDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<PlayerDto>> Search(
        [FromQuery, MaxLength(50)] string? search,
        [FromQuery, Range(1, 100)] int take = 20,
        CancellationToken ct = default)
    {
        var playerRoleId = await db.Roles
            .Where(r => r.Name == AppRoles.Player)
            .Select(r => r.Id)
            .SingleAsync(ct);

        var players =
            from user in db.Users.AsNoTracking()
            join userRole in db.UserRoles on user.Id equals userRole.UserId
            where userRole.RoleId == playerRoleId
            select user;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = $"%{search.Trim()}%";
            players = players.Where(u => EF.Functions.ILike(u.DisplayName, pattern));
        }

        return await players
            .OrderBy(u => u.DisplayName)
            .Take(take)
            .Select(u => new PlayerDto(u.Id, u.DisplayName, u.RegisteredAt))
            .ToListAsync(ct);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PlayerDto>> Get(Guid id, CancellationToken ct)
    {
        var player = await db.Users.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new PlayerDto(u.Id, u.DisplayName, u.RegisteredAt))
            .FirstOrDefaultAsync(ct);

        if (player is null)
        {
            return NotFound();
        }

        return player;
    }
}