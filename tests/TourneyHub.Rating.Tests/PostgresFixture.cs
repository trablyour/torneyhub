using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using TourneyHub.Rating.Api.Data;
using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

/// <summary>Настоящий PostgreSQL в Docker с применёнными миграциями и одним сезоном на весь 2026 год.</summary>
public sealed class PostgresFixture : IDisposable
{
    public static readonly DateTimeOffset Now = new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    public static readonly Guid SeasonId = Guid.Parse("30000000-0000-0000-0000-000000000001");

    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public PostgresFixture()
    {
        _container.StartAsync().GetAwaiter().GetResult();

        using var db = CreateDbContext();
        db.Database.Migrate();
        db.Seasons.Add(new Season
        {
            Id = SeasonId,
            Name = "Тестовый сезон",
            StartsOn = new DateOnly(2026, 1, 1),
            EndsOn = new DateOnly(2026, 12, 31)
        });
        db.SaveChanges();
    }

    public string ConnectionString => _container.GetConnectionString();

    public RatingDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<RatingDbContext>()
            .UseNpgsql(ConnectionString)
            .Options);

    public void Dispose() => _container.DisposeAsync().AsTask().GetAwaiter().GetResult();
}