using MassTransit;
using TourneyHub.Contracts;
using TourneyHub.Rating.Api.Application;
using TourneyHub.Rating.Api.Domain;

namespace TourneyHub.Rating.Api.Consumers;

public sealed class ApplyRatingConsumer(RatingService ratings) : IConsumer<ApplyRating>
{
    public async Task Consume(ConsumeContext<ApplyRating> context)
    {
        var m = context.Message;

        var result = await ratings.ApplyMatchAsync(
            new ApplyMatchRequest(m.MatchId, m.PlayerAId, m.PlayerAName, m.PlayerBId, m.PlayerBName,
                ToOutcome(m.Result), m.SeasonId),
            context.CancellationToken);

        // Ответ саге отправляем всегда — даже на повтор, иначе сага может зависнуть
        await context.Publish(new RatingApplied(m.MatchId, result.DeltaA, result.DeltaB));

        if (!result.AlreadyApplied)
        {
            await context.Publish(new RatingChanged(
                m.MatchId, m.TournamentId,
                m.PlayerAId, m.PlayerAName, result.DeltaA,
                m.PlayerBId, m.PlayerBName, result.DeltaB));
        }
    }

    private static MatchOutcome ToOutcome(MatchResult result) => result switch
    {
        MatchResult.PlayerAWins => MatchOutcome.PlayerAWins,
        MatchResult.PlayerBWins => MatchOutcome.PlayerBWins,
        MatchResult.Draw => MatchOutcome.Draw,
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
    };
}