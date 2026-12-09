using MassTransit;
using MassTransit.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TourneyHub.Contracts;
using TourneyHub.Rating.Api.Application;
using TourneyHub.Rating.Api.Consumers;
using TourneyHub.Rating.Api.Data;
using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Tests;

/// <summary>Обработчики сообщений на in-memory шине MassTransit поверх настоящего PostgreSQL.</summary>
public sealed class RatingConsumersTests(PostgresFixture fixture) : IClassFixture<PostgresFixture>
{
    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private async Task<ServiceProvider> StartBusAsync()
        {
            var services = new ServiceCollection();
            services.AddLogging();
            services.AddDbContext<RatingDbContext>(options => options.UseNpgsql(fixture.ConnectionString));
            services.AddSingleton<TimeProvider>(new FixedTimeProvider(PostgresFixture.Now));
            services.AddDistributedMemoryCache();
            services.AddSingleton<ILeaderboardCache, DistributedLeaderboardCache>();
            services.AddScoped<RatingService>();
            services.AddMassTransitTestHarness(bus =>
            {
                bus.AddConsumer<ApplyRatingConsumer>();
                bus.AddConsumer<RevertRatingConsumer>();

                // Как в проде (TourneyHub.Messaging): при параллельной обработке дубля одна попытка
                // падает на уникальном индексе / xmin, повтор видит сохранённый результат и отвечает саге.
                bus.AddConfigureEndpointsCallback((_, endpoint) =>
                    endpoint.UseMessageRetry(retry => retry.Intervals(50, 100, 200, 500)));
            });

            var provider = services.BuildServiceProvider(validateScopes: true);
            await provider.GetTestHarness().Start();
            return provider;
        }

    private static ApplyRating NewApplyRating() =>
        new(Guid.NewGuid(), Guid.NewGuid(), null,
            Guid.NewGuid(), "Alice", Guid.NewGuid(), "Bob", MatchResult.PlayerAWins);

    [Fact]
    public async Task ApplyRating_publishes_RatingApplied_and_RatingChanged()
    {
        await using var provider = await StartBusAsync();
        var harness = provider.GetTestHarness();
        var command = NewApplyRating();

        await harness.Bus.Publish(command);

        Assert.True(await harness.Published.Any<RatingApplied>(
            x => x.Context.Message.MatchId == command.MatchId && x.Context.Message.DeltaA == 20));
        Assert.True(await harness.Published.Any<RatingChanged>(
            x => x.Context.Message.MatchId == command.MatchId));
    }

    [Fact]
    public async Task Duplicate_ApplyRating_changes_rating_once_but_answers_twice()
    {
        await using var provider = await StartBusAsync();
        var harness = provider.GetTestHarness();
        var command = NewApplyRating();

        await harness.Bus.Publish(command);
        await harness.Bus.Publish(command);
        await harness.InactivityTask;

        Assert.Equal(2, harness.Published.Select<RatingApplied>(x => x.Context.Message.MatchId == command.MatchId).Count());
        Assert.Single(harness.Published.Select<RatingChanged>(x => x.Context.Message.MatchId == command.MatchId));

        await using var db = fixture.CreateDbContext();
        var overallA = await db.PlayerRatings.SingleAsync(
            r => r.PlayerId == command.PlayerAId && r.SeasonId == PlayerRating.OverallScope);
        Assert.Equal(1520, overallA.Value);
    }

    [Fact]
    public async Task RevertRating_restores_rating_and_publishes_RatingReverted()
    {
        await using var provider = await StartBusAsync();
        var harness = provider.GetTestHarness();
        var command = NewApplyRating();
        await harness.Bus.Publish(command);
        Assert.True(await harness.Published.Any<RatingApplied>(x => x.Context.Message.MatchId == command.MatchId));

        await harness.Bus.Publish(new RevertRating(command.MatchId));

        Assert.True(await harness.Published.Any<RatingReverted>(x => x.Context.Message.MatchId == command.MatchId));
        await using var db = fixture.CreateDbContext();
        var overallA = await db.PlayerRatings.SingleAsync(
            r => r.PlayerId == command.PlayerAId && r.SeasonId == PlayerRating.OverallScope);
        Assert.Equal(1500, overallA.Value);
    }
}