using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using TourneyHub.Identity.Api.Auth;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Tests;

public class JwtTokenServiceTests
{
    private static readonly JwtOptions Settings = new()
    {
        Issuer = "test-issuer",
        Audience = "test-audience",
        Key = "test-signing-key-0123456789-abcdefghij",
        LifetimeMinutes = 30
    };

    private static JwtTokenService CreateService(TimeProvider time) => new(Options.Create(Settings), time);

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Token_contains_subject_name_roles_issuer_and_audience()
    {
        var userId = Guid.NewGuid();

        var token = CreateService(TimeProvider.System)
            .Create(userId, "alice", "Alice", [AppRoles.Organizer, AppRoles.Player]);

        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Token);
        Assert.Equal(userId.ToString(), jwt.Subject);
        Assert.Equal("Alice", jwt.GetClaim("name").Value);
        Assert.Equal(
            new[] { AppRoles.Organizer, AppRoles.Player },
            jwt.Claims.Where(c => c.Type == "role").Select(c => c.Value));
        Assert.Equal("test-issuer", jwt.Issuer);
        Assert.Contains("test-audience", jwt.Audiences);
    }

    [Fact]
    public void Token_expires_after_configured_lifetime()
    {
        var now = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

        var token = CreateService(new FixedTimeProvider(now))
            .Create(Guid.NewGuid(), "bob", "Bob", [AppRoles.Player]);

        Assert.Equal(now.AddMinutes(30), token.ExpiresAt);
        var jwt = new JsonWebTokenHandler().ReadJsonWebToken(token.Token);
        Assert.Equal(now.AddMinutes(30).UtcDateTime, jwt.ValidTo);
    }

    [Fact]
    public async Task Token_is_valid_only_with_the_signing_key()
    {
        var token = CreateService(TimeProvider.System)
            .Create(Guid.NewGuid(), "carol", "Carol", [AppRoles.Player]).Token;
        var handler = new JsonWebTokenHandler();

        var withRightKey = await handler.ValidateTokenAsync(token, Parameters(Settings.Key));
        var withWrongKey = await handler.ValidateTokenAsync(token, Parameters("another-signing-key-0123456789-abcdef"));

        Assert.True(withRightKey.IsValid);
        Assert.False(withWrongKey.IsValid);
    }

    private static TokenValidationParameters Parameters(string key) => new()
    {
        ValidIssuer = Settings.Issuer,
        ValidAudience = Settings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key))
    };
}