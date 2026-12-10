using MassTransit;
using MassTransit.DependencyInjection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.PostgreSql;
using TourneyHub.Tournaments.Api.Application;

namespace TourneyHub.Tournaments.Tests;

/// <summary>Сервис поверх настоящего PostgreSQL; RabbitMQ — in-memory, Rating — подмена.</summary>
public sealed class TournamentsApiFactory : WebApplicationFactory<Program>
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public TournamentsApiFactory()
    {
        _postgres.StartAsync().GetAwaiter().GetResult();
    }

    public FakeRatingClient Ratings { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", _postgres.GetConnectionString());
        builder.UseSetting("Jwt:Key", TestTokens.Key);
        builder.UseSetting("Services:Rating", "http://rating.test");

        builder.ConfigureTestServices(services =>
        {
            // Outbox у обработчиков в тестах отключён: с in-memory шиной его доставка не видна тестовой обвязке.
            // Тесты проверяют логику обработчика; доставку через Outbox проверяем сквозным прогоном с RabbitMQ.
            services.RemoveAll<Bind<IBus, IConfigureReceiveEndpoint>>();
            services.AddMassTransitTestHarness();
            services.AddSingleton<IRatingClient>(Ratings);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            _postgres.DisposeAsync().AsTask().GetAwaiter().GetResult();
        }
    }
}

public sealed class FakeRatingClient : IRatingClient
{
    public Dictionary<Guid, int> Ratings { get; } = [];

    public Task<IReadOnlyDictionary<Guid, int>> GetRatingsAsync(IReadOnlyCollection<Guid> playerIds, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<Guid, int>>(
            playerIds.Where(Ratings.ContainsKey).ToDictionary(id => id, id => Ratings[id]));
}