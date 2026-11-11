using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SailNexus.Infrastructure;

/// <summary>
/// High-performance LLM response caching service with hash-based deduplication.
/// Provides multi-tier caching (memory + Redis) for expensive LLM operations.
/// </summary>
public interface ILlmCacheService
{
    /// <summary>
    /// Get cached LLM response or generate new one. Uses SHA256 hashing for cache keys.
    /// </summary>
    /// <typeparam name="T">Response type</typeparam>
    /// <param name="operationType">Type of LLM operation (market_context, recommendation_insights, ai_analysis)</param>
    /// <param name="cacheKeyData">Data to hash for cache key (e.g., request parameters)</param>
    /// <param name="generator">Factory function to generate response if not cached</param>
    /// <param name="ttl">Optional TTL override (defaults based on operation type)</param>
    /// <param name="cancellationToken">Cancellation token</param>
    Task<T> GetOrGenerateAsync<T>(
        string operationType,
        object cacheKeyData,
        Func<Task<T>> generator,
        TimeSpan? ttl = null,
        CancellationToken cancellationToken = default);

    string ComputeHash(string operationType, object data);

    Task InvalidateByPatternAsync(string pattern, CancellationToken ct = default);

    LlmCacheStatistics GetStatistics();
}

public class LlmCacheStatistics
{
    public long TotalRequests { get; set; }
    public long CacheHits { get; set; }
    public long CacheMisses { get; set; }
    public decimal HitRatePercent => TotalRequests > 0 ? (decimal)CacheHits / TotalRequests * 100 : 0;
    public long EstimatedTokensSaved { get; set; }
    public Dictionary<string, long> HitsByOperationType { get; set; } = new();
    public DateTime LastReset { get; set; } = DateTime.UtcNow;
}
