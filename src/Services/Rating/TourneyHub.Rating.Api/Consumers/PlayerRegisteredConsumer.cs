using MassTransit;
using TourneyHub.Contracts;
using TourneyHub.Rating.Api.Application;

namespace TourneyHub.Rating.Api.Consumers;

public sealed class PlayerRegisteredConsumer(RatingService ratings) : IConsumer<PlayerRegistered>
{
    public Task Consume(ConsumeContext<PlayerRegistered> context) =>
        ratings.EnsurePlayerAsync(context.Message.PlayerId, context.Message.DisplayName, context.CancellationToken);
}