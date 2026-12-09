using Microsoft.AspNetCore.Http;
using Serilog.Context;

namespace TourneyHub.ServiceDefaults;

/// <summary>
/// Берёт X-Correlation-ID из запроса или создаёт новый.
/// Кладёт его в заголовок запроса (шлюз пробросит его дальше), в ответ и во все логи запроса.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-ID";
    private const int MaxLength = 64;

    public async Task InvokeAsync(HttpContext context)
    {
        string? correlationId = context.Request.Headers[HeaderName];

        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > MaxLength)
        {
            correlationId = Guid.NewGuid().ToString("N");
            context.Request.Headers[HeaderName] = correlationId;
        }

        context.TraceIdentifier = correlationId;

        context.Response.OnStarting(() =>
        {
            context.Response.Headers[HeaderName] = correlationId;
            return Task.CompletedTask;
        });

        using (LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }
}