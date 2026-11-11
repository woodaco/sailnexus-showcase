using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;
using SemanticDto = SailNexus.DTOs.Semantic;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Market segment aggregation impl. Split out of the old god
/// <c>MarketAnalysisManager.Segments</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketSegmentsManager : IMarketSegmentsManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketSegmentsManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketSegmentsManager(
        SailboatNexusContext context,
        ILogger<MarketSegmentsManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public async Task<List<SemanticDto.MarketSegmentDto>> GetMarketSegmentsAsync(bool includeMetrics = true, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting market segments, includeMetrics: {IncludeMetrics}", includeMetrics);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:segments:{includeMetrics}",
                async () =>
                {
                    var activeListings = await _context.BoatListings
                        .AsNoTracking()
                        .Where(b => b.IsActive && !b.IsDeleted)
                        .ToListAsync(cancellationToken);

                    if (!activeListings.Any())
                    {
                        return new List<SemanticDto.MarketSegmentDto>();
                    }

                    var totalCount = activeListings.Count;

                    var segments = activeListings
                        .Where(b => !string.IsNullOrEmpty(b.BoatType))
                        .GroupBy(b => b.BoatType!)
                        .Select(g =>
                        {
                            var count = g.Count();
                            var avgPrice = g.Average(b => b.Price);
                            var marketShare = (decimal)count / totalCount * 100;

                            var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
                            var sixtyDaysAgo = DateTime.UtcNow.AddDays(-60);
                            var recentCount = g.Count(b => b.FirstSeenDate >= thirtyDaysAgo);
                            var olderCount = g.Count(b => b.FirstSeenDate >= sixtyDaysAgo && b.FirstSeenDate < thirtyDaysAgo);

                            var trendDirection = olderCount > 0
                                ? recentCount > olderCount ? "Up" : recentCount < olderCount ? "Down" : "Stable"
                                : "Stable";

                            return new SemanticDto.MarketSegmentDto
                            {
                                SegmentName = g.Key,
                                Count = count,
                                AveragePrice = avgPrice,
                                MarketShare = marketShare,
                                TrendDirection = trendDirection
                            };
                        })
                        .OrderByDescending(s => s.Count)
                        .ToList();

                    return segments;
                },
                AnalyticsCachePolicy.MarketSegments);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market segments");
            throw;
        }
    }
}
