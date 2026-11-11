using SailNexus.Infrastructure;
using System.Collections.Concurrent;
using System.Text.Json;

namespace SailNexus.Tests.Integration.Mocks;

/// <summary>
/// In-memory mock cache service for testing without Redis
/// </summary>
public class MockCacheService : ICacheService
{
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();

    /// <summary>
    /// Gets the number of items currently in the cache
    /// </summary>
    public int Count => _cache.Count;

    /// <summary>
    /// Gets all keys currently in the cache
    /// </summary>
    public IEnumerable<string> Keys => _cache.Keys;

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt.HasValue && entry.ExpiresAt.Value < DateTime.UtcNow)
            {
                _cache.TryRemove(key, out _);
                return Task.FromResult<T?>(default);
            }

            if (entry.Value is T typedValue)
            {
                return Task.FromResult<T?>(typedValue);
            }

            // Try to deserialize if stored as string
            if (entry.Value is string jsonString)
            {
                try
                {
                    var deserialized = JsonSerializer.Deserialize<T>(jsonString);
                    return Task.FromResult(deserialized);
                }
                catch
                {
                    return Task.FromResult<T?>(default);
                }
            }
        }

        return Task.FromResult<T?>(default);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var entry = new CacheEntry
        {
            Value = value,
            ExpiresAt = expiration.HasValue ? DateTime.UtcNow.Add(expiration.Value) : null
        };

        _cache.AddOrUpdate(key, entry, (_, _) => entry);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _cache.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        if (_cache.TryGetValue(key, out var entry))
        {
            if (entry.ExpiresAt.HasValue && entry.ExpiresAt.Value < DateTime.UtcNow)
            {
                _cache.TryRemove(key, out _);
                return Task.FromResult(false);
            }
            return Task.FromResult(true);
        }

        return Task.FromResult(false);
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var existing = await GetAsync<T>(key, cancellationToken);
        if (existing != null)
        {
            return existing;
        }

        var value = await factory();
        if (value != null)
        {
            await SetAsync(key, value, expiration, cancellationToken);
        }

        return value;
    }

    public Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        // Simple pattern matching - replace * with regex
        var regex = new System.Text.RegularExpressions.Regex(
            "^" + System.Text.RegularExpressions.Regex.Escape(pattern).Replace("\\*", ".*") + "$");

        var keysToRemove = _cache.Keys.Where(k => regex.IsMatch(k)).ToList();
        foreach (var key in keysToRemove)
        {
            _cache.TryRemove(key, out _);
        }

        return Task.CompletedTask;
    }

    public Task<Dictionary<string, T?>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, T?>();
        foreach (var key in keys)
        {
            if (_cache.TryGetValue(key, out var entry) &&
                (!entry.ExpiresAt.HasValue || entry.ExpiresAt.Value >= DateTime.UtcNow))
            {
                if (entry.Value is T typedValue)
                {
                    result[key] = typedValue;
                }
                else
                {
                    result[key] = default;
                }
            }
            else
            {
                result[key] = default;
            }
        }
        return Task.FromResult(result);
    }

    public Task SetManyAsync<T>(Dictionary<string, T> values, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        foreach (var kvp in values)
        {
            var entry = new CacheEntry
            {
                Value = kvp.Value,
                ExpiresAt = expiration.HasValue ? DateTime.UtcNow.Add(expiration.Value) : null
            };
            _cache.AddOrUpdate(kvp.Key, entry, (_, _) => entry);
        }
        return Task.CompletedTask;
    }

    public Task<long> IncrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        var result = _cache.AddOrUpdate(
            key,
            new CacheEntry { Value = value, ExpiresAt = expiration.HasValue ? DateTime.UtcNow.Add(expiration.Value) : null },
            (_, existing) =>
            {
                if (existing.Value is long existingLong)
                {
                    return new CacheEntry { Value = existingLong + value, ExpiresAt = existing.ExpiresAt };
                }
                return new CacheEntry { Value = value, ExpiresAt = existing.ExpiresAt };
            });

        return Task.FromResult((long)result.Value!);
    }

    public Task<long> DecrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        return IncrementAsync(key, -value, expiration, cancellationToken);
    }

    public Task<CacheStatistics> GetStatisticsAsync()
    {
        return Task.FromResult(new CacheStatistics
        {
            TotalKeys = _cache.Count,
            MemoryUsageBytes = 0, // In-memory mock doesn't track real memory
            HitCount = 0,
            MissCount = 0
        });
    }

    public Task FlushDatabaseAsync()
    {
        _cache.Clear();
        return Task.CompletedTask;
    }

    public Task ClearApplicationKeysAsync()
    {
        _cache.Clear();
        return Task.CompletedTask;
    }

    public Task<long> GetDatabaseSizeAsync() => Task.FromResult((long)_cache.Count);

    public Task<CacheHealthStatus> GetHealthAsync()
    {
        return Task.FromResult(new CacheHealthStatus
        {
            IsHealthy = true,
            LastUpdated = DateTime.UtcNow,
            ErrorMessage = null // Healthy, no error
        });
    }

    /// <summary>
    /// Clears all items from the cache
    /// </summary>
    public void Clear()
    {
        _cache.Clear();
    }

    /// <summary>
    /// Removes expired entries from the cache
    /// </summary>
    public void CleanupExpired()
    {
        var now = DateTime.UtcNow;
        var expiredKeys = _cache
            .Where(kvp => kvp.Value.ExpiresAt.HasValue && kvp.Value.ExpiresAt.Value < now)
            .Select(kvp => kvp.Key)
            .ToList();

        foreach (var key in expiredKeys)
        {
            _cache.TryRemove(key, out _);
        }
    }

    private class CacheEntry
    {
        public object? Value { get; set; }
        public DateTime? ExpiresAt { get; set; }
    }
}
