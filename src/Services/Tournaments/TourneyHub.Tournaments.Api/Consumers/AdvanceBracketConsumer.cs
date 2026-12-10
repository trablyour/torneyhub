using MassTransit;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Contracts;
using TourneyHub.Tournaments.Api.Application;
using TourneyHub.Tournaments.Api.Data;
using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Api.Consumers;

/// <summary>
/// Шаг саги: записать результат матча в сетку.
/// Нарушение правил — не временная ошибка: повтор не поможет, поэтому отвечаем BracketAdvanceFailed
/// и сага запускает компенсацию. Конфликт версий — временная ошибка: исключение → повтор сообщения.
/// </summary>
public sealed class AdvanceBracketConsumer(
    TournamentsDbContext db,
    TimeProvider timeProvider,
    ILogger<AdvanceBracketConsumer> logger) : IConsumer<AdvanceBracket>
{
    public async Task Consume(ConsumeContext<AdvanceBracket> context)
    {
        var m = context.Message;

        var tournament = await db.Tournaments
            .Include(t => t.Participants)
            .Include(t => t.Pairings)
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == m.TournamentId, context.CancellationToken);

        if (tournament is null)
        {
            await context.Publish(new BracketAdvanceFailed(m.MatchId, m.TournamentId, "Турнир не найден."));
            return;
        }

        AdvanceResult result;
        try
        {
            result = tournament.RecordResult(m.PairingId, m.ScoreA, m.ScoreB, timeProvider.GetUtcNow());
        }
        catch (Exception ex) when (ex is BracketException or TournamentRuleException)
        {
            logger.LogWarning("Результат матча {MatchId} не записан в сетку: {Reason}", m.MatchId, ex.Message);
            await context.Publish(new BracketAdvanceFailed(m.MatchId, m.TournamentId, ex.Message));
            return;
        }

        foreach (var round in TournamentEvents.RoundsCreated(tournament, result.NewlyScheduled))
        {
            await context.Publish(round);
        }

        if (result.TournamentCompleted)
        {
            await context.Publish(TournamentEvents.Completed(tournament));
        }

        await context.Publish(new BracketAdvanced(m.MatchId, m.TournamentId));
        await db.SaveChangesAsync(context.CancellationToken);
    }
}