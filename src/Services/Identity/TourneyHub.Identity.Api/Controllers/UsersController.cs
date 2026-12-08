using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.JsonWebTokens;
using TourneyHub.Identity.Api.Domain;
using TourneyHub.Identity.Api.Dtos;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize]
public sealed class UsersController(UserManager<AppUser> userManager) : ControllerBase
{
    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await userManager.FindByIdAsync(CurrentUserId().ToString());
        if (user is null)
        {
            return NotFound();
        }

        return await userManager.ToDtoAsync(user);
    }

    [HttpPut("{id:guid}/roles")]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<ActionResult<UserDto>> UpdateRoles(Guid id, UpdateRolesRequest request)
    {
        var error = RoleChangeRules.Validate(CurrentUserId(), id, request.Roles);
        if (error is not null)
        {
            ModelState.AddModelError(nameof(request.Roles), error);
            return ValidationProblem(ModelState);
        }

        var user = await userManager.FindByIdAsync(id.ToString());
        if (user is null)
        {
            return NotFound();
        }

        var current = await userManager.GetRolesAsync(user);
        var toRemove = current.Except(request.Roles).ToList();
        var toAdd = request.Roles.Distinct().Except(current).ToList();

        if (toRemove.Count > 0)
        {
            await userManager.RemoveFromRolesAsync(user, toRemove);
        }

        if (toAdd.Count > 0)
        {
            await userManager.AddToRolesAsync(user, toAdd);
        }

        return await userManager.ToDtoAsync(user);
    }

    private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}