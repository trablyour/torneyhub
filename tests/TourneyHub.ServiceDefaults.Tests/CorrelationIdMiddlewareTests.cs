using Microsoft.AspNetCore.Http;

namespace TourneyHub.ServiceDefaults.Tests;

public class CorrelationIdMiddlewareTests
{
    private const string Header = CorrelationIdMiddleware.HeaderName;

    [Fact]
    public async Task Generates_new_id_when_header_is_missing()
    {
        var context = new DefaultHttpContext();
        string? idSeenByNext = null;
        var middleware = new CorrelationIdMiddleware(ctx =>
        {
            idSeenByNext = ctx.Request.Headers[Header];
            return Task.CompletedTask;
        });

        await middleware.InvokeAsync(context);

        Assert.False(string.IsNullOrWhiteSpace(idSeenByNext));
        Assert.Equal(idSeenByNext, context.TraceIdentifier);
    }

    [Fact]
    public async Task Keeps_incoming_id_from_request()
    {
        var context = new DefaultHttpContext();
        context.Request.Headers[Header] = "abc-123";
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.Equal("abc-123", context.Request.Headers[Header]);
        Assert.Equal("abc-123", context.TraceIdentifier);
    }

    [Fact]
    public async Task Replaces_too_long_incoming_id()
    {
        var tooLong = new string('x', 65);
        var context = new DefaultHttpContext();
        context.Request.Headers[Header] = tooLong;
        var middleware = new CorrelationIdMiddleware(_ => Task.CompletedTask);

        await middleware.InvokeAsync(context);

        Assert.NotEqual(tooLong, context.TraceIdentifier);
        Assert.Equal(32, context.TraceIdentifier.Length);
    }
}