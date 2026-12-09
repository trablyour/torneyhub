using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Identity.Api.Auth;
using TourneyHub.Identity.Api.Data;
using TourneyHub.Identity.Api.Domain;
using TourneyHub.ServiceDefaults;
using TourneyHub.Messaging;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddApiDefaults();

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("ConnectionStrings:Default не задан.");

builder.Services.AddDbContext<AppIdentityDbContext>(options => options.UseNpgsql(connectionString));
builder.AddMessaging<AppIdentityDbContext>();

builder.Services
    .AddIdentityCore<AppUser>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
    })
    .AddRoles<IdentityRole<Guid>>()
    .AddEntityFrameworkStores<AppIdentityDbContext>();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<ITokenService, JwtTokenService>();

builder.Services.AddHealthChecks()
    .AddNpgSql(connectionString, name: "postgres", tags: ["ready"]);

var app = builder.Build();

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppIdentityDbContext>();
    await db.Database.MigrateAsync();
    await IdentitySeeder.SeedAsync(scope.ServiceProvider);
}

app.UseServiceDefaults();
app.UseApiDefaults();
app.MapHealthEndpoints();

app.Run();

// Нужен для WebApplicationFactory в интеграционных тестах
public partial class Program;