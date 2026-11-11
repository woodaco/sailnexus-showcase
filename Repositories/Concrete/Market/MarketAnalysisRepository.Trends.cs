using Microsoft.EntityFrameworkCore;
using SailNexus.DTOs.Analytics;
using SailNexus.Models.Analytics;
using SailNexus.Models.Listings;
using SailNexus.Utilities;
using System.Globalization;
using System.Text.Json;

namespace SailNexus.Repositories.Concrete;

public partial class MarketAnalysisRepository
{

    public async Task<List<MarketTrend>> GetMarketTrendsAsync(string make, string model, int periodMonths = 12, CancellationToken cancellationToken = default)
    {
        var endDate = DateTime.UtcNow;
        var startDate = endDate.AddMonths(-periodMonths);
        var comparisonStartDate = startDate.AddMonths(-periodMonths); // For comparison period

        // Get current period data
        var currentPeriodListings = await _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model &&
                        bl.FirstSeenDate >= startDate && bl.FirstSeenDate <= endDate)
            .OrderBy(bl => bl.FirstSeenDate)
            .ToListAsync(cancellationToken);

        // Get comparison period data (previous period)
        var comparisonPeriodListings = await _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model &&
                        bl.FirstSeenDate >= comparisonStartDate && bl.FirstSeenDate < startDate)
            .OrderBy(bl => bl.FirstSeenDate)
            .ToListAsync(cancellationToken);

        var trends = new List<MarketTrend>();

        if (currentPeriodListings.Count >= 3) // Need minimum data points for statistical significance
        {
            // Monthly breakdown analysis
            var monthlyBreakdown = currentPeriodListings
                .GroupBy(l => new { l.FirstSeenDate.Year, l.FirstSeenDate.Month })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Date = new DateTime(g.Key.Year, g.Key.Month, 1),
                    Listings = g.ToList(),
                    AvgPrice = g.Average(l => l.Price),
                    MedianPrice = CalculateMedian(g.Select(l => l.Price).ToList()),
                    Count = g.Count(),
                    ActiveCount = g.Count(l => l.IsActive),
                    SoldCount = g.Count(l => !l.IsActive)
                })
                .OrderBy(m => m.Date)
                .ToList();

            // Advanced statistical analysis
            var prices = currentPeriodListings.Select(l => l.Price).ToList();
            var comparisonPrices = comparisonPeriodListings.Select(l => l.Price).ToList();

            var avgPrice = prices.Average();
            var medianPrice = CalculateMedian(prices);
            var stdDev = CalculateStandardDeviation(prices, avgPrice);
            var priceVolatility = stdDev / avgPrice * 100; // Coefficient of variation

            // Price trend analysis using linear regression
            var pricePoints = monthlyBreakdown.Select((m, i) => new { X = i, Y = (double)m.AvgPrice }).ToList();
            var priceTrendSlope = CalculateLinearRegression(pricePoints.Select(p => p.X).ToList(),
                                                          pricePoints.Select(p => p.Y).ToList());
            var priceTrendPercent = (decimal)(priceTrendSlope.Slope * monthlyBreakdown.Count / (double)avgPrice * 100);

            // Volume trend analysis
            var volumePoints = monthlyBreakdown.Select((m, i) => new { X = i, Y = (double)m.Count }).ToList();
            var volumeTrendSlope = CalculateLinearRegression(volumePoints.Select(v => v.X).ToList(),
                                                           volumePoints.Select(v => v.Y).ToList());

            // Days on market calculation for sold boats
            var soldListings = currentPeriodListings.Where(l => !l.IsActive).ToList();
            var avgDaysOnMarket = soldListings.Any()
                ? (int)soldListings.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days)
                : 0;

            // Inventory velocity (turnover rate)
            var inventoryVelocity = currentPeriodListings.Count > 0
                ? (decimal)soldListings.Count / currentPeriodListings.Count
                : 0m;

            // Demand score calculation based on multiple factors
            var demandScore = CalculateDemandScore(currentPeriodListings, comparisonPeriodListings,
                                                 priceTrendPercent, inventoryVelocity);

            // Year-over-year comparisons
            var currentAvgPrice = avgPrice;
            var comparisonAvgPrice = comparisonPrices.Any() ? comparisonPrices.Average() : avgPrice;
            var priceChangePercent = comparisonAvgPrice > 0
                ? ((currentAvgPrice - comparisonAvgPrice) / comparisonAvgPrice) * 100
                : 0;
            var priceChangeAmount = currentAvgPrice - comparisonAvgPrice;

            // Average length and price per foot
            var avgLength = currentPeriodListings
                .Where(l => l.LengthOverall.HasValue && l.LengthOverall > 0)
                .Select(l => l.LengthOverall!.Value)
                .DefaultIfEmpty(0)
                .Average();

            var avgPricePerFoot = avgLength > 0 ? avgPrice / avgLength : 0;

            // Seasonal adjustment based on current month
            var seasonalMultiplier = GetSeasonalMultiplier(DateTime.UtcNow.Month);
            var seasonallyAdjustedPrice = avgPrice / seasonalMultiplier;

            var trend = new MarketTrend
            {
                Make = make,
                Model = model,
                AveragePrice = avgPrice,
                MedianPrice = medianPrice,
                MinPrice = prices.Min(),
                MaxPrice = prices.Max(),
                AveragePricePerFoot = avgPricePerFoot,
                PriceChangePercent = priceChangePercent,
                PriceChangeAmount = priceChangeAmount,
                ActiveListingCount = currentPeriodListings.Count(l => l.IsActive),
                SoldListingCount = soldListings.Count,
                AverageDaysOnMarket = avgDaysOnMarket,
                InventoryVelocity = inventoryVelocity,
                PriceVolatility = priceVolatility,
                DemandScore = demandScore,
                TrendDate = DateTime.UtcNow,
                PeriodType = "monthly",
                PeriodStart = startDate,
                PeriodEnd = endDate
            };

            trends.Add(trend);

            // Create monthly detail trends if enough data
            if (monthlyBreakdown.Count >= 2)
            {
                foreach (var month in monthlyBreakdown.Take(6)) // Last 6 months detail
                {
                    var monthlyTrend = new MarketTrend
                    {
                        Make = make,
                        Model = model,
                        AveragePrice = month.AvgPrice,
                        MedianPrice = month.MedianPrice,
                        ActiveListingCount = month.ActiveCount,
                        SoldListingCount = month.SoldCount,
                        TrendDate = month.Date,
                        PeriodType = "monthly",
                        PeriodStart = month.Date,
                        PeriodEnd = month.Date.AddMonths(1).AddDays(-1),
                        DemandScore = CalculateMonthlyDemandScore(month.Listings)
                    };

                    trends.Add(monthlyTrend);
                }
            }
        }

        return trends;
    }

    public async Task<List<MarketTrend>> GetOverallMarketTrendsAsync(int periodMonths = 12, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddMonths(-periodMonths);

        var monthlyData = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= cutoffDate)
            .GroupBy(bl => new { bl.FirstSeenDate.Year, bl.FirstSeenDate.Month })
            .Select(g => new
            {
                Year = g.Key.Year,
                Month = g.Key.Month,
                Count = g.Count(),
                AvgPrice = g.Average(bl => bl.Price),
                MedianLength = g.Average(bl => bl.LengthOverall ?? 0m)
            })
            .OrderBy(x => x.Year).ThenBy(x => x.Month)
            .ToListAsync(cancellationToken);

        var trends = new List<MarketTrend>();

        if (monthlyData.Count >= 3)
        {
            // Create overall market trends using the database model properties
            var overallTrend = new MarketTrend
            {
                Make = "ALL",
                Model = "MARKET",
                AveragePrice = monthlyData.Average(md => md.AvgPrice),
                MedianPrice = CalculateMedian(monthlyData.Select(md => md.AvgPrice).ToList()),
                PriceChangePercent = (decimal)CalculateLinearTrend(monthlyData.Select(md => (double)md.AvgPrice).ToList()),
                ActiveListingCount = monthlyData.Sum(md => md.Count),
                SoldListingCount = 0, // Would need sold data
                AverageDaysOnMarket = 0, // Would need sold data
                PeriodStart = cutoffDate,
                PeriodEnd = DateTime.UtcNow,
                TrendDate = DateTime.UtcNow,
                PeriodType = "monthly"
            };

            trends.Add(overallTrend);
        }

        return trends;
    }

    public async Task CreateOrUpdateMarketTrendAsync(MarketTrend trend, CancellationToken cancellationToken = default)
    {
        var existing = await _context.MarketTrends.FirstOrDefaultAsync(t =>
            t.Make == trend.Make &&
            t.Model == trend.Model &&
            t.PeriodType == trend.PeriodType &&
            t.PeriodStart == trend.PeriodStart &&
            t.PeriodEnd == trend.PeriodEnd &&
            t.Region == trend.Region &&
            t.YearRange == trend.YearRange &&
            t.LengthRange == trend.LengthRange, cancellationToken);

        if (existing != null)
        {
            existing.AveragePrice = trend.AveragePrice;
            existing.MedianPrice = trend.MedianPrice;
            existing.AveragePricePerFoot = trend.AveragePricePerFoot;
            existing.MinPrice = trend.MinPrice;
            existing.MaxPrice = trend.MaxPrice;
            existing.PriceChangePercent = trend.PriceChangePercent;
            existing.PriceChangeAmount = trend.PriceChangeAmount;
            existing.ActiveListingCount = trend.ActiveListingCount;
            existing.SoldListingCount = trend.SoldListingCount;
            existing.AverageDaysOnMarket = trend.AverageDaysOnMarket;
            existing.InventoryVelocity = trend.InventoryVelocity;
            existing.PriceVolatility = trend.PriceVolatility;
            existing.DemandScore = trend.DemandScore;
            existing.TrendDate = DateTime.UtcNow;
        }
        else
        {
            trend.TrendDate = DateTime.UtcNow;
            _context.MarketTrends.Add(trend);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<List<TrendingBoatResult>> GetTrendingBoatsAsync(int periodDays = 30, int limit = 20, CancellationToken cancellationToken = default)
    {
        var endDate = DateTime.UtcNow;
        var currentPeriodStart = endDate.AddDays(-periodDays);
        var previousPeriodStart = currentPeriodStart.AddDays(-periodDays);

        // Get current period data
        var currentPeriodListings = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= currentPeriodStart && bl.FirstSeenDate <= endDate)
            .GroupBy(bl => new { bl.Make, bl.Model })
            .Select(g => new
            {
                Make = g.Key.Make ?? "Unknown",
                Model = g.Key.Model ?? "Unknown",
                Listings = g.ToList(),
                CurrentCount = g.Count(),
                CurrentAvgPrice = g.Average(bl => bl.Price),
                CurrentMedianPrice = CalculateMedian(g.Select(bl => bl.Price).ToList()),
                ActiveCount = g.Count(bl => bl.IsActive),
                SoldCount = g.Count(bl => !bl.IsActive),
                AvgDaysOnMarket = g.Where(bl => !bl.IsActive).Any()
                    ? g.Where(bl => !bl.IsActive).Average(bl => (bl.LastUpdatedDate - bl.FirstSeenDate).Days)
                    : 0,
                PriceVolatility = g.Count() > 1 ? CalculateStandardDeviation(g.Select(bl => bl.Price).ToList(), g.Average(bl => bl.Price)) : 0m
            })
            .ToListAsync(cancellationToken);

        // Get previous period data for comparison
        var previousPeriodData = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= previousPeriodStart && bl.FirstSeenDate < currentPeriodStart)
            .GroupBy(bl => new { bl.Make, bl.Model })
            .Select(g => new
            {
                Make = g.Key.Make ?? "Unknown",
                Model = g.Key.Model ?? "Unknown",
                PreviousCount = g.Count(),
                PreviousAvgPrice = g.Average(bl => bl.Price),
                PreviousAvgDaysOnMarket = g.Where(bl => !bl.IsActive).Any()
                    ? g.Where(bl => !bl.IsActive).Average(bl => (bl.LastUpdatedDate - bl.FirstSeenDate).Days)
                    : 0
            })
            .ToDictionaryAsync(x => new { x.Make, x.Model }, cancellationToken);

        // Get historical data for trend context (6 months)
        var historicalData = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= endDate.AddMonths(-6))
            .GroupBy(bl => new { bl.Make, bl.Model, Month = bl.FirstSeenDate.Month, Year = bl.FirstSeenDate.Year })
            .Select(g => new
            {
                Make = g.Key.Make ?? "Unknown",
                Model = g.Key.Model ?? "Unknown",
                Month = g.Key.Month,
                Year = g.Key.Year,
                MonthlyCount = g.Count(),
                MonthlyAvgPrice = g.Average(bl => bl.Price)
            })
            .ToListAsync(cancellationToken);

        var trendingResults = new List<TrendingBoatResult>();

        foreach (var current in currentPeriodListings.Where(c => c.CurrentCount >= 2)) // Minimum activity threshold
        {
            var key = new { current.Make, current.Model };
            var previous = previousPeriodData.GetValueOrDefault(key);

            // Calculate trending metrics
            var volumeGrowth = CalculateVolumeGrowth(current.CurrentCount, previous?.PreviousCount ?? 0);
            var priceChangePercent = CalculatePriceChange(current.CurrentAvgPrice, previous?.PreviousAvgPrice ?? current.CurrentAvgPrice);
            var velocityScore = CalculateMarketVelocity(current.ActiveCount, current.SoldCount, current.AvgDaysOnMarket);
            var searchInterestScore = CalculateSearchInterest(current.Listings, historicalData.Where(h => h.Make == current.Make && h.Model == current.Model).Cast<dynamic>().ToList());
            var marketMomentum = CalculateMarketMomentum(current, historicalData.Where(h => h.Make == current.Make && h.Model == current.Model).Cast<dynamic>().ToList());

            // Geographic diversity score
            var geoScore = CalculateGeographicDiversity(current.Listings);

            // Price competitiveness score
            var priceCompetitivenessScore = CalculatePriceCompetitiveness(current.CurrentAvgPrice, current.CurrentMedianPrice, current.PriceVolatility);

            // Composite trending score using weighted factors
            var trendingScore = CalculateCompositeTrendingScore(
                volumeGrowth, priceChangePercent, velocityScore,
                searchInterestScore, marketMomentum, geoScore, priceCompetitivenessScore);

            var result = new TrendingBoatResult
            {
                Make = current.Make,
                Model = current.Model,
                ListingCount = current.CurrentCount,
                AveragePrice = current.CurrentAvgPrice,
                PriceChangePercent = priceChangePercent,
                DaysOnMarketTrend = (int)CalculateDaysOnMarketTrend(current.AvgDaysOnMarket, previous?.PreviousAvgDaysOnMarket ?? 0)
            };

            // Add custom trending metrics (could extend DTO)
            var trendingMetrics = new Dictionary<string, decimal>
            {
                ["TrendingScore"] = trendingScore,
                ["VolumeGrowth"] = volumeGrowth,
                ["VelocityScore"] = velocityScore,
                ["SearchInterest"] = searchInterestScore,
                ["MarketMomentum"] = marketMomentum,
                ["GeographicSpread"] = geoScore,
                ["PriceCompetitiveness"] = priceCompetitivenessScore
            };

            trendingResults.Add(result);
        }

        // Sort by composite trending score and return top results
        return trendingResults
            .OrderByDescending(tr => CalculateOverallTrendingRank(tr, currentPeriodListings.Cast<dynamic>().ToList()))
            .Take(limit)
            .ToList();
    }

    // PRICE ANALYSIS OPERATIONS

}
