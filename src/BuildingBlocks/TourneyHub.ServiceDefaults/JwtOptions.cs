namespace TourneyHub.ServiceDefaults;

public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "tourneyhub";
    public string Audience { get; set; } = "tourneyhub";

    // Ключ подписи HS256, минимум 32 символа. Передаётся через переменную окружения Jwt__Key.
    public string Key { get; set; } = string.Empty;

    public int LifetimeMinutes { get; set; } = 60;
}