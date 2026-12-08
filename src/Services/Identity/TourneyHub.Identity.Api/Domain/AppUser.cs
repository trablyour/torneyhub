using Microsoft.AspNetCore.Identity;

namespace TourneyHub.Identity.Api.Domain;

public class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTimeOffset RegisteredAt { get; set; }
}