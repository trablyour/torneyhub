using TourneyHub.Identity.Api.Domain;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Tests;

public class RoleChangeRulesTests
{
    private static readonly Guid AdminId = Guid.NewGuid();
    private static readonly Guid OtherUserId = Guid.NewGuid();

    [Fact]
    public void Valid_roles_for_another_user_are_accepted()
    {
        Assert.Null(RoleChangeRules.Validate(AdminId, OtherUserId, [AppRoles.Player, AppRoles.Organizer]));
    }

    [Fact]
    public void Empty_role_list_is_rejected()
    {
        Assert.NotNull(RoleChangeRules.Validate(AdminId, OtherUserId, []));
    }

    [Fact]
    public void Unknown_role_is_rejected_and_named_in_error()
    {
        var error = RoleChangeRules.Validate(AdminId, OtherUserId, [AppRoles.Player, "Superuser"]);

        Assert.NotNull(error);
        Assert.Contains("Superuser", error);
    }

    [Fact]
    public void Admin_cannot_remove_own_admin_role()
    {
        Assert.NotNull(RoleChangeRules.Validate(AdminId, AdminId, [AppRoles.Player]));
    }

    [Fact]
    public void Admin_can_change_own_roles_while_keeping_admin()
    {
        Assert.Null(RoleChangeRules.Validate(AdminId, AdminId, [AppRoles.Admin, AppRoles.Organizer]));
    }
}