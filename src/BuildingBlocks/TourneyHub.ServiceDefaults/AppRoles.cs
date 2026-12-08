namespace TourneyHub.ServiceDefaults;

public static class AppRoles
{
    public const string Admin = "Admin";
    public const string Organizer = "Organizer";
    public const string Player = "Player";

    public static readonly IReadOnlyList<string> All = [Admin, Organizer, Player];
}