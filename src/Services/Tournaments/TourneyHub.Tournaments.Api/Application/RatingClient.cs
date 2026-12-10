using System.Text.Json;
using TourneyHub.ServiceDefaults;

namespace TourneyHub.Tournaments.Api.Application;

public interface IRatingClient
{
    /// <summary>Рейтинги игроков. Если Rating недоступен — пустой словарь (посев по порядку регистрации).</summary>
    Task<IReadOnlyDictionary<Guid, int>> GetRatingsAsync(IReadOnlyCollection<Guid> playerIds, CancellationToken ct);
}

/// <summary>
/// Синхронный вызов Rating для посева. Пробрасывает JWT пользователя и Correlation ID,
/// таймаут 5 с; при недоступности сервиса турнир всё равно стартует.
/// </summary>
public sealed class RatingClient(HttpClient http, IHttpContextAccessor httpContextAccessor, ILogger<RatingClient> logger)
    : IRatingClient
{
    private sealed record RatingItem(Guid PlayerId, int Rating);

    public async Task<IReadOnlyDictionary<Guid, int>> GetRatingsAsync(
        IReadOnlyCollection<Guid> playerIds, CancellationToken ct)
    {
        if (playerIds.Count == 0)
        {
            return new Dictionary<Guid, int>();
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/ratings?playerIds={string.Join(',', playerIds)}");

        var incoming = httpContextAccessor.HttpContext?.Request.Headers;
        if (incoming is not null)
        {
            var authorization = incoming.Authorization.ToString();
            if (!string.IsNullOrEmpty(authorization))
            {
                request.Headers.TryAddWithoutValidation("Authorization", authorization);
            }

            var correlationId = incoming[CorrelationIdMiddleware.HeaderName].ToString();
            if (!string.IsNullOrEmpty(correlationId))
            {
                request.Headers.TryAddWithoutValidation(CorrelationIdMiddleware.HeaderName, correlationId);
            }
        }

        try
        {
            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var items = await response.Content.ReadFromJsonAsync<List<RatingItem>>(ct) ?? [];
            return items.ToDictionary(i => i.PlayerId, i => i.Rating);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            logger.LogWarning(ex, "Сервис Rating недоступен — посев по порядку регистрации");
            return new Dictionary<Guid, int>();
        }
    }
}