namespace SailNexus.Services.Analytics;

/// <summary>
/// Metrics-aware cache wrapper for the analytics subsystem. Delegates to
/// <see cref="SailNexus.Infrastructure.ICacheService"/> but emits Prometheus
/// hit/miss counters keyed on the first two segments of the cache key (e.g.
/// <c>analytics:market</c>, <c>analytics:user</c>) so dashboards can track
/// hit ratio per scope without exploding cardinality.
/// </summary>
public interface IAnalyticsCache
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task<T> GetOrSetAsync<T>(
        string key,
        Func<Task<T>> factory,
        TimeSpan? expiration = null,
        CancellationToken cancellationToken = default);
}
