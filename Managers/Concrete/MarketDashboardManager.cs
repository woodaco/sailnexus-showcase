using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Listings;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Aggregate market dashboard impl. Composes <see cref="IMarketSegmentsManager"/>
/// + <see cref="IMarketOpportunitiesManager"/>. Split out of the old god
/// <c>MarketAnalysisManager.Dashboard</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketDashboardManager : IMarketDashboardManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketDashboardManager> _logger;
    private readonly IAnalyticsCache _cacheService;
    private readonly IMarketSegmentsManager _segmentsManager;
    private readonly IMarketOpportunitiesManager _opportunitiesManager;

    public MarketDashboardManager(
        SailboatNexusContext context,
        ILogger<MarketDashboardManager> logger,
        IAnalyticsCache cacheService,
        IMarketSegmentsManager segmentsManager,
        IMarketOpportunitiesManager opportunitiesManager)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
        _segmentsManager = segmentsManager ?? throw new ArgumentNullException(nameof(segmentsManager));
        _opportunitiesManager = opportunitiesManager ?? throw new ArgumentNullException(nameof(opportunitiesManager));
    }

    public async Task<MarketDashboardDto> GetMarketDashboardAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Getting market dashboard data");

        try
        {
            return await _cacheService.GetOrSetAsync(
                "market:dashboard",
                async () =>
                {
                    var activeListings = await _context.BoatListings
                        .AsNoTracking()
                        .Where(b => b.IsActive && !b.IsDeleted)
                        .ToListAsync(cancellationToken);

                    var totalListings = activeListings.Count;
                    var avgPrice = activeListings.Any() ? activeListings.Average(b => b.Price) : 0m;
                    var marketCap = totalListings * avgPrice;

                    var lastMonth = DateTime.UtcNow.AddMonths(-1);
                    var twoMonthsAgo = DateTime.UtcNow.AddMonths(-2);

                    var lastMonthCount = activeListings.Count(b => b.FirstSeenDate >= lastMonth);
                    var previousMonthCount = activeListings.Count(b => b.FirstSeenDate >= twoMonthsAgo && b.FirstSeenDate < lastMonth);

                    var momGrowth = previousMonthCount > 0
                        ? (decimal)(lastMonthCount - previousMonthCount) / previousMonthCount * 100
                        : 0m;

                    var activeDealers = activeListings
                        .Where(b => !string.IsNullOrEmpty(b.BrokerName))
                        .Select(b => b.BrokerName)
                        .Distinct()
                        .Count();

                    var topSegments = await _segmentsManager.GetMarketSegmentsAsync(true);

                    var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
                    var recentTrends = new List<TrendDataPoint>();
                    for (int i = 0; i < 5; i++)
                    {
                        var weekStart = thirtyDaysAgo.AddDays(i * 7);
                        var weekEnd = weekStart.AddDays(7);

                        var weekListings = activeListings
                            .Where(b => b.FirstSeenDate >= weekStart && b.FirstSeenDate < weekEnd)
                            .ToList();

                        if (weekListings.Any())
                        {
                            recentTrends.Add(new TrendDataPoint
                            {
                                Date = weekStart,
                                Value = weekListings.Average(b => b.Price),
                                Category = "Average Price"
                            });
                        }
                    }

                    var sentimentScore = CalculateMarketSentiment(activeListings);
                    var sentimentLabel = sentimentScore >= 7 ? "Optimistic" :
                                         sentimentScore >= 5 ? "Neutral" : "Cautious";

                    var opportunities = new List<MarketOpportunityDto>();
                    try
                    {
                        var opportunityResult = await _opportunitiesManager.GetMarketOpportunitiesAsync(new MarketOpportunityRequest());
                        opportunities.Add(opportunityResult);
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Could not fetch market opportunities for dashboard");
                    }

                    return new MarketDashboardDto
                    {
                        Overview = new AnalyticsMarketOverview
                        {
                            TotalListings = totalListings,
                            AveragePrice = avgPrice,
                            MarketCapitalization = marketCap,
                            MonthOverMonthGrowth = momGrowth,
                            ActiveDealers = activeDealers,
                            OverallTrend = momGrowth > 0 ? "Growing" : momGrowth < 0 ? "Declining" : "Stable"
                        },
                        TopSegments = topSegments.Take(5).ToList(),
                        RecentTrends = recentTrends,
                        CurrentSentiment = new MarketSentimentDto
                        {
                            SentimentScore = sentimentScore,
                            SentimentLabel = sentimentLabel,
                            CategorySentiment = topSegments.Take(5).ToDictionary(
                                s => s.SegmentName,
                                s => s.TrendDirection == "Up" ? 7.5m : s.TrendDirection == "Down" ? 4.5m : 6m
                            ),
                            Trends = new List<SentimentTrend>(),
                            KeyFactors = new List<string>
                            {
                                $"{lastMonthCount} new listings this month",
                                $"Market {(momGrowth > 0 ? "expanding" : "stabilizing")}",
                                $"{activeDealers} active dealers"
                            },
                            LastUpdated = DateTime.UtcNow
                        },
                        TopOpportunities = opportunities,
                        KeyMetrics = new Dictionary<string, object>
                        {
                            { "AvgDaysOnMarket", activeListings.Any() ? (int)activeListings.Average(b => (DateTime.UtcNow - b.FirstSeenDate).TotalDays) : 0 },
                            { "SaleToListRatio", $"{(totalListings > 0 ? (decimal)activeListings.Count(b => b.SoldDate.HasValue) / totalListings * 100 : 0):F1}%" },
                            { "PriceRange", $"${(activeListings.Any() ? activeListings.Min(b => b.Price) : 0m):N0} - ${(activeListings.Any() ? activeListings.Max(b => b.Price) : 0m):N0}" },
                            { "ActiveInventory", totalListings }
                        }
                    };
                },
                AnalyticsCachePolicy.MarketDashboard);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market dashboard");
            throw;
        }
    }

    // Helper method to calculate market sentiment score
    private static decimal CalculateMarketSentiment(List<BoatListing> listings)
    {
        if (!listings.Any()) return 5m;

        // Calculate based on multiple factors
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        var sixtyDaysAgo = DateTime.UtcNow.AddDays(-60);

        // 1. Price trend (rising = positive)
        var recentListings = listings.Where(b => b.FirstSeenDate >= thirtyDaysAgo).ToList();
        var olderListings = listings
            .Where(b => b.FirstSeenDate >= sixtyDaysAgo && b.FirstSeenDate < thirtyDaysAgo)
            .ToList();

        var recentAvgPrice = recentListings.Count > 0 ? recentListings.Average(b => b.Price) : 0m;
        var olderAvgPrice = olderListings.Count > 0 ? olderListings.Average(b => b.Price) : recentAvgPrice;

        var priceTrendScore = olderAvgPrice > 0
            ? recentAvgPrice >= olderAvgPrice ? 7m : 4m
            : 5m;

        // 2. Sales velocity (faster = positive)
        var recentSales = listings.Count(b => b.SoldDate.HasValue && b.SoldDate >= thirtyDaysAgo);
        var olderSales = listings.Count(b => b.SoldDate.HasValue && b.SoldDate >= sixtyDaysAgo && b.SoldDate < thirtyDaysAgo);

        var salesVelocityScore = recentSales >= olderSales ? 7m : 4m;

        // 3. New listings ratio (higher = positive market)
        var newListings = listings.Count(b => b.FirstSeenDate >= thirtyDaysAgo);
        var totalActive = listings.Count(b => b.IsActive);
        var newListingsRatio = totalActive > 0 ? (decimal)newListings / totalActive : 0.5m;

        var newListingsScore = newListingsRatio > 0.2m ? 7m : newListingsRatio > 0.1m ? 5m : 3m;

        // Average the scores
        return Math.Round((priceTrendScore + salesVelocityScore + newListingsScore) / 3, 1);
    }
}
