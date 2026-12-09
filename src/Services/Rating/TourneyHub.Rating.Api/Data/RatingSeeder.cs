using Microsoft.EntityFrameworkCore;
using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Api.Data;

public static class RatingSeeder
{
    // Те же Id, что у демо-пользователей в Identity (IdentitySeeder)
    private static readonly (string Id, string Name, int Rating)[] DemoPlayers =
    [
        ("20000000-0000-0000-0000-000000000001", "Alice", 1650),
        ("20000000-0000-0000-0000-000000000002", "Bob", 1600),
        ("20000000-0000-0000-0000-000000000003", "Carol", 1560),
        ("20000000-0000-0000-0000-000000000004", "Dave", 1520),
        ("20000000-0000-0000-0000-000000000005", "Eve", 1480),
        ("20000000-0000-0000-0000-000000000006", "Frank", 1450),
        ("20000000-0000-0000-0000-000000000007", "Grace", 1420),
        ("20000000-0000-0000-0000-000000000008", "Heidi", 1400)
    ];

    public static async Task SeedAsync(RatingDbContext db, TimeProvider timeProvider)
    {
        if (!await db.Seasons.AnyAsync())
        {
            // Активный сезон на 3 месяца от начала текущего месяца — чтобы на демо всегда был текущий сезон
            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            var start = new DateOnly(today.Year, today.Month, 1);
            db.Seasons.Add(new Season
            {
                Id = Guid.CreateVersion7(),
                Name = $"Сезон {start:MM.yyyy}",
                StartsOn = start,
                EndsOn = start.AddMonths(3).AddDays(-1)
            });
        }

        foreach (var (id, name, rating) in DemoPlayers)
        {
            var playerId = Guid.Parse(id);
            var exists = await db.PlayerRatings.AnyAsync(
                r => r.PlayerId == playerId && r.SeasonId == PlayerRating.OverallScope);

            if (!exists)
            {
                db.PlayerRatings.Add(new PlayerRating
                {
                    PlayerId = playerId,
                    SeasonId = PlayerRating.OverallScope,
                    DisplayName = name,
                    Value = rating
                });
            }
        }

        await db.SaveChangesAsync();
    }
}