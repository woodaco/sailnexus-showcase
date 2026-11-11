namespace SailNexus.Infrastructure;

/// <summary>
/// Caching service with Redis backend and intelligent caching strategies
/// </summary>
public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);

    Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task RemoveAsync(string key, CancellationToken cancellationToken = default);

    Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default);

    Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get multiple values at once
    /// </summary>
    Task<Dictionary<string, T?>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken cancellationToken = default);

    /// <summary>
    /// Set multiple values at once
    /// </summary>
    Task SetManyAsync<T>(Dictionary<string, T> values, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task<long> IncrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task<long> DecrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default);

    Task<CacheStatistics> GetStatisticsAsync();

    Task FlushDatabaseAsync();

    Task ClearApplicationKeysAsync();

    Task<long> GetDatabaseSizeAsync();

    Task<CacheHealthStatus> GetHealthAsync();
}


