using StackExchange.Redis;
using System.Diagnostics;
using System.Text.Json;

namespace SailNexus.Infrastructure;

public class RedisCacheService : ICacheService
{
    private readonly IConnectionMultiplexer _redis;
    private readonly IDatabase _database;
    private readonly ILogger<RedisCacheService> _logger;
    private readonly JsonSerializerOptions _jsonOptions;
    private readonly string _keyPrefix;

    public RedisCacheService(
        IConnectionMultiplexer redis,
        ILogger<RedisCacheService> logger,
        IConfiguration configuration)
    {
        _redis = redis;
        _database = redis.GetDatabase();
        _logger = logger;
        _keyPrefix = configuration.GetValue<string>("Redis:KeyPrefix", "sdf:");

        _jsonOptions = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = false,
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };
    }

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            var value = await _database.StringGetAsync(prefixedKey);

            if (!value.HasValue)
            {
                _logger.LogDebug("Cache miss for key: {Key}", key);
                return default;
            }

            _logger.LogDebug("Cache hit for key: {Key}", key);
            return JsonSerializer.Deserialize<T>(value!, _jsonOptions);
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error getting cache value for key: {Key}", key);
            return default;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error getting cache value for key: {Key}", key);
            return default;
        }
    }

    public async Task SetAsync<T>(string key, T value, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            var serializedValue = JsonSerializer.Serialize(value, _jsonOptions);

            await _database.StringSetAsync(prefixedKey, serializedValue, expiration);
            _logger.LogDebug("Cache set for key: {Key} with expiration: {Expiration}", key, expiration);
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error setting cache value for key: {Key}", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error setting cache value for key: {Key}", key);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            await _database.KeyDeleteAsync(prefixedKey);
            _logger.LogDebug("Cache removed for key: {Key}", key);
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error removing cache value for key: {Key}", key);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error removing cache value for key: {Key}", key);
        }
    }

    public async Task RemoveByPatternAsync(string pattern, CancellationToken cancellationToken = default)
    {
        try
        {
            var endpoints = _redis.GetEndPoints();
            if (!endpoints.Any())
                throw new InvalidOperationException("No Redis endpoints available");
            var server = _redis.GetServer(endpoints.First());
            var prefixedPattern = GetPrefixedKey(pattern);

            var keys = new List<RedisKey>();
            long deletedTotal = 0;
            await foreach (var key in server.KeysAsync(pattern: prefixedPattern))
            {
                keys.Add(key);
                if (keys.Count >= 1000)
                {
                    await _database.KeyDeleteAsync(keys.ToArray());
                    deletedTotal += keys.Count;
                    keys.Clear();
                }
            }
            if (keys.Count > 0)
            {
                await _database.KeyDeleteAsync(keys.ToArray());
                deletedTotal += keys.Count;
            }
            if (deletedTotal > 0)
            {
                _logger.LogDebug("Cache removed {Count} keys matching pattern: {Pattern}", deletedTotal, pattern);
            }
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error removing cache values by pattern: {Pattern}", pattern);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error removing cache values by pattern: {Pattern}", pattern);
        }
    }

    public async Task<T> GetOrSetAsync<T>(string key, Func<Task<T>> factory, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var cachedValue = await GetAsync<T>(key, cancellationToken);
            if (cachedValue != null)
            {
                return cachedValue;
            }

            var value = await factory();
            await SetAsync(key, value, expiration, cancellationToken);
            return value;
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error in GetOrSetAsync for key: {Key}", key);
            return await factory();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error in GetOrSetAsync for key: {Key}", key);
            // Fallback to factory method
            return await factory();
        }
    }

    public async Task<bool> ExistsAsync(string key, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            return await _database.KeyExistsAsync(prefixedKey);
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error checking existence of cache key: {Key}", key);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error checking existence of cache key: {Key}", key);
            return false;
        }
    }

    public async Task<Dictionary<string, T?>> GetManyAsync<T>(IEnumerable<string> keys, CancellationToken cancellationToken = default)
    {
        var result = new Dictionary<string, T?>();

        try
        {
            var prefixedKeys = keys.Select(key => (RedisKey)GetPrefixedKey(key)).ToArray();
            var values = await _database.StringGetAsync(prefixedKeys);

            var originalKeys = keys.ToArray();
            for (int i = 0; i < originalKeys.Length; i++)
            {
                var key = originalKeys[i];
                var value = values[i];

                if (value.HasValue)
                {
                    result[key] = JsonSerializer.Deserialize<T>(value!, _jsonOptions);
                }
                else
                {
                    result[key] = default;
                }
            }
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error getting multiple cache values");
            foreach (var key in keys)
            {
                result[key] = default;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error getting multiple cache values");
            // Return empty results for all keys
            foreach (var key in keys)
            {
                result[key] = default;
            }
        }

        return result;
    }

    public async Task SetManyAsync<T>(Dictionary<string, T> values, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var tasks = values.Select(kvp => SetAsync(kvp.Key, kvp.Value, expiration, cancellationToken));
            await Task.WhenAll(tasks);
            _logger.LogDebug("Cache set for {Count} keys", values.Count);
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error setting multiple cache values");
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error setting multiple cache values");
        }
    }

    public async Task<long> IncrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            var result = await _database.StringIncrementAsync(prefixedKey, value);

            if (expiration.HasValue)
            {
                await _database.KeyExpireAsync(prefixedKey, expiration.Value);
            }

            return result;
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error incrementing cache value for key: {Key}", key);
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error incrementing cache value for key: {Key}", key);
            return 0;
        }
    }

    public async Task<long> DecrementAsync(string key, long value = 1, TimeSpan? expiration = null, CancellationToken cancellationToken = default)
    {
        try
        {
            var prefixedKey = GetPrefixedKey(key);
            var result = await _database.StringDecrementAsync(prefixedKey, value);

            if (expiration.HasValue)
            {
                await _database.KeyExpireAsync(prefixedKey, expiration.Value);
            }

            return result;
        }
        catch (RedisException ex)
        {
            _logger.LogDebug(ex, "Transient Redis error decrementing cache value for key: {Key}", key);
            return 0;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error decrementing cache value for key: {Key}", key);
            return 0;
        }
    }

    public async Task<CacheStatistics> GetStatisticsAsync()
    {
        var stats = new CacheStatistics();
        stats.LastUpdated = DateTime.UtcNow;

        try
        {
            var endpoints = _redis.GetEndPoints();
            if (!endpoints.Any())
            {
                _logger.LogDebug("No Redis endpoints available for statistics");
                return stats;
            }

            var server = _redis.GetServer(endpoints.First());

            // Count keys by pattern - uses async enumeration to avoid blocking
            try
            {
                var keysByPattern = new Dictionary<string, long>();

                await foreach (var key in server.KeysAsync(pattern: _keyPrefix + "*"))
                {
                    var keyStr = key.ToString();
                    var pattern = ExtractPatternFromKey(keyStr);
                    keysByPattern[pattern] = keysByPattern.GetValueOrDefault(pattern, 0) + 1;
                }

                stats.KeysByPattern = keysByPattern;
                stats.TotalKeys = keysByPattern.Values.Sum();
            }
            catch (Exception keysEx)
            {
                _logger.LogDebug(keysEx, "Could not enumerate keys (may require KEYS command permission)");
            }

            // Try to get additional info from INFO command, but don't fail if restricted
            try
            {
                var info = await server.InfoAsync();

                foreach (var group in info)
                {
                    foreach (var item in group)
                    {
                        switch (item.Key)
                        {
                            case "used_memory":
                                if (long.TryParse(item.Value, out var memory))
                                    stats.MemoryUsageBytes = memory;
                                break;
                            case "keyspace_hits":
                                if (long.TryParse(item.Value, out var hits))
                                    stats.HitCount = hits;
                                break;
                            case "keyspace_misses":
                                if (long.TryParse(item.Value, out var misses))
                                    stats.MissCount = misses;
                                break;
                        }
                    }
                }
            }
            catch (Exception infoEx)
            {
                // INFO command may be restricted in Redis protected mode - that's OK
                // Basic stats (key counts) are still available
                _logger.LogDebug(infoEx, "Could not get Redis INFO (protected mode?) - basic stats available");
            }

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Error getting cache statistics - Redis may be unavailable");
            return stats;
        }
    }

    public async Task FlushDatabaseAsync()
    {
        var endpoints = _redis.GetEndPoints();
        if (!endpoints.Any())
            throw new InvalidOperationException("No Redis endpoints available");

        foreach (var endpoint in endpoints)
        {
            var server = _redis.GetServer(endpoint);
            if (server.IsReplica) continue;
            await server.FlushDatabaseAsync(_database.Database);
            _logger.LogInformation("Redis FLUSHDB on {Endpoint} db {Db}", endpoint, _database.Database);
        }
    }

    public async Task ClearApplicationKeysAsync()
    {
        var endpoints = _redis.GetEndPoints();
        if (!endpoints.Any())
            throw new InvalidOperationException("No Redis endpoints available");
        var server = _redis.GetServer(endpoints.First());

        var keys = new List<RedisKey>();
        long deletedTotal = 0;
        await foreach (var key in server.KeysAsync(pattern: _keyPrefix + "*"))
        {
            keys.Add(key);
            if (keys.Count >= 1000)
            {
                await _database.KeyDeleteAsync(keys.ToArray());
                deletedTotal += keys.Count;
                keys.Clear();
            }
        }
        if (keys.Count > 0)
        {
            await _database.KeyDeleteAsync(keys.ToArray());
            deletedTotal += keys.Count;
        }
        _logger.LogInformation("Cleared {Count} application cache keys (prefix {Prefix})", deletedTotal, _keyPrefix);
    }

    public async Task<long> GetDatabaseSizeAsync()
    {
        var endpoints = _redis.GetEndPoints();
        if (!endpoints.Any()) return 0;
        var server = _redis.GetServer(endpoints.First());
        return await server.DatabaseSizeAsync(_database.Database);
    }

    public async Task<CacheHealthStatus> GetHealthAsync()
    {
        var stopwatch = Stopwatch.StartNew();
        var health = new CacheHealthStatus();

        try
        {
            // Test basic connectivity
            var testKey = _keyPrefix + "health-check:" + Guid.NewGuid().ToString("N");
            var testValue = DateTime.UtcNow.Ticks.ToString();

            await _database.StringSetAsync(testKey, testValue, TimeSpan.FromSeconds(10));
            var retrievedValue = await _database.StringGetAsync(testKey);
            await _database.KeyDeleteAsync(testKey);

            stopwatch.Stop();

            health.IsHealthy = retrievedValue == testValue;
            health.IsConnected = _redis.IsConnected;
            health.ResponseTime = stopwatch.Elapsed;

            if (health.IsHealthy)
            {
                // Try to get additional info, but don't fail health check if this fails
                // INFO command may be restricted in Redis protected mode
                try
                {
                    var endpoints = _redis.GetEndPoints();
                    if (endpoints.Any())
                    {
                        var server = _redis.GetServer(endpoints.First());
                        var info = await server.InfoAsync();

                        foreach (var group in info)
                        {
                            foreach (var item in group)
                            {
                                switch (item.Key)
                                {
                                    case "connected_clients":
                                        // Note: ConnectedClients property doesn't exist on CacheHealthStatus
                                        // Only using existing properties
                                        break;
                                    case "redis_version":
                                        // Note: Version property doesn't exist on CacheHealthStatus
                                        // Only using existing properties
                                        break;
                                }
                            }
                        }
                    }
                }
                catch (Exception infoEx)
                {
                    // INFO command may fail in Redis protected mode - that's OK
                    // Basic health (SET/GET) already passed
                    _logger.LogDebug(infoEx, "Could not get Redis INFO (protected mode?) - basic health check passed");
                }
            }
            else
            {
                health.ErrorMessage = "Cache test operation failed";
            }
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            health.IsHealthy = false;
            health.IsConnected = false;
            health.ErrorMessage = ex.Message;
            health.ResponseTime = stopwatch.Elapsed;
        }

        return health;
    }

    private string GetPrefixedKey(string key)
    {
        return _keyPrefix + key;
    }

    private string ExtractPatternFromKey(string key)
    {
        if (!key.StartsWith(_keyPrefix))
            return "unknown";

        var keyWithoutPrefix = key[_keyPrefix.Length..];
        var parts = keyWithoutPrefix.Split(':');
        return parts.Length > 0 ? parts[0] : "unknown";
    }
}
