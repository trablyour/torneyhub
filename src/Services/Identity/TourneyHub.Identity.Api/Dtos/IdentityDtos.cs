using System.ComponentModel.DataAnnotations;

namespace TourneyHub.Identity.Api.Dtos;

public sealed record RegisterRequest(
    [Required, StringLength(32, MinimumLength = 3), RegularExpression("^[a-zA-Z0-9_.-]+$")] string UserName,
    [Required, EmailAddress] string Email,
    [Required, MinLength(8)] string Password,
    [Required, StringLength(50, MinimumLength = 2)] string DisplayName);

public sealed record LoginRequest(
    [Required] string UserName,
    [Required] string Password);

public sealed record UpdateRolesRequest(
    [Required] string[] Roles);

public sealed record UserDto(
    Guid Id,
    string UserName,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles);

public sealed record AuthResponse(
    string AccessToken,
    DateTimeOffset ExpiresAt,
    UserDto User);

public sealed record PlayerDto(
    Guid Id,
    string DisplayName,
    DateTimeOffset RegisteredAt);