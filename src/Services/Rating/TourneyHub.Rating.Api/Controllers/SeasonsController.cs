using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Rating.Api.Data;
using TourneyHub.Rating.Api.Domain;
using TourneyHub.Rating.Api.Dtos;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Rating.Api.Controllers;

[ApiController]
[Route("api/seasons")]
[Authorize]
public sealed class SeasonsController(RatingDbContext db, TimeProvider timeProvider) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<SeasonDto>> List(CancellationToken ct)
    {
        var today = Today();
        var seasons = await db.Seasons.AsNoTracking()
            .OrderByDescending(s => s.StartsOn)
            .ToListAsync(ct);

        return seasons.Select(s => ToDto(s, today)).ToList();
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> Create(CreateSeasonRequest request, CancellationToken ct)
    {
        var existing = await db.Seasons.AsNoTracking().ToListAsync(ct);

        switch (SeasonRules.Validate(request.StartsOn, request.EndsOn, existing))
        {
            case SeasonValidation.InvalidDates:
                ModelState.AddModelError(nameof(request.EndsOn), "Дата окончания должна быть позже даты начала.");
                return ValidationProblem(ModelState);
            case SeasonValidation.Overlaps:
                return Problem(statusCode: StatusCodes.Status409Conflict, title: "Сезон пересекается с существующим.");
        }

        var season = new Season
        {
            Id = Guid.CreateVersion7(),
            Name = request.Name.Trim(),
            StartsOn = request.StartsOn,
            EndsOn = request.EndsOn
        };

        db.Seasons.Add(season);
        await db.SaveChangesAsync(ct);

        return Created($"/api/seasons/{season.Id}", ToDto(season, Today()));
    }

    private DateOnly Today() => DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

    private static SeasonDto ToDto(Season s, DateOnly today) =>
        new(s.Id, s.Name, s.StartsOn, s.EndsOn, s.IsActiveOn(today));
}