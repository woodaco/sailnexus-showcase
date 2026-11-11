using SailNexus.Infrastructure;
using SailNexus.Monitoring;

namespace SailNexus.Services.Analytics;

/// <inheritdoc cref="IAnalyticsCache"/>
public sealed class AnalyticsCache : IAnalyticsCache
{
    private readonly ICacheService _inner;

    public AnalyticsCache(ICacheService inner)
    {
        _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var value = await _inner.GetAsync<T>(key, cancellationToken);
        var prefix = KeyPrefix(key);
        if (value is null)
        {
            AnalyticsMetrics.CacheMissTotal.WithLabels(prefix).Inc();
        }
        else
        {
            AnalyticsMetrics.CacheHitTotal.WithLabels(prefix).Inc();
        }
        return value;
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
        => _inner.SetAsync(key, value, expiration, cancellationToken);

    public async Task<T> GetOrSetAsync<T>(
        string key,
        Func<Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default)
    {
        // ICacheService's GetOrSetAsync doesn't surface hit/miss, so route
        // through an explicit Get → factory → Set sequence to observe it.
        var prefix = KeyPrefix(key);
        var cached = await _inner.GetAsync<T>(key, cancellationToken);
        if (cached is not null)
        {
            AnalyticsMetrics.CacheHitTotal.WithLabels(prefix).Inc();
            return cached;
        }

        AnalyticsMetrics.CacheMissTotal.WithLabels(prefix).Inc();
        var fresh = await factory();
        if (fresh is not null)
        {
            await _inner.SetAsync(key, fresh, expiration, cancellationToken);
        }
        return fresh!;
    }

    /// <summary>
    /// Extracts "<c>{root}:{scope}</c>" from a cache key. Falls back to the
    /// raw key if it has fewer than two colon-separated segments.
    /// </summary>
    private static string KeyPrefix(string key)
    {
        if (string.IsNullOrEmpty(key)) return "unknown";
        int first = key.IndexOf(':');
        if (first < 0) return key;
        int second = key.IndexOf(':', first + 1);
        return second < 0 ? key : key[..second];
    }
}
