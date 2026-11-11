using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Boats;

namespace SailNexus.Managers.Concrete.Boats;

/// <summary>
/// Market-wide statistics + criteria-bound market analysis (12-month
/// growth forecast included). Behavior-preserving lift from
/// <c>BoatListingsManager.Market.cs</c> as part of T-0688 (Wave G).
/// </summary>
public sealed class BoatListingMarketManager : IBoatListingMarketManager
{
    private readonly Repositories.Abstract.IListingRepository _listingRepository;
    private readonly IBoatListingSearchManager _searchManager;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<BoatListingMarketManager> _logger;

    public BoatListingMarketManager(
        Repositories.Abstract.IListingRepository listingRepository,
        IBoatListingSearchManager searchManager,
        SailboatNexusContext context,
        ILogger<BoatListingMarketManager> logger)
    {
        _listingRepository = listingRepository;
        _searchManager = searchManager;
        _context = context;
        _logger = logger;
    }

    public async Task<MarketStatsResponse> GetMarketStatsAsync(CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("Getting market statistics");

            var totalListings = await _listingRepository.CountActiveAsync();
            var avgPrice = await _listingRepository.GetAveragePriceAsync();
            var medianPrice = await _listingRepository.GetMedianPriceAsync();
            var newListings = await _listingRepository.CountCreatedSinceAsync(DateTime.UtcNow.AddDays(-7));
            var avgDaysOnMarket = await _listingRepository.GetAverageDaysOnMarketAsync();
            var priceChange = await _listingRepository.GetPriceChangePercentageAsync(30);

            var topMakes = await _listingRepository.GetTopMakesAsync(5);
            var priceRanges = await _listingRepository.GetPriceDistributionAsync();
            var regionData = await _listingRepository.GetRegionDistributionAsync();
            var priceHistory = await _listingRepository.GetPriceHistoryAsync(6);

            var makeChanges = await CalculateMakePriceChangesAsync(topMakes, 30, ct);

            var insights = GenerateMarketInsights(priceChange, avgDaysOnMarket, topMakes, priceRanges);

            var response = new MarketStatsResponse
            {
                TotalListings = totalListings,
                AvgPrice = avgPrice ?? 0,
                MedianPrice = medianPrice ?? 0,
                PriceChange = Math.Round(priceChange, 2),
                NewListings = newListings,
                AvgDaysOnMarket = avgDaysOnMarket,
                TopMakes = topMakes.Select(tm => new TopMake
                {
                    Name = tm.Make,
                    Count = tm.Count,
                    AvgPrice = Math.Round(tm.AvgPrice, 0),
                    Change = Math.Round(makeChanges.GetValueOrDefault(tm.Make, 0m), 2)
                }).ToList(),
                PriceRanges = priceRanges.Select(pr => new PriceDistributionBucket
                {
                    Range = pr.Range,
                    Count = pr.Count,
                    Percentage = Math.Round(pr.Percentage, 1)
                }).ToList(),
                RegionData = regionData.Select(rd => new RegionData
                {
                    Region = rd.Region,
                    Count = rd.Count,
                    AvgPrice = Math.Round(rd.AvgPrice, 0)
                }).ToList(),
                PriceHistory = priceHistory.Select(ph => new MonthlyMarketTrend
                {
                    Month = FormatMonth(ph.Month),
                    AvgPrice = Math.Round(ph.AvgPrice, 0),
                    Listings = ph.Count
                }).ToList(),
                Insights = insights
            };

            _logger.LogDebug("Successfully retrieved market statistics: {TotalListings} listings, avg price ${AvgPrice}",
                totalListings, avgPrice);

            return response;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving market statistics");
            throw;
        }
    }

    public async Task<MarketAnalysisResult> GetMarketAnalysisAsync(MarketAnalysisRequest request, CancellationToken ct = default)
    {
        try
        {
            _logger.LogDebug("Getting market analysis with request: {@Request}", request);

            var searchRequest = new BoatListingSearchRequest
            {
                Page = 1,
                PageSize = int.MaxValue,
                MinLength = request.MinLength,
                MaxLength = request.MaxLength,
                MinYear = request.MinYear,
                MaxYear = request.MaxYear,
                Makes = !string.IsNullOrWhiteSpace(request.Make) ? new List<string> { request.Make } : null
            };

            var searchResult = await _searchManager.GetBoatsAsync(searchRequest, ct);
            var boats = searchResult.Items.ToList();
            var totalListings = boats.Count;

            if (totalListings == 0)
            {
                return new MarketAnalysisResult
                {
                    TotalListings = 0,
                    AnalysisScope = "No listings found matching criteria"
                };
            }

            var prices = boats.Where(b => b.Price > 0).Select(b => b.Price).ToList();
            var lengths = boats.Where(b => b.LengthOverall.HasValue && b.LengthOverall > 0).Select(b => b.LengthOverall!.Value).ToList();
            var years = boats.Where(b => b.Year.HasValue && b.Year > 0).Select(b => (decimal)b.Year!.Value).ToList();
            var beams = boats.Where(b => b.Beam.HasValue && b.Beam > 0).Select(b => b.Beam!.Value).ToList();
            var drafts = boats.Where(b => b.Draft.HasValue && b.Draft > 0).Select(b => b.Draft!.Value).ToList();

            var averagePrice = prices.Any() ? prices.Average() : 0;
            var medianPrice = prices.Any() ? BoatListingMappingHelpers.GetMedian(prices) : 0;
            var minPrice = prices.Any() ? prices.Min() : 0;
            var maxPrice = prices.Any() ? prices.Max() : 0;
            var averageAge = years.Any() ? DateTime.UtcNow.Year - (int)years.Average() : 0;

            var pricePerFoot = boats
                .Where(b => b.Price > 0 && b.LengthOverall.HasValue && b.LengthOverall > 0)
                .Select(b => b.Price / b.LengthOverall!.Value)
                .ToList();
            var averagePricePerFoot = pricePerFoot.Any() ? pricePerFoot.Average() : 0;

            var priceDistribution = new Dictionary<string, int>
            {
                ["Under $50k"] = boats.Count(b => b.Price < 50000),
                ["$50k-$100k"] = boats.Count(b => b.Price >= 50000 && b.Price < 100000),
                ["$100k-$200k"] = boats.Count(b => b.Price >= 100000 && b.Price < 200000),
                ["$200k-$500k"] = boats.Count(b => b.Price >= 200000 && b.Price < 500000),
                ["Over $500k"] = boats.Count(b => b.Price >= 500000)
            };

            var topMakes = boats
                .Where(b => !string.IsNullOrEmpty(b.Make))
                .GroupBy(b => b.Make!)
                .OrderByDescending(g => g.Count())
                .Take(10)
                .ToDictionary(g => g.Key, g => g.Count());

            var locationDistribution = boats
                .Where(b => !string.IsNullOrEmpty(b.State))
                .GroupBy(b => b.State!)
                .OrderByDescending(g => g.Count())
                .Take(10)
                .ToDictionary(g => g.Key, g => g.Count());

            var lengthDistribution = new Dictionary<string, int>
            {
                ["Under 25ft"] = boats.Count(b => b.LengthOverall < 25),
                ["25-35ft"] = boats.Count(b => b.LengthOverall >= 25 && b.LengthOverall < 35),
                ["35-45ft"] = boats.Count(b => b.LengthOverall >= 35 && b.LengthOverall < 45),
                ["45-55ft"] = boats.Count(b => b.LengthOverall >= 45 && b.LengthOverall < 55),
                ["Over 55ft"] = boats.Count(b => b.LengthOverall >= 55)
            };

            var yearDistribution = new Dictionary<string, int>
            {
                ["Before 1980"] = boats.Count(b => b.Year < 1980),
                ["1980-1990"] = boats.Count(b => b.Year >= 1980 && b.Year < 1990),
                ["1990-2000"] = boats.Count(b => b.Year >= 1990 && b.Year < 2000),
                ["2000-2010"] = boats.Count(b => b.Year >= 2000 && b.Year < 2010),
                ["2010-2020"] = boats.Count(b => b.Year >= 2010 && b.Year < 2020),
                ["2020+"] = boats.Count(b => b.Year >= 2020)
            };

            var growthForecast = await CalculateGrowthForecastAsync(averagePrice);

            return new MarketAnalysisResult
            {
                TotalListings = totalListings,
                AveragePrice = averagePrice,
                MedianPrice = medianPrice,
                MinPrice = minPrice,
                MaxPrice = maxPrice,
                AverageAge = averageAge,
                AveragePricePerFoot = averagePricePerFoot,
                PriceDistribution = priceDistribution,
                TopMakes = topMakes,
                LocationDistribution = locationDistribution,
                LengthDistribution = lengthDistribution,
                YearDistribution = yearDistribution,
                AverageLength = lengths.Any() ? lengths.Average() : 0,
                MedianLength = lengths.Any() ? BoatListingMappingHelpers.GetMedian(lengths) : 0,
                AverageBeam = beams.Any() ? beams.Average() : 0,
                AverageDraft = drafts.Any() ? drafts.Average() : 0,
                GrowthForecast = growthForecast,
                AnalysisScope = $"Analysis of {totalListings} listings"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating market analysis");
            throw;
        }
    }

    private async Task<Dictionary<string, decimal>> CalculateMakePriceChangesAsync(List<(string Make, int Count, decimal AvgPrice)> makes, int days, CancellationToken ct = default)
    {
        var changes = new Dictionary<string, decimal>();
        var cutoffDate = DateTime.UtcNow.AddDays(-days);

        foreach (var make in makes)
        {
            try
            {
                var currentAvg = make.AvgPrice;

                var historicalListings = await _context.BoatListings
                    .Where(b => b.Make == make.Make &&
                               b.IsActive &&
                               !b.IsDeleted &&
                               b.FirstSeenDate <= cutoffDate &&
                               b.Price > 0)
                    .ToListAsync(ct);

                if (historicalListings.Any())
                {
                    var historicalAvg = historicalListings.Average(b => b.Price);

                    if (historicalAvg > 0)
                    {
                        var percentChange = (currentAvg - historicalAvg) / historicalAvg * 100;
                        changes[make.Make] = percentChange;
                    }
                    else
                    {
                        changes[make.Make] = 0m;
                    }
                }
                else
                {
                    changes[make.Make] = 0m;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to calculate price change for make: {Make}", make.Make);
                changes[make.Make] = 0m;
            }
        }

        return changes;
    }

    private static List<MarketInsight> GenerateMarketInsights(decimal priceChange, int avgDaysOnMarket,
        List<(string Make, int Count, decimal AvgPrice)> topMakes, List<(string Range, int Count, decimal Percentage)> priceRanges)
    {
        var insights = new List<MarketInsight>();

        // Price trend insight
        if (Math.Abs(priceChange) > 1)
        {
            insights.Add(new MarketInsight
            {
                Type = "trend",
                Title = priceChange > 0 ? "Price Increase Trend" : "Price Decrease Trend",
                Description = $"Average boat prices have {(priceChange > 0 ? "increased" : "decreased")} by {Math.Abs(priceChange):F1}% over the last 30 days",
                Change = priceChange,
                Impact = priceChange > 0 ? "positive" : "negative"
            });
        }

        // Market activity insight
        if (avgDaysOnMarket < 60)
        {
            insights.Add(new MarketInsight
            {
                Type = "activity",
                Title = "Active Market",
                Description = $"Boats are selling relatively quickly with an average of {avgDaysOnMarket} days on market",
                Change = 0,
                Impact = "positive"
            });
        }
        else if (avgDaysOnMarket > 120)
        {
            insights.Add(new MarketInsight
            {
                Type = "activity",
                Title = "Slow Market",
                Description = $"Boats are taking longer to sell with an average of {avgDaysOnMarket} days on market",
                Change = 0,
                Impact = "negative"
            });
        }

        // Top make insight
        if (topMakes.Any())
        {
            var topMake = topMakes.First();
            insights.Add(new MarketInsight
            {
                Type = "inventory",
                Title = $"Popular Brand: {topMake.Make}",
                Description = $"{topMake.Make} leads the market with {topMake.Count} active listings at an average price of ${topMake.AvgPrice:N0}",
                Change = 0,
                Impact = "neutral"
            });
        }

        return insights;
    }

    private static string FormatMonth(string monthString)
    {
        if (DateTime.TryParseExact(monthString, "yyyy-MM", null, System.Globalization.DateTimeStyles.None, out var date))
        {
            return date.ToString("MMM");
        }
        return monthString;
    }

    /// <summary>
    /// Calculate growth forecast based on historical price data.
    /// </summary>
    private async Task<GrowthForecastDto?> CalculateGrowthForecastAsync(decimal currentAveragePrice)
    {
        try
        {
            var priceHistory = await _listingRepository.GetPriceHistoryAsync(12);

            if (priceHistory == null || priceHistory.Count < 2)
            {
                _logger.LogDebug("Insufficient price history data for growth forecast");
                return null;
            }

            var historicalPrices = priceHistory
                .OrderBy(ph => ph.Month)
                .Select(ph => ph.AvgPrice)
                .ToList();

            // Linear regression for trend
            var n = historicalPrices.Count;
            var sumX = Enumerable.Range(0, n).Sum();
            var sumY = historicalPrices.Sum();
            var sumXY = Enumerable.Range(0, n).Select(i => i * historicalPrices[i]).Sum();
            var sumX2 = Enumerable.Range(0, n).Select(i => i * i).Sum();

            var slope = (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);

            var oldestPrice = historicalPrices.First();
            var newestPrice = historicalPrices.Last();

            var monthlyGrowthRate = oldestPrice > 0
                ? (newestPrice - oldestPrice) / oldestPrice / n
                : 0;

            var projectedPrice = currentAveragePrice * (1 + monthlyGrowthRate * 12);
            var projectedGrowthPercent = currentAveragePrice > 0
                ? ((projectedPrice - currentAveragePrice) / currentAveragePrice) * 100
                : 0;

            var trendDirection = projectedGrowthPercent > 2 ? "bullish"
                : projectedGrowthPercent < -2 ? "bearish"
                : "stable";

            var variance = historicalPrices.Any()
                ? historicalPrices.Select(p => Math.Pow((double)(p - historicalPrices.Average()), 2)).Average()
                : 0;
            var stdDev = (decimal)Math.Sqrt(variance);
            var coefficientOfVariation = newestPrice > 0 ? stdDev / newestPrice : 0;
            var confidenceInterval = Math.Min(25m, Math.Max(5m, coefficientOfVariation * 100));

            var keyDrivers = new List<string>();
            if (projectedGrowthPercent > 5) keyDrivers.Add("Strong demand trend");
            else if (projectedGrowthPercent < -5) keyDrivers.Add("Price correction observed");
            if (n >= 6) keyDrivers.Add($"Based on {n} months of data");
            keyDrivers.Add("Market supply dynamics");
            keyDrivers.Add("Seasonal patterns considered");

            var monthlyProjections = new List<MonthlyForecastPoint>();
            var now = DateTime.UtcNow;

            foreach (var (month, avgPrice, count) in priceHistory.OrderBy(ph => ph.Month))
            {
                monthlyProjections.Add(new MonthlyForecastPoint
                {
                    Month = month,
                    ProjectedValue = avgPrice,
                    LowerBound = avgPrice,
                    UpperBound = avgPrice,
                    IsHistorical = true
                });
            }

            for (int i = 1; i <= 12; i++)
            {
                var futureMonth = now.AddMonths(i);
                var monthProjectedPrice = currentAveragePrice * (1 + monthlyGrowthRate * i);
                var uncertaintyFactor = 1 + (i * 0.005m);

                monthlyProjections.Add(new MonthlyForecastPoint
                {
                    Month = futureMonth.ToString("MMM yyyy"),
                    ProjectedValue = Math.Round(monthProjectedPrice, 0),
                    LowerBound = Math.Round(monthProjectedPrice * (1 - confidenceInterval / 100 * uncertaintyFactor), 0),
                    UpperBound = Math.Round(monthProjectedPrice * (1 + confidenceInterval / 100 * uncertaintyFactor), 0),
                    IsHistorical = false
                });
            }

            return new GrowthForecastDto
            {
                ProjectedGrowthPercent = Math.Round(projectedGrowthPercent, 2),
                ConfidenceInterval = Math.Round(confidenceInterval, 2),
                Trend = trendDirection,
                Timeframe = "12 months",
                MonthlyProjections = monthlyProjections,
                KeyDrivers = keyDrivers,
                SeasonalAdjustmentFactor = 1.0m,
                GeneratedAt = DateTime.UtcNow,
                Methodology = "Linear regression with historical price analysis"
            };
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to calculate growth forecast, returning null");
            return null;
        }
    }
}
