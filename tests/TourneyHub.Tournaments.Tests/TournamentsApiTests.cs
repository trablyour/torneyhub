using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using MassTransit.Testing;
using TourneyHub.Contracts;
using TourneyHub.ServiceDefaults;
using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Dtos;

namespace TourneyHub.Tournaments.Tests;

public sealed class TournamentsApiTests(TournamentsApiFactory factory) : IClassFixture<TournamentsApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly HttpClient _client = factory.CreateClient();

    private sealed record TestUser(Guid Id, string Token);

    private static TestUser NewUser(string name, string role)
    {
        var id = Guid.NewGuid();
        return new TestUser(id, TestTokens.Create(id, name, role));
    }

    [Fact]
    public async Task Player_cannot_create_tournament()
    {
        var player = NewUser("Игрок", AppRoles.Player);

        var response = await SendAsync(HttpMethod.Post, "/api/tournaments", player,
            new CreateTournamentRequest("Самозванец", TournamentFormat.Swiss, 8, null, null));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Start_seeds_by_rating_and_publishes_first_round()
    {
        var organizer = NewUser("Организатор", AppRoles.Organizer);
        var tournament = await CreateTournamentAsync(organizer, TournamentFormat.SingleElimination, maxParticipants: 4);
        var players = await RegisterPlayersAsync(tournament.Id, 4);
        factory.Ratings.Ratings[players[3].Id] = 2000; // записался последним, но сильнейший

        var bracket = await StartAsync(tournament.Id, organizer);

        var firstRound = bracket.Rounds[0].Pairings;
        Assert.Equal(2, firstRound.Count);
        Assert.Equal(players[3].Id, firstRound[0].PlayerAId); // 1-й посев в первой паре

        Assert.True(await WaitForPublishedAsync<TournamentStarted>(m => m.TournamentId == tournament.Id));
        Assert.True(await WaitForPublishedAsync<RoundCreated>(
            m => m.TournamentId == tournament.Id && m.Pairings.Count == 2));
    }

    [Fact]
    public async Task Only_owner_can_start_tournament()
    {
        var owner = NewUser("Владелец", AppRoles.Organizer);
        var stranger = NewUser("Чужой", AppRoles.Organizer);
        var tournament = await CreateTournamentAsync(owner, TournamentFormat.RoundRobin);
        await RegisterPlayersAsync(tournament.Id, 2);

        var response = await SendAsync(HttpMethod.Post, $"/api/tournaments/{tournament.Id}/start", stranger);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Registration_after_start_returns_conflict()
    {
        var organizer = NewUser("Организатор", AppRoles.Organizer);
        var tournament = await CreateTournamentAsync(organizer, TournamentFormat.RoundRobin);
        await RegisterPlayersAsync(tournament.Id, 2);
        await StartAsync(tournament.Id, organizer);

        var late = NewUser("Опоздавший", AppRoles.Player);
        var response = await SendAsync(HttpMethod.Post, $"/api/tournaments/{tournament.Id}/participants", late);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AdvanceBracket_records_final_and_completes_tournament()
    {
        var organizer = NewUser("Организатор", AppRoles.Organizer);
        var tournament = await CreateTournamentAsync(organizer, TournamentFormat.SingleElimination, maxParticipants: 2);
        var players = await RegisterPlayersAsync(tournament.Id, 2);
        var final = (await StartAsync(tournament.Id, organizer)).Rounds[0].Pairings[0];

        await factory.Services.GetTestHarness().Bus.Publish(new AdvanceBracket(final.Id, tournament.Id, final.Id, 2, 0));

        Assert.True(await WaitForPublishedAsync<BracketAdvanced>(m => m.MatchId == final.Id));
        Assert.True(await WaitForPublishedAsync<TournamentCompleted>(
            m => m.TournamentId == tournament.Id && m.WinnerId == players[0].Id));

        var details = await (await SendAsync(HttpMethod.Get, $"/api/tournaments/{tournament.Id}", organizer))
            .Content.ReadFromJsonAsync<TournamentDetailsDto>(Json);
        Assert.Equal(TournamentStatus.Completed, details!.Status);
    }

    [Fact]
    public async Task AdvanceBracket_for_unknown_pairing_publishes_failure()
    {
        var organizer = NewUser("Организатор", AppRoles.Organizer);
        var tournament = await CreateTournamentAsync(organizer, TournamentFormat.SingleElimination, maxParticipants: 2);
        await RegisterPlayersAsync(tournament.Id, 2);
        await StartAsync(tournament.Id, organizer);
        var unknownMatch = Guid.NewGuid();

        await factory.Services.GetTestHarness().Bus.Publish(
            new AdvanceBracket(unknownMatch, tournament.Id, unknownMatch, 2, 0));

        Assert.True(await WaitForPublishedAsync<BracketAdvanceFailed>(m => m.MatchId == unknownMatch));
    }

    /// <summary>
    /// Ждёт сообщение до 10 секунд.
    /// Встроенный harness.Published.Any() здесь не подходит по двум причинам:
    /// 1) фабрика общая на все тесты класса, и после простоя шины Any() перестаёт ждать;
    /// 2) сообщения из обработчиков идут через Outbox и доставляются как Send на адрес обменника —
    ///    тестовая шина видит их в списке Sent, а не Published.
    /// </summary>
    private async Task<bool> WaitForPublishedAsync<T>(Func<T, bool> predicate) where T : class
    {
        var harness = factory.Services.GetTestHarness();
        var deadline = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < deadline)
        {
            if (harness.Published.Select<T>(x => predicate(x.Context.Message)).Any() ||
                harness.Sent.Select<T>(x => predicate(x.Context.Message)).Any())
            {
                return true;
            }

            await Task.Delay(50);
        }

        return false;
    }

    private Task<HttpResponseMessage> SendAsync(HttpMethod method, string url, TestUser user, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", user.Token);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: Json);
        }

        return _client.SendAsync(request);
    }

    private async Task<TournamentDetailsDto> CreateTournamentAsync(TestUser organizer, TournamentFormat format, int maxParticipants = 8)
    {
        var response = await SendAsync(HttpMethod.Post, "/api/tournaments", organizer,
            new CreateTournamentRequest("Тестовый кубок", format, maxParticipants, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TournamentDetailsDto>(Json))!;
    }

    private async Task<List<TestUser>> RegisterPlayersAsync(Guid tournamentId, int count)
    {
        var players = new List<TestUser>();
        for (var i = 1; i <= count; i++)
        {
            var player = NewUser($"Игрок {i}", AppRoles.Player);
            var response = await SendAsync(HttpMethod.Post, $"/api/tournaments/{tournamentId}/participants", player);
            Assert.Equal(HttpStatusCode.Created, response.StatusCode);
            players.Add(player);
        }

        return players;
    }

    private async Task<BracketDto> StartAsync(Guid tournamentId, TestUser organizer)
    {
        var response = await SendAsync(HttpMethod.Post, $"/api/tournaments/{tournamentId}/start", organizer);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<BracketDto>(Json))!;
    }
}