using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TourneyHub.Tournaments.Api.Domain;
using TourneyHub.Tournaments.Api.Domain.Brackets;

namespace TourneyHub.Tournaments.Api.Application;

/// <summary>Нарушения правил турнира и конфликты версий → 409 в формате ProblemDetails.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        var title = exception switch
        {
            TournamentRuleException or BracketException => exception.Message,
            DbUpdateConcurrencyException => "Турнир одновременно изменили — повторите запрос.",
            _ => null
        };

        if (title is null)
        {
            return false;
        }

        httpContext.Response.StatusCode = StatusCodes.Status409Conflict;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = { Status = StatusCodes.Status409Conflict, Title = title }
        });
    }
}