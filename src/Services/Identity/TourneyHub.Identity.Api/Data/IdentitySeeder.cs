using Microsoft.AspNetCore.Identity;
using TourneyHub.Identity.Api.Domain;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Api.Data;

/// <summary>Роли и демо-пользователи. Id фиксированные, чтобы на них могли опираться сиды других сервисов.</summary>
public static class IdentitySeeder
{
    public const string DemoPassword = "Passw0rd!";

    private sealed record DemoUser(string Id, string UserName, string DisplayName, string[] Roles);

    private static readonly DemoUser[] DemoUsers =
    [
        new("10000000-0000-0000-0000-000000000001", "admin", "Администратор", [AppRoles.Admin]),
        new("10000000-0000-0000-0000-000000000002", "organizer", "Организатор", [AppRoles.Organizer]),
        new("20000000-0000-0000-0000-000000000001", "alice", "Alice", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000002", "bob", "Bob", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000003", "carol", "Carol", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000004", "dave", "Dave", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000005", "eve", "Eve", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000006", "frank", "Frank", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000007", "grace", "Grace", [AppRoles.Player]),
        new("20000000-0000-0000-0000-000000000008", "heidi", "Heidi", [AppRoles.Player])
    ];

    public static async Task SeedAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
        var userManager = services.GetRequiredService<UserManager<AppUser>>();
        var timeProvider = services.GetRequiredService<TimeProvider>();

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new IdentityRole<Guid>(role) { Id = Guid.CreateVersion7() });
            }
        }

        foreach (var demo in DemoUsers)
        {
            if (await userManager.FindByNameAsync(demo.UserName) is not null)
            {
                continue;
            }

            var user = new AppUser
            {
                Id = Guid.Parse(demo.Id),
                UserName = demo.UserName,
                Email = $"{demo.UserName}@tourneyhub.local",
                DisplayName = demo.DisplayName,
                RegisteredAt = timeProvider.GetUtcNow()
            };

            var result = await userManager.CreateAsync(user, DemoPassword);
            if (!result.Succeeded)
            {
                var errors = string.Join("; ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Не удалось создать {demo.UserName}: {errors}");
            }

            await userManager.AddToRolesAsync(user, demo.Roles);
        }
    }
}