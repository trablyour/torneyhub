using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TourneyHub.Identity.Api.Auth;
using TourneyHub.Identity.Api.Domain;
using TourneyHub.Identity.Api.Dtos;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Api.Controllers;

[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public sealed class AuthController(
    UserManager<AppUser> userManager,
    ITokenService tokenService,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpPost("register")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Register(RegisterRequest request)
    {
        var user = new AppUser
        {
            Id = Guid.CreateVersion7(),
            UserName = request.UserName,
            Email = request.Email,
            DisplayName = request.DisplayName.Trim(),
            RegisteredAt = timeProvider.GetUtcNow()
        };

        var result = await userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return IdentityErrors(result);
        }

        await userManager.AddToRoleAsync(user, AppRoles.Player);

        return Created($"/api/players/{user.Id}", await CreateResponseAsync(user));
    }

    [HttpPost("login")]
    [ProducesResponseType<AuthResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> Login(LoginRequest request)
    {
        var user = await userManager.FindByNameAsync(request.UserName);
        if (user is null || !await userManager.CheckPasswordAsync(user, request.Password))
        {
            return Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Неверный логин или пароль.");
        }

        return Ok(await CreateResponseAsync(user));
    }

    private async Task<AuthResponse> CreateResponseAsync(AppUser user)
    {
        var dto = await userManager.ToDtoAsync(user);
        var token = tokenService.Create(user.Id, dto.UserName, dto.DisplayName, dto.Roles);
        return new AuthResponse(token.Token, token.ExpiresAt, dto);
    }

    private IActionResult IdentityErrors(IdentityResult result)
    {
        if (result.Errors.Any(e => e.Code.StartsWith("Duplicate", StringComparison.Ordinal)))
        {
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Пользователь с таким логином или e-mail уже существует.");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(error.Code, error.Description);
        }

        return ValidationProblem(ModelState);
    }
}