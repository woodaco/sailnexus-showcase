using SailNexus.Infrastructure;

namespace SailNexus.Services.Analytics;

public sealed class AnalyticsCacheInvalidator : IAnalyticsCacheInvalidator
{
    private readonly ICacheService _cache;
    private readonly ILogger<AnalyticsCacheInvalidator> _logger;

    public AnalyticsCacheInvalidator(ICacheService cache, ILogger<AnalyticsCacheInvalidator> logger)
    {
        _cache = cache;
        _logger = logger;
    }

    public async Task InvalidateListingScopedAsync(int listingId, bool marketAggregatesAlsoChanged, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.ListingScopePattern(listingId), cancellationToken);
        _logger.LogDebug("Invalidated analytics cache for listing {ListingId}", listingId);

        if (marketAggregatesAlsoChanged)
        {
            await InvalidateMarketWideAsync(cancellationToken);
        }
    }

    public async Task InvalidateUserScopedAsync(int userId, CancellationToken cancellationToken = default)
    {
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.UserScopePattern(userId), cancellationToken);
        _logger.LogDebug("Invalidated analytics cache for user {UserId}", userId);
    }

    public async Task InvalidateSegmentScopedAsync(string segmentKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(segmentKey)) return;
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.SegmentScopePattern(segmentKey), cancellationToken);
        _logger.LogDebug("Invalidated analytics cache for segment {SegmentKey}", segmentKey);
    }

    public async Task InvalidateMarketWideAsync(CancellationToken cancellationToken = default)
    {
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.MarketScopePattern(), cancellationToken);
        // Segment-scoped aggregates include market-derived rollups; clear them too.
        await _cache.RemoveByPatternAsync($"{AnalyticsCacheKeys.Root}:segment:*", cancellationToken);
        _logger.LogInformation("Invalidated market-wide analytics caches");
    }

    public async Task InvalidateAdminAsync(CancellationToken cancellationToken = default)
    {
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.AdminScopePattern(), cancellationToken);
        _logger.LogDebug("Invalidated admin analytics caches");
    }

    public async Task InvalidateQualityAsync(CancellationToken cancellationToken = default)
    {
        await _cache.RemoveByPatternAsync(AnalyticsCacheKeys.QualityScopePattern(), cancellationToken);
        _logger.LogDebug("Invalidated data-quality analytics caches");
    }
}
