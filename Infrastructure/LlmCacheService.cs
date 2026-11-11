using Microsoft.Extensions.Caching.Memory;
using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// Multi-tier LLM response cache implementation with memory + Redis backing.
/// Provides hash-based deduplication to prevent redundant expensive LLM calls.
/// </summary>
public class LlmCacheService : ILlmCacheService
{
    private readonly IMemoryCache _memoryCache;
    private readonly ICacheService _redisCache;
    private readonly ILogger<LlmCacheService> _logger;

    // Thread-safe statistics counters
    private long _totalRequests;
    private long _cacheHits;
    private long _cacheMisses;
    private readonly ConcurrentDictionary<string, long> _hitsByType = new();
    private readonly DateTime _startTime = DateTime.UtcNow;

    // TTL defaults by operation type - tuned for typical LLM response freshness needs
    private static readonly Dictionary<string, TimeSpan> DefaultTtls = new()
    {
        ["market_context"] = TimeSpan.FromMinutes(15),       // Market data changes slowly
        ["recommendation_insights"] = TimeSpan.FromMinutes(10), // User-facing insights
        ["ai_analysis"] = TimeSpan.FromHours(1),             // Per-boat analysis is stable
        ["boat_research"] = TimeSpan.FromHours(24),          // Research data is very stable
        ["default"] = TimeSpan.FromMinutes(30)               // Safe default
    };

    // JSON serialization options for consistent hashing
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public LlmCacheService(
        IMemoryCache memoryCache,
        ICacheService redisCache,
        ILogger<LlmCacheService> logger)
    {
        _memoryCache = memoryCache;
        _redisCache = redisCache;
        _logger = logger;
    }

    public string ComputeHash(string operationType, object data)
    {
        var json = JsonSerializer.Serialize(data, JsonOptions);
        var input = $"{operationType}:{json}";
        // Use first 16 hex chars (64 bits) - sufficient for cache deduplication
        return CryptoUtility.ComputeSha256(input).ToUpperInvariant()[..16];
    }

    public async Task<T> GetOrGenerateAsync<T>(
        string operationType,
        object cacheKeyData,
        Func<Task<T>> generator,
        TimeSpan? ttl = null,
        CancellationToken cancellationToken = default)
    {
        Interlocked.Increment(ref _totalRequests);

        var hash = ComputeHash(operationType, cacheKeyData);
        var memKey = $"llm:mem:{operationType}:{hash}";
        var redisKey = $"llm:{operationType}:{hash}";

        // Tier 1: Memory cache (fastest)
        if (_memoryCache.TryGetValue(memKey, out T? memResult) && memResult != null)
        {
            Interlocked.Increment(ref _cacheHits);
            _hitsByType.AddOrUpdate(operationType, 1, (_, v) => v + 1);
            _logger.LogDebug("LLM cache HIT (memory) {Op}:{Hash}", operationType, hash[..8]);
            return memResult;
        }

        // Tier 2: Redis cache (distributed, persists across restarts)
        try
        {
            var redisResult = await _redisCache.GetAsync<T>(redisKey, cancellationToken);
            if (redisResult != null)
            {
                Interlocked.Increment(ref _cacheHits);
                _hitsByType.AddOrUpdate(operationType, 1, (_, v) => v + 1);

                // Promote to memory cache for faster subsequent hits
                var effectiveTtl = GetTtl(operationType, ttl);
                _memoryCache.Set(memKey, redisResult, effectiveTtl / 2); // Half TTL for memory tier

                _logger.LogDebug("LLM cache HIT (redis) {Op}:{Hash}", operationType, hash[..8]);
                return redisResult;
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis lookup failed for LLM cache key {Key}", redisKey);
            // Continue to generation on Redis failure
        }

        // Cache miss - generate fresh response
        Interlocked.Increment(ref _cacheMisses);
        _logger.LogDebug("LLM cache MISS {Op}:{Hash} - generating", operationType, hash[..8]);

        var result = await generator();
        var effectiveTtlFinal = GetTtl(operationType, ttl);

        // Store in both tiers
        _memoryCache.Set(memKey, result, effectiveTtlFinal / 2);

        try
        {
            await _redisCache.SetAsync(redisKey, result, effectiveTtlFinal, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Redis store failed for LLM cache key {Key}", redisKey);
            // Continue - memory cache is still valid
        }

        return result;
    }

    private TimeSpan GetTtl(string operationType, TimeSpan? explicitTtl) =>
        explicitTtl ?? DefaultTtls.GetValueOrDefault(operationType, DefaultTtls["default"]);

    public async Task InvalidateByPatternAsync(string pattern, CancellationToken ct = default)
    {
        try
        {
            await _redisCache.RemoveByPatternAsync($"llm:{pattern}*", ct);
            _logger.LogInformation("Invalidated LLM cache entries matching pattern: {Pattern}", pattern);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to invalidate LLM cache by pattern: {Pattern}", pattern);
        }
    }

    public LlmCacheStatistics GetStatistics() => new()
    {
        TotalRequests = _totalRequests,
        CacheHits = _cacheHits,
        CacheMisses = _cacheMisses,
        EstimatedTokensSaved = _cacheHits * 800, // Avg tokens per cached response
        HitsByOperationType = _hitsByType.ToDictionary(k => k.Key, v => v.Value),
        LastReset = _startTime
    };
}
