using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Demand analysis impl. Split out of the old god
/// <c>MarketAnalysisManager.Demand</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class MarketDemandManager : IMarketDemandManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<MarketDemandManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public MarketDemandManager(
        SailboatNexusContext context,
        ILogger<MarketDemandManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public async Task<DemandAnalysisDto> GetDemandAnalysisAsync(DemandAnalysisRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing demand for category: {Category}, location: {Location}", request.Category, request.Location);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:demand:{request.Category ?? "all"}:{request.Location ?? "all"}:{request.Days}",
                async () =>
                {
                    var startDate = DateTime.UtcNow.AddDays(-request.Days);

                    var query = _context.BoatListings
                        .AsNoTracking()
                        .Where(b => !b.IsDeleted);

                    if (!string.IsNullOrEmpty(request.Category))
                    {
                        query = query.Where(b => b.BoatType == request.Category);
                    }

                    if (!string.IsNullOrEmpty(request.Location))
                    {
                        query = query.Where(b => b.State == request.Location || b.City == request.Location);
                    }

                    if (request.MinPrice.HasValue)
                    {
                        query = query.Where(b => b.Price >= request.MinPrice.Value);
                    }
                    if (request.MaxPrice.HasValue)
                    {
                        query = query.Where(b => b.Price <= request.MaxPrice.Value);
                    }

                    var allListings = await query.ToListAsync(cancellationToken);
                    var activeListings = allListings.Count(b => b.IsActive);
                    var recentSales = allListings.Count(b => b.SoldDate.HasValue && b.SoldDate >= startDate);

                    var soldBoats = allListings
                        .Where(b => b.SoldDate.HasValue)
                        .Select(b => new
                        {
                            Boat = b,
                            DaysToSell = (b.SoldDate!.Value - b.FirstSeenDate).TotalDays
                        })
                        .Where(x => x.DaysToSell >= 0)
                        .ToList();

                    var avgTimeToSell = soldBoats.Any()
                        ? (decimal)soldBoats.Average(x => x.DaysToSell)
                        : 0m;

                    var salesVelocity = activeListings > 0 ? (decimal)recentSales / activeListings : 0m;
                    var timeToSellScore = avgTimeToSell > 0 ? Math.Max(0, 10 - avgTimeToSell / 10) : 5m;
                    var demandScore = Math.Min(10m, salesVelocity * 5 + timeToSellScore * 0.5m);

                    var halfPeriod = request.Days / 2;
                    var midDate = DateTime.UtcNow.AddDays(-halfPeriod);
                    var recentPeriodSales = allListings.Count(b => b.SoldDate.HasValue && b.SoldDate >= midDate);
                    var olderPeriodSales = allListings.Count(b => b.SoldDate.HasValue && b.SoldDate >= startDate && b.SoldDate < midDate);

                    var marketTrend = recentPeriodSales > olderPeriodSales ? "Increasing" :
                                      recentPeriodSales < olderPeriodSales ? "Decreasing" : "Stable";

                    return new DemandAnalysisDto
                    {
                        Category = request.Category ?? "All Categories",
                        DemandScore = Math.Round(demandScore, 1),
                        ActiveListings = activeListings,
                        RecentSales = recentSales,
                        AverageTimeToSell = Math.Round(avgTimeToSell, 1),
                        MarketTrend = marketTrend
                    };
                },
                AnalyticsCachePolicy.MarketTrends);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing demand");
            throw;
        }
    }
}
