using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.Managers.Abstract;
using SailNexus.Services.Analytics;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Inventory analysis + seasonal patterns impl. Split out of the old god
/// <c>MarketAnalysisManager.Inventory</c> partial (T-0688 Wave F slice).
/// </summary>
public sealed class InventoryAnalysisManager : IInventoryAnalysisManager
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<InventoryAnalysisManager> _logger;
    private readonly IAnalyticsCache _cacheService;

    public InventoryAnalysisManager(
        SailboatNexusContext context,
        ILogger<InventoryAnalysisManager> logger,
        IAnalyticsCache cacheService)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _cacheService = cacheService ?? throw new ArgumentNullException(nameof(cacheService));
    }

    public async Task<InventoryAnalysisDto> GetInventoryAnalysisAsync(string? location = null, string? manufacturer = null, int? minYear = null, int? maxYear = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing inventory for location: {Location}, manufacturer: {Manufacturer}", location, manufacturer);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:inventory:{location ?? "all"}:{manufacturer ?? "all"}:{minYear ?? 0}:{maxYear ?? 0}",
                async () =>
                {
                    var query = _context.BoatListings
                        .AsNoTracking()
                        .Where(b => !b.IsDeleted);

                    if (!string.IsNullOrEmpty(location))
                    {
                        query = query.Where(b => b.State == location || b.City == location);
                    }

                    if (!string.IsNullOrEmpty(manufacturer))
                    {
                        query = query.Where(b => b.Make == manufacturer);
                    }

                    if (minYear.HasValue)
                    {
                        query = query.Where(b => b.Year >= minYear.Value);
                    }

                    if (maxYear.HasValue)
                    {
                        query = query.Where(b => b.Year <= maxYear.Value);
                    }

                    var allListings = await query.ToListAsync(cancellationToken);
                    var activeListings = allListings.Where(b => b.IsActive).ToList();
                    var totalInventory = activeListings.Count;
                    var avgPrice = activeListings.Any() ? activeListings.Average(b => b.Price) : 0m;

                    var avgDaysOnMarket = activeListings.Any()
                        ? (int)activeListings.Average(b => (DateTime.UtcNow - b.FirstSeenDate).TotalDays)
                        : 0;

                    var quarterStart = DateTime.UtcNow.AddDays(-90);
                    var sold = allListings.Count(b => b.SoldDate.HasValue && b.SoldDate >= quarterStart);
                    var turnoverRate = totalInventory > 0 ? (decimal)sold / (totalInventory + sold) * 100 : 0m;

                    var trends = new List<InventoryTrendPoint>();
                    for (int i = 3; i >= 0; i--)
                    {
                        var monthStart = DateTime.UtcNow.AddMonths(-i);
                        var monthEnd = monthStart.AddMonths(1);

                        var monthListings = allListings
                            .Where(b => b.FirstSeenDate < monthEnd && (b.SoldDate == null || b.SoldDate >= monthStart))
                            .ToList();

                        if (monthListings.Any())
                        {
                            trends.Add(new InventoryTrendPoint
                            {
                                Date = monthStart,
                                Count = monthListings.Count,
                                AvgPrice = monthListings.Average(b => b.Price)
                            });
                        }
                    }

                    return new InventoryAnalysisDto
                    {
                        Location = location ?? "All Locations",
                        Manufacturer = manufacturer ?? "All Manufacturers",
                        TotalInventory = totalInventory,
                        AveragePrice = avgPrice,
                        AverageDaysOnMarket = avgDaysOnMarket,
                        TurnoverRate = $"{turnoverRate:F1}% quarterly",
                        Trends = trends
                    };
                },
                AnalyticsCachePolicy.InventoryAnalysis);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing inventory");
            throw;
        }
    }

    public async Task<SeasonalPatternsDto> GetSeasonalPatternsAsync(int years, string? category = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Analyzing seasonal patterns for {Years} years, category: {Category}", years, category);

        try
        {
            return await _cacheService.GetOrSetAsync(
                $"market:seasonal:{years}:{category ?? "all"}",
                async () =>
                {
                    var startDate = DateTime.UtcNow.AddYears(-years);

                    var query = _context.BoatListings
                        .AsNoTracking()
                        .Where(b => !b.IsDeleted && b.FirstSeenDate >= startDate);

                    if (!string.IsNullOrEmpty(category))
                    {
                        query = query.Where(b => b.BoatType == category);
                    }

                    var listings = await query.ToListAsync(cancellationToken);

                    // Gate on data sufficiency: with only a handful of listings
                    // spread across one or two months, "Peak demand: April" is a
                    // degenerate single-month conclusion (T-0450). Require at
                    // least 6 distinct months of FirstSeenDate history before we
                    // claim any seasonal pattern is real.
                    var distinctMonths = listings
                        .Select(b => b.FirstSeenDate.Month)
                        .Distinct()
                        .Count();

                    if (!listings.Any() || distinctMonths < 6)
                    {
                        return new SeasonalPatternsDto
                        {
                            Category = category ?? "All Categories",
                            MonthlyPatterns = new Dictionary<string, SeasonalMetrics>(),
                            YearlyTrends = new List<SeasonalTrend>(),
                            BestSellingMonths = new List<string>(),
                            PeakDemandPeriod = string.Empty
                        };
                    }

                    var annualAvgPrice = listings.Average(b => b.Price);
                    var annualAvgVolume = listings.Count / years;

                    var monthlyData = listings
                        .GroupBy(b => b.FirstSeenDate.Month)
                        .Select(g =>
                        {
                            var monthName = new DateTime(2000, g.Key, 1).ToString("MMMM");
                            var avgPrice = g.Average(b => b.Price);
                            var count = g.Count();

                            var soldInMonth = g
                                .Where(b => b.SoldDate.HasValue && b.SoldDate.Value.Month == g.Key)
                                .Select(b => (b.SoldDate!.Value - b.FirstSeenDate).TotalDays)
                                .Where(days => days >= 0)
                                .ToList();

                            var avgDaysToSell = soldInMonth.Any() ? (decimal)soldInMonth.Average() : 0m;
                            var demandScore = annualAvgVolume > 0 ? (decimal)count / annualAvgVolume : 1m;

                            return new
                            {
                                Month = monthName,
                                Metrics = new SeasonalMetrics
                                {
                                    AveragePrice = avgPrice,
                                    ListingCount = count,
                                    DemandScore = demandScore,
                                    AverageDaysToSell = avgDaysToSell,
                                    PriceVsAverage = annualAvgPrice > 0 ? (avgPrice / annualAvgPrice - 1) * 100 : 0,
                                    VolumeVsAverage = annualAvgVolume > 0 ? ((decimal)count / annualAvgVolume - 1) * 100 : 0,
                                    TrendDirection = demandScore > 1.1m ? "Up" : demandScore < 0.9m ? "Down" : "Stable"
                                }
                            };
                        })
                        .OrderBy(x => DateTime.ParseExact(x.Month, "MMMM", System.Globalization.CultureInfo.InvariantCulture).Month)
                        .ToDictionary(x => x.Month, x => x.Metrics);

                    var bestSellingMonths = monthlyData
                        .OrderByDescending(kvp => kvp.Value.ListingCount)
                        .Take(3)
                        .Select(kvp => kvp.Key)
                        .ToList();

                    var peakDemandPeriod = bestSellingMonths.Any()
                        ? string.Join(", ", bestSellingMonths)
                        : "Year-round";

                    return new SeasonalPatternsDto
                    {
                        Category = category ?? "All Categories",
                        MonthlyPatterns = monthlyData,
                        YearlyTrends = new List<SeasonalTrend>(),
                        BestSellingMonths = bestSellingMonths,
                        PeakDemandPeriod = peakDemandPeriod
                    };
                },
                AnalyticsCachePolicy.SeasonalPatterns);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing seasonal patterns");
            throw;
        }
    }
}
