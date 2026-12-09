using MassTransit;
using TourneyHub.Contracts;
using TourneyHub.Rating.Api.Application;

namespace TourneyHub.Rating.Api.Consumers;

public sealed class RevertRatingConsumer(RatingService ratings) : IConsumer<RevertRating>
{
    public async Task Consume(ConsumeContext<RevertRating> context)
    {
        await ratings.RevertMatchAsync(context.Message.MatchId, context.CancellationToken);

        // Подтверждаем откат и при повторе — компенсация должна быть идемпотентной
        await context.Publish(new RatingReverted(context.Message.MatchId));
    }
}