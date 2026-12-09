using System.Text.Json;
using Microsoft.Extensions.Caching.Distributed;
using TourneyHub.Rating.Api.Dtos;

namespace TourneyHub.Rating.Api.Application;

public interface ILeaderboardCache
{
    Task<IReadOnlyList<LeaderboardEntryDto>?> GetAsync(Guid scope, CancellationToken ct);
    Task SetAsync(Guid scope, IReadOnlyList<LeaderboardEntryDto> entries, CancellationToken ct);
    Task InvalidateAsync(Guid scope, CancellationToken ct);
}

/// <summary>
/// Cache-aside поверх IDistributedCache (в проде — Redis).
/// Если Redis недоступен, сервис продолжает работать напрямую с БД.
/// </summary>
public sealed class DistributedLeaderboardCache(IDistributedCache cache, ILogger<DistributedLeaderboardCache> logger)
    : ILeaderboardCache
{
    private static readonly DistributedCacheEntryOptions Ttl = new()
    {
        AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60)
    };

    private static string Key(Guid scope) => scope == Guid.Empty ? "leaderboard:all" : $"leaderboard:{scope}";

    public async Task<IReadOnlyList<LeaderboardEntryDto>?> GetAsync(Guid scope, CancellationToken ct)
    {
        try
        {
            var bytes = await cache.GetAsync(Key(scope), ct);
            return bytes is null ? null : JsonSerializer.Deserialize<List<LeaderboardEntryDto>>(bytes);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Кэш лидерборда недоступен, читаем из БД");
            return null;
        }
    }

    public async Task SetAsync(Guid scope, IReadOnlyList<LeaderboardEntryDto> entries, CancellationToken ct)
    {
        try
        {
            await cache.SetAsync(Key(scope), JsonSerializer.SerializeToUtf8Bytes(entries), Ttl, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Не удалось записать лидерборд в кэш");
        }
    }

    public async Task InvalidateAsync(Guid scope, CancellationToken ct)
    {
        try
        {
            await cache.RemoveAsync(Key(scope), ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Не удалось сбросить кэш лидерборда");
        }
    }
}