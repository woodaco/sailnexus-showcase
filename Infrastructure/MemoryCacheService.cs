using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class MemoryCacheService : ICacheService
{
    private readonly IMemoryCache _memoryCache;
    private readonly MemoryCache _underlyingCache;
    private readonly ILogger<MemoryCacheService> _logger;
    private readonly ConcurrentDictionary<string, long> _counters = new();
    private long _hits = 0;
    private long _misses = 0;

    public MemoryCacheService(IMemoryCache memoryCache, ILogger<MemoryCacheService> logger)
    {
        _memoryCache = memoryCache;
        _underlyingCache = (MemoryCache)memoryCache;
        _logger = logger;
    }

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_memoryCache.TryGetValue(key, out var value))
        {
            Interlocked.Increment(ref _hits);
            if (value is T typedValue)
                return Task.FromResult<T?>(typedValue);
            if (value is string json)
            {
                try
                {
                    return Task.FromResult(JsonSerializer.Deserialize<T>(json));
                }
                catch (JsonException ex)
                {
                    _logger.LogWarning(ex, "Failed to deserialize cached value for key: {Key}", key);
                    _memoryCache.Remove(key);
                    return Task.FromResult<T?>(default);
                }
            }
        }

        Interlocked.Increment(ref _misses);
        return Task.FromResult<T?>(default);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var options = new MemoryCacheEntryOptions();
        if (expiration.HasValue)
        {
            options.AbsoluteExpirationRelativeToNow = expiration;
        }

        if (value is string || value is ValueType)
        {
            _memoryCache.Set(key, value, options);
        }
        else
        {
            var json = JsonSerializer.Serialize(value);
            _memoryCache.Set(key, json, options);
        }

        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _memoryCache.Remove(key);
        return Task.CompletedTask;
    }

    public async Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        // MemoryCache doesn't have a direct way to get all keys, so this is a simplified implementation
        // In a real implementation, you'd need to track keys separately
        await Task.CompletedTask;
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var existing = await GetAsync<T>(key, cancellationToken);
        if (existing != null)
            return existing;

        var value = await factory();
        await SetAsync(key, value, expiration, cancellationToken);
        return value;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_memoryCache.TryGetValue(key, out _));
    }

    public async Task<Dictionary<string, T?>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, T?>();
        foreach (var key in keys)
        {
            result[key] = await GetAsync<T>(key, cancellationToken);
        }
        return result;
    }

    public async Task SetManyAsync<T>(Dictionary<string, T> values, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        foreach (var kvp in values)
        {
            await SetAsync(kvp.Key, kvp.Value, expiration, cancellationToken);
        }
    }

    public Task<long> IncrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var newValue = ApplyCounterDelta(key, value, expiration);
        return Task.FromResult(newValue);
    }

    public Task<long> DecrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var newValue = ApplyCounterDelta(key, -value, expiration);
        return Task.FromResult(newValue);
    }

    /// <summary>
    /// Atomically applies a delta to a counter stored in the cache. Matches
    /// Redis INCR/DECR semantics: the counter key is the same key used by
    /// SetAsync, so Set(key, 10) followed by Increment(key) returns 11.
    /// </summary>
    private long ApplyCounterDelta(string key, long delta, TimeSpan? expiration)
    {
        lock (_counters) // guard the read-modify-write against concurrent callers
        {
            long current = 0;
            if (_memoryCache.TryGetValue(key, out var raw))
            {
                current = raw switch
                {
                    long l => l,
                    int i => i,
                    string s when long.TryParse(s, out var parsed) => parsed,
                    _ => 0
                };
            }

            var newValue = current + delta;
            var options = new MemoryCacheEntryOptions();
            if (expiration.HasValue)
                options.AbsoluteExpirationRelativeToNow = expiration;
            _memoryCache.Set(key, newValue, options);
            _counters[key] = newValue;
            return newValue;
        }
    }

    public Task<CacheStatistics> GetStatisticsAsync()
    {
        return Task.FromResult(new CacheStatistics
        {
            TotalKeys = 0, // MemoryCache doesn't expose this
            MemoryUsageBytes = GC.GetTotalMemory(false),
            HitCount = _hits,
            MissCount = _misses,
            LastUpdated = DateTime.UtcNow
        });
    }

    public Task FlushDatabaseAsync()
    {
        _underlyingCache?.Compact(1.0);
        return Task.CompletedTask;
    }

    public Task ClearApplicationKeysAsync()
    {
        _underlyingCache?.Compact(1.0);
        return Task.CompletedTask;
    }

    public Task<long> GetDatabaseSizeAsync() => Task.FromResult(0L);

    public Task<CacheHealthStatus> GetHealthAsync()
    {
        return Task.FromResult(new CacheHealthStatus
        {
            IsHealthy = true,
            TotalHits = _hits,
            TotalMisses = _misses,
            TotalWrites = 0,
            TotalErrors = 0,
            HitRate = _hits + _misses > 0 ? (double)_hits / (_hits + _misses) : 0,
            CompressionSavings = 0,
            L1CacheCount = 0,
            BatchQueueSize = 0,
            LastUpdated = DateTime.UtcNow,
            RedisMemoryUsage = GC.GetTotalMemory(false),
            ConnectedClients = 1
        });
    }

}
