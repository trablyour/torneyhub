using MassTransit;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Messaging;
using TourneyHub.ServiceDefaults;
using TourneyHub.Tournaments.Api.Application;
using TourneyHub.Tournaments.Api.Data;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApiDefaults();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default не задан.");
var ratingUrl = builder.Configuration["Services:Rating"]
    ?? throw new InvalidOperationException("Services:Rating не задан.");

builder.Services.AddDbContext<TournamentsDbContext>(options => options.UseNpgsql(connectionString));
builder.AddMessaging<TournamentsDbContext>(bus => bus.AddConsumers(typeof(Program).Assembly));

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<IRatingClient, RatingClient>(client =>
{
    client.BaseAddress = new Uri(ratingUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddExceptionHandler<DomainExceptionHandler>();

builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"]);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TournamentsDbContext>();
    await db.Database.MigrateAsync();
}

app.UseServiceDefaults();
app.UseApiDefaults();
app.MapHealthEndpoints();

app.Run();

public partial class Program;