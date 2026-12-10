using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using MassTransit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.JsonWebTokens;
using TourneyHub.ServiceDefaults;
using TourneyHub.Tournaments.Api.Application;
using TourneyHub.Tournaments.Api.Data;
using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Dtos;

namespace TourneyHub.Tournaments.Api.Controllers;

[ApiController]
[Route("api/tournaments")]
[Authorize]
public sealed class TournamentsController(
    TournamentsDbContext db,
    IRatingClient ratingClient,
    IPublishEndpoint publisher,
    TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    public async Task<TournamentPage> List(
        [FromQuery] TournamentStatus? status,
        [FromQuery, Range(1, 10_000)] int page = 1,
        [FromQuery, Range(1, 100)] int pageSize = 20,
        CancellationToken ct = default)
    {
        var query = db.Tournaments.AsNoTracking();
        if (status is not null)
        {
            query = query.Where(t => t.Status == status);
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(t => new TournamentDto(
                t.Id, t.Name, t.Format, t.Status, t.MaxParticipants, t.Participants.Count,
                t.SwissRounds, t.SeasonId, t.OrganizerId, t.WinnerId, t.CreatedAt))
            .ToListAsync(ct);

        return new TournamentPage(items, total, page, pageSize);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TournamentDetailsDto>> Get(Guid id, CancellationToken ct)
    {
        var tournament = await db.Tournaments.AsNoTracking()
            .Include(t => t.Participants)
            .SingleOrDefaultAsync(t => t.Id == id, ct);

        if (tournament is null)
        {
            return NotFound();
        }

        return tournament.ToDetailsDto();
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Organizer)]
    public async Task<ActionResult<TournamentDetailsDto>> Create(CreateTournamentRequest request, CancellationToken ct)
    {
        var tournament = Tournament.Create(
            request.Name, request.Format, request.MaxParticipants, request.SwissRounds,
            request.SeasonId, CurrentUserId(), Now());

        db.Tournaments.Add(tournament);
        await db.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(Get), new { id = tournament.Id }, tournament.ToDetailsDto());
    }

    [HttpPut("{id:guid}")]
    [Authorize(Roles = AppRoles.Organizer)]
    public async Task<ActionResult<TournamentDetailsDto>> Update(Guid id, CreateTournamentRequest request, CancellationToken ct)
    {
        var tournament = await LoadAsync(id, withPairings: false, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        if (tournament.OrganizerId != CurrentUserId())
        {
            return Forbid();
        }

        tournament.UpdateSettings(
            request.Name, request.Format, request.MaxParticipants, request.SwissRounds, request.SeasonId, Now());
        await db.SaveChangesAsync(ct);

        return tournament.ToDetailsDto();
    }

    [HttpPost("{id:guid}/cancel")]
    [Authorize(Roles = AppRoles.Organizer)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct)
    {
        var tournament = await LoadAsync(id, withPairings: false, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        if (tournament.OrganizerId != CurrentUserId())
        {
            return Forbid();
        }

        tournament.Cancel(Now());
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/participants")]
    [Authorize(Roles = AppRoles.Player)]
    public async Task<ActionResult<ParticipantDto>> Register(Guid id, CancellationToken ct)
    {
        var tournament = await LoadAsync(id, withPairings: false, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        var participant = tournament.Register(CurrentUserId(), CurrentUserName(), Now());
        await db.SaveChangesAsync(ct);

        return Created($"/api/tournaments/{id}", participant.ToDto());
    }

    [HttpDelete("{id:guid}/participants/me")]
    public async Task<IActionResult> Unregister(Guid id, CancellationToken ct)
    {
        var tournament = await LoadAsync(id, withPairings: false, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        tournament.Unregister(CurrentUserId(), Now());
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/start")]
    [Authorize(Roles = AppRoles.Organizer)]
    public async Task<ActionResult<BracketDto>> Start(Guid id, CancellationToken ct)
    {
        var tournament = await LoadAsync(id, withPairings: true, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        if (tournament.OrganizerId != CurrentUserId())
        {
            return Forbid();
        }

        // Синхронный вызов: рейтинги участников для посева
        var ratings = await ratingClient.GetRatingsAsync(
            tournament.Participants.Select(p => p.PlayerId).ToList(), ct);

        var scheduled = tournament.Start(ratings, Now());

        // Outbox: события сохранятся в той же транзакции, что и сетка
        await publisher.Publish(TournamentEvents.Started(tournament), ct);
        foreach (var round in TournamentEvents.RoundsCreated(tournament, scheduled))
        {
            await publisher.Publish(round, ct);
        }

        await db.SaveChangesAsync(ct);
        return tournament.ToBracketDto();
    }

    [HttpGet("{id:guid}/bracket")]
    public async Task<ActionResult<BracketDto>> Bracket(Guid id, CancellationToken ct)
    {
        var tournament = await LoadReadOnlyAsync(id, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        return tournament.ToBracketDto();
    }

    [HttpGet("{id:guid}/standings")]
    public async Task<ActionResult<IReadOnlyList<StandingDto>>> Standings(Guid id, CancellationToken ct)
    {
        var tournament = await LoadReadOnlyAsync(id, ct);
        if (tournament is null)
        {
            return NotFound();
        }

        return Ok(tournament.ToStandingsDto());
    }

    private Task<Tournament?> LoadAsync(Guid id, bool withPairings, CancellationToken ct)
    {
        IQueryable<Tournament> query = db.Tournaments.Include(t => t.Participants);
        if (withPairings)
        {
            query = query.Include(t => t.Pairings).AsSplitQuery();
        }

        return query.SingleOrDefaultAsync(t => t.Id == id, ct);
    }

    private Task<Tournament?> LoadReadOnlyAsync(Guid id, CancellationToken ct) =>
        db.Tournaments.AsNoTracking()
            .Include(t => t.Participants)
            .Include(t => t.Pairings)
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == id, ct);

    private Guid CurrentUserId() => Guid.Parse(User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);

    private string CurrentUserName() => User.FindFirstValue("name") ?? "Игрок";

    private DateTimeOffset Now() => timeProvider.GetUtcNow();
}