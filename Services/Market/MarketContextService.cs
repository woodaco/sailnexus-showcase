using SailNexus.DTOs.Market;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Market;

public sealed class MarketContextService : IMarketContextService
{
    private const int MinDataPoints = 5;
    private static readonly TimeSpan NarrativeCacheTtl = SailNexus.Services.Analytics.AnalyticsCachePolicy.MarketContextNarrative;

    private readonly IMarketStatisticsCalculator _stats;
    private readonly IMarketNarrativeClient _narrative;
    private readonly ILlmCacheService _cache;
    private readonly ILogger<MarketContextService> _logger;

    public MarketContextService(
        IMarketStatisticsCalculator stats,
        IMarketNarrativeClient narrative,
        ILlmCacheService cache,
        ILogger<MarketContextService> logger)
    {
        _stats = stats;
        _narrative = narrative;
        _cache = cache;
        _logger = logger;
    }

    public async Task<MarketContext> GetAsync(MarketQuery query, CancellationToken cancellationToken)
    {
        var stats = await _stats.ComputeAsync(query, cancellationToken);

        if (stats.DataPointCount < MinDataPoints)
        {
            var msg = stats.DataPointCount == 0
                ? "No active listings match these filters — broaden price, length, or location."
                : $"Only {stats.DataPointCount} active listings match these filters — not enough to analyse confidently.";
            return MarketContextAssembler.InsufficientData(stats, msg);
        }

        MarketNarrative narrative;
        try
        {
            var cacheKey = new
            {
                stats.SegmentKey,
                TotalListings = stats.TotalActiveListings,
                AvgPriceBucket = (int)(stats.AveragePrice / 1000m),
                InventoryBucket = (int)((stats.InventoryChangePct30d ?? 0m) / 5m),
            };

            narrative = await _cache.GetOrGenerateAsync(
                operationType: "market_context_narrative",
                cacheKeyData: cacheKey,
                generator: () => _narrative.GenerateAsync(stats, query, cancellationToken),
                ttl: NarrativeCacheTtl,
                cancellationToken: cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Market context narrative failed — returning stats-only view");
            return MarketContextAssembler.StatsOnly(stats);
        }

        if (string.Equals(narrative.Verdict, "insufficient_data", StringComparison.OrdinalIgnoreCase))
        {
            return MarketContextAssembler.StatsOnly(stats);
        }

        return MarketContextAssembler.Compose(stats, narrative, MarketContextStatus.Ok);
    }
}
