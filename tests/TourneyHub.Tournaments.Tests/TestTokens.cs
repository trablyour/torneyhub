using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace TourneyHub.Tournaments.Tests;

/// <summary>JWT для тестов — подписан тем же ключом, что задан сервису в TournamentsApiFactory.</summary>
internal static class TestTokens
{
    public const string Key = "integration-tests-signing-key-0123456789";

    public static string Create(Guid userId, string name, params string[] roles)
    {
        var claims = new List<Claim> { new("sub", userId.ToString()), new("name", name) };
        claims.AddRange(roles.Select(role => new Claim("role", role)));

        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "tourneyhub",
            Audience = "tourneyhub",
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddHours(1),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)
        });
    }
}