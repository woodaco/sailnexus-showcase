using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract.Analytics;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Ranks manufacturers by volume + price-trend + market share over a
/// configurable lookback window. Split out of the old god
/// <c>AnalyticsManager.TopPerformers</c> partial (T-0688 Wave C).
/// </summary>
public sealed class TopPerformersManager : ITopPerformersManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<TopPerformersManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public TopPerformersManager(
        SailboatNexusContext context,
        ILogger<TopPerformersManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public Task<List<TopPerformerDto>> GetTopPerformersAsync(int limit, int daysBack, SegmentFilter? segment, CancellationToken cancellationToken = default)
        => GetTopPerformersCoreAsync(limit, daysBack, segment, _context, CancellationToken.None);

    public Task<List<TopPerformerDto>> GetTopPerformersAsync(
        int limit,
        int daysBack,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken)
        => GetTopPerformersCoreAsync(limit, daysBack, segment, dbContext, cancellationToken);

    private async Task<List<TopPerformerDto>> GetTopPerformersCoreAsync(
        int limit,
        int daysBack,
        SegmentFilter? segment,
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        try
        {
            _logger.LogDebug("Fetching top performers with limit {Limit}, daysBack {DaysBack}, segment {Segment}", limit, daysBack, segment?.SavedSearchId);

            var cacheKey = $"analytics:performers:{limit}:{daysBack}:{segment?.SavedSearchId ?? 0}";

            return await _cacheService.GetOrSetAsync(
                cacheKey,
                async () =>
                {
                    var cutoffDate = DateTime.UtcNow.AddDays(-daysBack);

                    // Get total active listings for market share calculation (scoped to segment when filtered)
                    var activeQuery = AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment);
                    var totalActiveListings = await activeQuery.CountAsync(bl => bl.IsActive && !bl.IsDeleted, ct);

                    // Group listings by make and calculate metrics
                    var makeStats = await AnalyticsSegmentFilter.Apply(ctx.BoatListings.AsQueryable(), segment)
                        .Where(bl => bl.IsActive && !bl.IsDeleted && !string.IsNullOrEmpty(bl.Make))
                        .GroupBy(bl => bl.Make)
                        .Select(g => new
                        {
                            Make = g.Key,
                            Volume = g.Count(),
                            AvgPrice = g.Average(x => x.Price),
                            NewListings30d = g.Count(x => x.FirstSeenDate >= cutoffDate),
                            SoldListings30d = g.Count(x => x.SoldDate.HasValue && x.SoldDate >= cutoffDate),
                            Prices = g.Select(x => x.Price).ToList()
                        })
                        .OrderByDescending(x => x.Volume)
                        .Take(limit * 2)
                        .ToListAsync(ct);

                    // Calculate price changes by comparing current avg vs 30-day-ago avg
                    var performers = new List<TopPerformerDto>();
                    var rank = 1;

                    var topMakes = makeStats.Take(limit).ToList();
                    var topMakeNames = topMakes.Select(s => s.Make).ToList();
                    var midpoint = DateTime.UtcNow.AddDays(-15);

                    // Batch-load all historical prices for all top makes in a single query
                    var allHistoricalPrices = await ctx.PriceHistories
                        .Include(ph => ph.BoatListing)
                        .Where(ph => ph.BoatListing != null && topMakeNames.Contains(ph.BoatListing.Make) && ph.RecordedDate >= cutoffDate)
                        .Select(ph => new { Make = ph.BoatListing!.Make, ph.Price, ph.RecordedDate })
                        .ToListAsync(ct);

                    var pricesByMake = allHistoricalPrices.GroupBy(p => p.Make).ToDictionary(g => g.Key!, g => g.ToList());

                    foreach (var stat in topMakes)
                    {
                        decimal changePercent = 0;
                        if (pricesByMake.TryGetValue(stat.Make!, out var historicalPrices) && historicalPrices.Count > 1)
                        {
                            var oldAvg = historicalPrices
                                .Where(x => x.RecordedDate < midpoint)
                                .Select(x => x.Price)
                                .DefaultIfEmpty(stat.AvgPrice)
                                .Average();
                            var newAvg = historicalPrices
                                .Where(x => x.RecordedDate >= midpoint)
                                .Select(x => x.Price)
                                .DefaultIfEmpty(stat.AvgPrice)
                                .Average();

                            if (oldAvg > 0)
                            {
                                changePercent = (newAvg - oldAvg) / oldAvg * 100;
                            }
                        }

                        var trend = changePercent > 2 ? "up" : changePercent < -2 ? "down" : "stable";
                        var marketShare = totalActiveListings > 0 ? (decimal)stat.Volume / totalActiveListings * 100 : 0;

                        performers.Add(new TopPerformerDto
                        {
                            Rank = rank++,
                            Manufacturer = stat.Make ?? "Unknown",
                            Volume = stat.Volume,
                            AvgPrice = $"${stat.AvgPrice:N0}",
                            AvgPriceValue = stat.AvgPrice,
                            Change = changePercent >= 0 ? $"+{changePercent:F1}%" : $"{changePercent:F1}%",
                            ChangePercent = changePercent,
                            NewListings30d = stat.NewListings30d,
                            SoldListings30d = stat.SoldListings30d,
                            MarketShare = Math.Round(marketShare, 1),
                            Trend = trend
                        });
                    }

                    _logger.LogInformation("Generated {Count} top performers", performers.Count);
                    return performers;
                },
                AnalyticsCachePolicy.TopPerformers);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching top performers");
            return new List<TopPerformerDto>();
        }
    }
}
