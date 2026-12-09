using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using MassTransit.Testing;
using TourneyHub.Contracts;
using TourneyHub.Identity.Api.Data;
using TourneyHub.Identity.Api.Dtos;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Identity.Tests;

public sealed class IdentityApiTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Register_creates_player_and_returns_token()
    {
        var userName = NewUserName();

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(userName, $"{userName}@test.local", IdentitySeeder.DemoPassword, "Новичок"));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(body);
        Assert.False(string.IsNullOrEmpty(body.AccessToken));
        Assert.Equal(new[] { AppRoles.Player }, body.User.Roles);
    }

    [Fact]
    public async Task Register_publishes_PlayerRegistered_event()
    {
        var userName = NewUserName();

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(userName, $"{userName}@test.local", IdentitySeeder.DemoPassword, "Событийный"));
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();

        var harness = factory.Services.GetTestHarness();
        Assert.True(await harness.Published.Any<PlayerRegistered>(
            x => x.Context.Message.PlayerId == body!.User.Id && x.Context.Message.DisplayName == "Событийный"));
    }

    [Fact]
    public async Task Register_with_taken_username_returns_conflict()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest("alice", "alice2@test.local", IdentitySeeder.DemoPassword, "Alice 2"));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Register_with_short_password_returns_bad_request()
    {
        var userName = NewUserName();

        var response = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(userName, $"{userName}@test.local", "short", "Short"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Login_with_wrong_password_returns_unauthorized()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new LoginRequest("alice", "WrongPass1"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Me_returns_current_user_for_valid_token()
    {
        var login = await LoginAsync("alice");

        var response = await _client.SendAsync(Authorized(HttpMethod.Get, "/api/users/me", login.AccessToken));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var me = await response.Content.ReadFromJsonAsync<UserDto>();
        Assert.Equal("alice", me!.UserName);
    }

    [Fact]
    public async Task Me_without_token_returns_unauthorized()
    {
        var response = await _client.GetAsync("/api/users/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Player_cannot_change_roles()
    {
        var bob = await LoginAsync("bob");

        var response = await _client.SendAsync(Authorized(HttpMethod.Put, $"/api/users/{bob.User.Id}/roles",
            bob.AccessToken, new UpdateRolesRequest([AppRoles.Admin])));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Admin_can_grant_organizer_role()
    {
        var userName = NewUserName();
        var register = await _client.PostAsJsonAsync("/api/auth/register",
            new RegisterRequest(userName, $"{userName}@test.local", IdentitySeeder.DemoPassword, "Будущий организатор"));
        var newUser = (await register.Content.ReadFromJsonAsync<AuthResponse>())!.User;
        var admin = await LoginAsync("admin");

        var response = await _client.SendAsync(Authorized(HttpMethod.Put, $"/api/users/{newUser.Id}/roles",
            admin.AccessToken, new UpdateRolesRequest([AppRoles.Player, AppRoles.Organizer])));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = await response.Content.ReadFromJsonAsync<UserDto>();
        Assert.Contains(AppRoles.Organizer, updated!.Roles);
    }

    private static string NewUserName() => "u" + Guid.NewGuid().ToString("N")[..12];

    private async Task<AuthResponse> LoginAsync(string userName)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login",
            new LoginRequest(userName, IdentitySeeder.DemoPassword));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
    }

    private static HttpRequestMessage Authorized(HttpMethod method, string url, string token, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return request;
    }
}