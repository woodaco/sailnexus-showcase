using Microsoft.Extensions.Caching.Distributed;
using SailNexus.Monitoring;
using StackExchange.Redis;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Redis-backed idempotency service for scraper callback messages.
/// Replaces the in-memory ConcurrentDictionary approach with distributed cache
/// so that idempotency is preserved across application restarts and multiple instances.
/// </summary>
public class ScraperIdempotencyService : IScraperIdempotencyService
{
    private static readonly TimeSpan DefaultTtl = TimeSpan.FromHours(2);
    private static readonly byte[] MarkerValue = new byte[] { 1 };

    // Metric names mirror the Prometheus snake_case style used elsewhere
    // in MetricsService (`scraper_*`, `cache_*`). Operators chart these to
    // see how often Redis goes unreachable; without them, the only signal
    // was a quiet `LogWarning` per call.
    internal const string RedisUnreachableMetric = "redis_unreachable_total";

    private readonly IDistributedCache _cache;
    private readonly IMetricsService _metrics;
    private readonly ILogger<ScraperIdempotencyService> _logger;

    public ScraperIdempotencyService(
        IDistributedCache cache,
        IMetricsService metrics,
        ILogger<ScraperIdempotencyService> logger)
    {
        _cache = cache ?? throw new ArgumentNullException(nameof(cache));
        _metrics = metrics ?? throw new ArgumentNullException(nameof(metrics));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<bool> IsProcessedAsync(string stream, string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        var key = BuildKey(stream, messageId);

        try
        {
            var value = await _cache.GetAsync(key).ConfigureAwait(false);
            return value is not null;
        }
        catch (Exception ex)
        {
            if (IsRedisUnreachable(ex))
            {
                _metrics.IncrementCounter(RedisUnreachableMetric, new[] { "service:scraper-idempotency", "op:get" });
            }
            _logger.LogWarning(ex, "Failed to check idempotency key {Key}. Treating as not processed to avoid data loss", key);
            return false;
        }
    }

    public async Task MarkProcessedAsync(string stream, string messageId, TimeSpan? ttl = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);

        var key = BuildKey(stream, messageId);
        var effectiveTtl = ttl ?? DefaultTtl;

        var options = new DistributedCacheEntryOptions
        {
            AbsoluteExpirationRelativeToNow = effectiveTtl
        };

        try
        {
            await _cache.SetAsync(key, MarkerValue, options).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (IsRedisUnreachable(ex))
            {
                _metrics.IncrementCounter(RedisUnreachableMetric, new[] { "service:scraper-idempotency", "op:set" });
            }
            _logger.LogWarning(ex, "Failed to set idempotency key {Key}. Message may be reprocessed on retry", key);
        }
    }

    internal static string BuildKey(string stream, string messageId)
    {
        return $"scraper:processed:{stream}:{messageId}";
    }

    private static bool IsRedisUnreachable(Exception ex) =>
        ex is RedisConnectionException
        || ex is RedisTimeoutException
        || ex.InnerException is RedisConnectionException
        || ex.InnerException is RedisTimeoutException;
}
