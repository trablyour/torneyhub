using MassTransit;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Rating.Api.Application;
using TourneyHub.Rating.Api.Data;
using TourneyHub.ServiceDefaults;
using TourneyHub.Messaging;


var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApiDefaults();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default не задан.");
var redisConnectionString = builder.Configuration["Redis:ConnectionString"]
    ?? throw new InvalidOperationException("Redis:ConnectionString не задан.");

builder.Services.AddDbContext<RatingDbContext>(options => options.UseNpgsql(connectionString));
builder.AddMessaging<RatingDbContext>(bus => bus.AddConsumers(typeof(Program).Assembly));
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnectionString;
    options.InstanceName = "tourneyhub:";
});

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ILeaderboardCache, DistributedLeaderboardCache>();
builder.Services.AddScoped<RatingService>();

builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"])
    .AddRedis(redisConnectionString, name: "redis", tags: ["ready"]);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<RatingDbContext>();
    await db.Database.MigrateAsync();
    await RatingSeeder.SeedAsync(db, TimeProvider.System);
}

app.UseServiceDefaults();
app.UseApiDefaults();
app.MapHealthEndpoints();

app.Run();

public partial class Program;