using Microsoft.AspNetCore.Identity;
using TourneyHub.Identity.Api.Domain;

namespace TourneyHub.Identity.Api.Dtos;

public static class UserMappings
{
    public static async Task<UserDto> ToDtoAsync(this UserManager<AppUser> userManager, AppUser user)
    {
        var roles = await userManager.GetRolesAsync(user);
        return new UserDto(user.Id, user.UserName!, user.Email!, user.DisplayName, roles.Order().ToList());
    }
}