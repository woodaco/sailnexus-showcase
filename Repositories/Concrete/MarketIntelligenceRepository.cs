using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.SemanticIntelligence;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

/// <summary>
/// Repository implementation for managing market intelligence results
/// </summary>
public class MarketIntelligenceRepository : GenericRepository<MarketIntelligenceResult>, IMarketIntelligenceRepository
{
    public MarketIntelligenceRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<List<MarketIntelligenceResult>> GetByAnalysisResultAsync(int analysisResultId, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .Where(r => r.ScraperRunId == analysisResultId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> GetByMarketCategoryAsync(string marketCategory, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .Where(r => r.AnalysisScope == marketCategory)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> GetRecentAsync(int limit = 20, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .OrderByDescending(r => r.CreatedAt)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> GetByConfidenceRangeAsync(decimal minConfidence, decimal maxConfidence, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .Where(r => r.ConfidenceScore >= minConfidence && r.ConfidenceScore <= maxConfidence)
            .OrderByDescending(r => r.ConfidenceScore)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> GetByInsightKeywordsAsync(string[] keywords, CancellationToken cancellationToken = default)
    {
        var query = _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .AsQueryable();

        foreach (var keyword in keywords)
        {
            query = query.Where(r => r.MarketOverview!.Contains(keyword) ||
                                   r.MarketSegments.Any(ms => ms.SegmentName.Contains(keyword) || ms.Description.Contains(keyword)));
        }

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Dictionary<string, object>>> GetMarketTrendsAsync(DateTime fromDate, DateTime toDate, string? category = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MarketIntelligenceResults
            .Where(r => r.CreatedAt >= fromDate && r.CreatedAt <= toDate);

        if (!string.IsNullOrEmpty(category))
        {
            query = query.Where(r => r.AnalysisScope == category);
        }

        var results = await query
            .GroupBy(r => r.CreatedAt.Date)
            .Select(g => new
            {
                Date = g.Key,
                AverageConfidence = g.Average(r => r.ConfidenceScore),
                DataPointsAnalyzed = g.Sum(r => r.DataPointsAnalyzed),
                InsightsGenerated = g.Count(),
                Categories = g.Select(r => r.AnalysisScope).Distinct().Count()
            })
            .ToListAsync(cancellationToken);

        return results.Select(r => new Dictionary<string, object>
        {
            ["date"] = r.Date,
            ["averageConfidence"] = r.AverageConfidence,
            ["dataPointsAnalyzed"] = r.DataPointsAnalyzed,
            ["insightsGenerated"] = r.InsightsGenerated,
            ["categories"] = r.Categories
        }).ToList();
    }

    public async Task<List<Dictionary<string, object>>> GetMarketForecastAsync(string marketCategory, int forecastDays = 30, CancellationToken cancellationToken = default)
    {
        // Query historical price data from PriceHistory table
        var historicalPrices = await _context.PriceHistories
            .Include(ph => ph.BoatListing)
            .Where(ph => ph.BoatListing != null &&
                        ph.BoatListing.IsActive &&
                        !ph.BoatListing.IsDeleted &&
                        (string.IsNullOrEmpty(marketCategory) ||
                         ph.BoatListing.BoatType == marketCategory ||
                         ph.BoatListing.Make == marketCategory))
            .OrderBy(ph => ph.RecordedDate)
            .Select(ph => new { ph.RecordedDate, ph.Price })
            .ToListAsync(cancellationToken);

        // If no price history, fall back to current listings grouped by date
        if (!historicalPrices.Any())
        {
            historicalPrices = await _context.BoatListings
                .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0 &&
                           (string.IsNullOrEmpty(marketCategory) ||
                            l.BoatType == marketCategory ||
                            l.Make == marketCategory))
                .OrderBy(l => l.FirstSeenDate)
                .Select(l => new { RecordedDate = l.FirstSeenDate, l.Price })
                .ToListAsync(cancellationToken);
        }

        var forecast = new List<Dictionary<string, object>>();
        var baseDate = DateTime.UtcNow.Date;

        if (!historicalPrices.Any())
        {
            // No data available, return empty forecast with low confidence
            for (int i = 1; i <= forecastDays; i++)
            {
                forecast.Add(new Dictionary<string, object>
                {
                    ["date"] = baseDate.AddDays(i),
                    ["predictedPrice"] = 0m,
                    ["forecastType"] = "no_data",
                    ["confidence"] = 0m,
                    ["movingAverage7Day"] = 0m,
                    ["movingAverage30Day"] = 0m,
                    ["trend"] = "unknown",
                    ["sampleSize"] = 0
                });
            }
            return forecast;
        }

        // Group prices by date and calculate daily averages
        var dailyPrices = historicalPrices
            .GroupBy(p => p.RecordedDate.Date)
            .OrderBy(g => g.Key)
            .Select(g => new { Date = g.Key, AvgPrice = g.Average(p => p.Price) })
            .ToList();

        // Calculate moving averages
        var prices = dailyPrices.Select(d => d.AvgPrice).ToList();
        var dates = dailyPrices.Select(d => d.Date).ToList();

        // Calculate 7-day and 30-day moving averages
        var movingAvg7Day = CalculateMovingAverage(prices, 7);
        var movingAvg30Day = CalculateMovingAverage(prices, 30);

        // Calculate linear regression for trend forecasting
        // Convert dates to numeric values (days from first date)
        var firstDate = dates.FirstOrDefault();
        var xValues = dates.Select(d => (double)(d - firstDate).TotalDays).ToList();
        var yValues = prices.Select(p => (double)p).ToList();

        // Calculate linear regression: y = slope * x + intercept
        var (slope, intercept, rSquared) = CalculateLinearRegression(xValues, yValues);

        // Calculate standard deviation for confidence intervals
        var stdDev = CalculateStandardDeviation(yValues);
        var mean = yValues.Average();
        var coefficientOfVariation = mean > 0 ? stdDev / mean : 1.0;

        // Sample size affects confidence
        var sampleSize = prices.Count;
        var sampleSizeConfidence = Math.Min(1.0, sampleSize / 100.0); // Max confidence at 100+ samples

        // Determine trend direction
        var trend = slope switch
        {
            > 100 => "strongly_increasing",
            > 10 => "increasing",
            > -10 => "stable",
            > -100 => "decreasing",
            _ => "strongly_decreasing"
        };

        // Get the last known price and moving averages
        var lastPrice = prices.LastOrDefault();
        var lastMa7 = movingAvg7Day.LastOrDefault();
        var lastMa30 = movingAvg30Day.LastOrDefault();
        var lastDateNumeric = xValues.LastOrDefault();

        // Generate forecasts
        for (int i = 1; i <= forecastDays; i++)
        {
            var forecastDate = baseDate.AddDays(i);
            var daysFromFirst = lastDateNumeric + i;

            // Predict price using linear regression
            var predictedPrice = (decimal)(slope * daysFromFirst + intercept);

            // Ensure predicted price doesn't go negative
            predictedPrice = Math.Max(0, predictedPrice);

            // Calculate confidence based on:
            // 1. R-squared value (goodness of fit) - 40% weight
            // 2. Sample size - 30% weight
            // 3. Coefficient of variation (lower = higher confidence) - 20% weight
            // 4. Forecast horizon (further = lower confidence) - 10% weight
            var horizonPenalty = Math.Max(0, 1.0 - (i * 0.02)); // 2% penalty per day
            var variationConfidence = Math.Max(0, 1.0 - coefficientOfVariation);

            var confidence = (decimal)(
                (rSquared * 0.40) +
                (sampleSizeConfidence * 0.30) +
                (variationConfidence * 0.20) +
                (horizonPenalty * 0.10)
            );

            // Calculate confidence interval (approximate)
            var standardError = stdDev * Math.Sqrt(1.0 + 1.0 / sampleSize);
            var confidenceInterval = (decimal)(1.96 * standardError); // 95% confidence interval

            forecast.Add(new Dictionary<string, object>
            {
                ["date"] = forecastDate,
                ["predictedPrice"] = Math.Round(predictedPrice, 2),
                ["forecastType"] = "linear_regression",
                ["confidence"] = Math.Round(Math.Max(0, Math.Min(1, confidence)), 4),
                ["confidenceInterval"] = Math.Round(confidenceInterval, 2),
                ["lowerBound"] = Math.Round(Math.Max(0, predictedPrice - confidenceInterval), 2),
                ["upperBound"] = Math.Round(predictedPrice + confidenceInterval, 2),
                ["movingAverage7Day"] = Math.Round(lastMa7, 2),
                ["movingAverage30Day"] = Math.Round(lastMa30, 2),
                ["trend"] = trend,
                ["slope"] = Math.Round((decimal)slope, 4),
                ["rSquared"] = Math.Round((decimal)rSquared, 4),
                ["sampleSize"] = sampleSize
            });
        }

        return forecast;
    }

    /// <summary>
    /// Calculates the moving average for a given window size
    /// </summary>
    private static List<decimal> CalculateMovingAverage(List<decimal> values, int windowSize)
    {
        var result = new List<decimal>();
        if (values.Count == 0) return result;

        for (int i = 0; i < values.Count; i++)
        {
            var start = Math.Max(0, i - windowSize + 1);
            var window = values.Skip(start).Take(i - start + 1).ToList();
            result.Add(window.Average());
        }
        return result;
    }

    /// <summary>
    /// Calculates linear regression parameters: slope, intercept, and R-squared
    /// Formula: slope = sum((x - x_mean)(y - y_mean)) / sum((x - x_mean)^2)
    /// </summary>
    private static (double slope, double intercept, double rSquared) CalculateLinearRegression(List<double> x, List<double> y)
    {
        if (x.Count != y.Count || x.Count < 2)
            return (0, y.FirstOrDefault(), 0);

        var n = x.Count;
        var xMean = x.Average();
        var yMean = y.Average();

        // Calculate slope: sum((x - x_mean)(y - y_mean)) / sum((x - x_mean)^2)
        var numerator = 0.0;
        var denominator = 0.0;

        for (int i = 0; i < n; i++)
        {
            var xDiff = x[i] - xMean;
            var yDiff = y[i] - yMean;
            numerator += xDiff * yDiff;
            denominator += xDiff * xDiff;
        }

        var slope = denominator != 0 ? numerator / denominator : 0;
        var intercept = yMean - (slope * xMean);

        // Calculate R-squared
        var ssTotal = y.Sum(yi => Math.Pow(yi - yMean, 2));
        var ssResidual = 0.0;
        for (int i = 0; i < n; i++)
        {
            var predicted = slope * x[i] + intercept;
            ssResidual += Math.Pow(y[i] - predicted, 2);
        }

        var rSquared = ssTotal != 0 ? 1 - (ssResidual / ssTotal) : 0;
        rSquared = Math.Max(0, Math.Min(1, rSquared)); // Clamp to [0, 1]

        return (slope, intercept, rSquared);
    }

    /// <summary>
    /// Calculates the standard deviation of a list of values
    /// </summary>
    private static double CalculateStandardDeviation(List<double> values)
    {
        if (values.Count < 2) return 0;

        var mean = values.Average();
        var sumSquaredDiffs = values.Sum(v => Math.Pow(v - mean, 2));
        return Math.Sqrt(sumSquaredDiffs / (values.Count - 1));
    }

    public async Task<Dictionary<string, object>> GetCompetitiveAnalysisAsync(List<string> competitorIds, CancellationToken cancellationToken = default)
    {
        // Get total market listings count
        var totalListings = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted)
            .CountAsync(cancellationToken);

        // Get listings grouped by source/broker
        var listingsBySource = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted)
            .GroupBy(l => l.Source)
            .Select(g => new { Source = g.Key, Count = g.Count(), AvgPrice = g.Average(l => l.Price) })
            .ToListAsync(cancellationToken);

        // Get listings for the specified competitor IDs (sources)
        var competitorListings = listingsBySource
            .Where(s => competitorIds.Contains(s.Source))
            .ToList();

        // Calculate our listings (non-competitor sources)
        var ourSources = listingsBySource
            .Where(s => !competitorIds.Contains(s.Source))
            .ToList();

        var ourListingCount = ourSources.Sum(s => s.Count);
        var competitorListingCount = competitorListings.Sum(s => s.Count);

        // Calculate market share
        var marketShare = totalListings > 0
            ? (decimal)ourListingCount / totalListings
            : 0m;

        // Get market-wide average price
        var marketAvgPrice = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted && l.Price > 0)
            .AverageAsync(l => (decimal?)l.Price, cancellationToken) ?? 0m;

        // Get our average price
        var ourAvgPrice = ourSources.Any() && ourSources.Sum(s => s.Count) > 0
            ? ourSources.Average(s => s.AvgPrice)
            : marketAvgPrice;

        // Calculate price positioning: positive means above market, negative means below
        var pricePositioning = marketAvgPrice > 0
            ? (ourAvgPrice - marketAvgPrice) / marketAvgPrice
            : 0m;

        // Calculate listing freshness (percentage of our listings updated in last 7 days)
        var recentCutoff = DateTime.UtcNow.AddDays(-7);
        var totalOurListings = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted && !competitorIds.Contains(l.Source))
            .CountAsync(cancellationToken);
        var recentOurListings = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted && !competitorIds.Contains(l.Source) && l.LastUpdatedDate >= recentCutoff)
            .CountAsync(cancellationToken);
        var freshnessScore = totalOurListings > 0
            ? (decimal)recentOurListings / totalOurListings
            : 0m;

        // Calculate coverage: what percentage of unique makes do we have
        var allMakes = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted && !string.IsNullOrEmpty(l.Make))
            .Select(l => l.Make)
            .Distinct()
            .CountAsync(cancellationToken);
        var ourMakes = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted && !competitorIds.Contains(l.Source) && !string.IsNullOrEmpty(l.Make))
            .Select(l => l.Make)
            .Distinct()
            .CountAsync(cancellationToken);
        var coverageScore = allMakes > 0
            ? (decimal)ourMakes / allMakes
            : 0m;

        // Determine market position based on calculated metrics
        // Score: 0-100 based on market share, freshness, and coverage
        var positionScore = (marketShare * 40) + (freshnessScore * 30) + (coverageScore * 30);
        var marketPosition = positionScore switch
        {
            >= 0.7m => "dominant",
            >= 0.5m => "strong",
            >= 0.3m => "competitive",
            >= 0.15m => "developing",
            _ => "emerging"
        };

        // Identify competitive advantages
        var advantages = new List<string>();
        if (marketShare >= 0.2m) advantages.Add("high_market_share");
        if (freshnessScore >= 0.5m) advantages.Add("fresh_listings");
        if (coverageScore >= 0.6m) advantages.Add("comprehensive_coverage");
        if (pricePositioning < 0) advantages.Add("competitive_pricing");
        if (pricePositioning > 0.1m) advantages.Add("premium_positioning");
        if (ourListingCount > competitorListingCount / (competitorIds.Count > 0 ? competitorIds.Count : 1))
            advantages.Add("volume_leader");

        // Calculate competitor breakdown
        var competitorBreakdown = competitorListings.Select(c => new Dictionary<string, object>
        {
            ["source"] = c.Source,
            ["listingCount"] = c.Count,
            ["avgPrice"] = Math.Round(c.AvgPrice, 2),
            ["marketShare"] = totalListings > 0 ? Math.Round((decimal)c.Count / totalListings, 4) : 0m
        }).ToList();

        return new Dictionary<string, object>
        {
            ["analysisId"] = Guid.NewGuid().ToString(),
            ["competitorsAnalyzed"] = competitorIds.Count,
            ["totalMarketListings"] = totalListings,
            ["ourListingCount"] = ourListingCount,
            ["competitorListingCount"] = competitorListingCount,
            ["marketPosition"] = marketPosition,
            ["marketPositionScore"] = Math.Round(positionScore * 100, 2),
            ["marketShare"] = Math.Round(marketShare, 4),
            ["pricePositioning"] = Math.Round(pricePositioning, 4),
            ["ourAveragePrice"] = Math.Round(ourAvgPrice, 2),
            ["marketAveragePrice"] = Math.Round(marketAvgPrice, 2),
            ["freshnessScore"] = Math.Round(freshnessScore, 4),
            ["coverageScore"] = Math.Round(coverageScore, 4),
            ["competitiveAdvantages"] = advantages.ToArray(),
            ["competitorBreakdown"] = competitorBreakdown,
            ["generatedAt"] = DateTime.UtcNow
        };
    }

    public async Task<Dictionary<string, object>> GetMarketStatisticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MarketIntelligenceResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var stats = await query
            .GroupBy(r => 1)
            .Select(g => new
            {
                TotalResults = g.Count(),
                AverageConfidence = g.Average(r => r.ConfidenceScore),
                TotalDataPoints = g.Sum(r => r.DataPointsAnalyzed),
                UniqueCategories = g.Select(r => r.AnalysisScope).Distinct().Count(),
                LatestUpdate = g.Max(r => r.CreatedAt)
            })
            .FirstOrDefaultAsync(cancellationToken);

        return new Dictionary<string, object>
        {
            ["totalResults"] = stats?.TotalResults ?? 0,
            ["averageConfidence"] = stats?.AverageConfidence ?? 0,
            ["totalDataPoints"] = stats?.TotalDataPoints ?? 0,
            ["uniqueCategories"] = stats?.UniqueCategories ?? 0,
            ["latestUpdate"] = stats?.LatestUpdate ?? DateTime.MinValue
        };
    }

    public async Task<List<MarketIntelligenceResult>> GetByInsightPriorityAsync(string priority, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .Where(r => r.AnalysisScope.Contains(priority))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> GetByDataPointsRangeAsync(int minDataPoints, int maxDataPoints, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .Where(r => r.DataPointsAnalyzed >= minDataPoints && r.DataPointsAnalyzed <= maxDataPoints)
            .OrderByDescending(r => r.DataPointsAnalyzed)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<MarketIntelligenceResult>> SearchAsync(
        string? searchTerm = null,
        List<string>? marketCategories = null,
        DateTime? fromDate = null,
        DateTime? toDate = null,
        decimal? minConfidence = null,
        int skip = 0,
        int take = 50, CancellationToken cancellationToken = default)
    {
        var query = _context.MarketIntelligenceResults
            .Include(r => r.ScraperRun)
            .Include(r => r.MarketSegments)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(r => r.MarketOverview!.Contains(searchTerm) ||
                                   r.MarketSegments.Any(ms => ms.SegmentName.Contains(searchTerm) || ms.Description.Contains(searchTerm)) ||
                                   r.AnalysisScope.Contains(searchTerm));
        }

        if (marketCategories?.Any() == true)
        {
            query = query.Where(r => marketCategories.Contains(r.AnalysisScope));
        }

        if (fromDate.HasValue)
        {
            query = query.Where(r => r.CreatedAt >= fromDate.Value);
        }

        if (toDate.HasValue)
        {
            query = query.Where(r => r.CreatedAt <= toDate.Value);
        }

        if (minConfidence.HasValue)
        {
            query = query.Where(r => r.ConfidenceScore >= minConfidence.Value);
        }

        return await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip(skip)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetTopMarketCategoriesAsync(int limit = 10, CancellationToken cancellationToken = default)
    {
        return await _context.MarketIntelligenceResults
            .GroupBy(r => r.AnalysisScope)
            .OrderByDescending(g => g.Count())
            .Take(limit)
            .ToDictionaryAsync(g => g.Key, g => g.Count(), cancellationToken);
    }

    public async Task<List<Dictionary<string, object>>> GetInsightsSummaryAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.MarketIntelligenceResults.AsQueryable();

        if (fromDate.HasValue)
            query = query.Where(r => r.CreatedAt >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(r => r.CreatedAt <= toDate.Value);

        var results = await query
            .GroupBy(r => r.AnalysisScope)
            .Select(g => new
            {
                Category = g.Key,
                TotalInsights = g.Count(),
                AverageConfidence = g.Average(r => r.ConfidenceScore),
                LatestInsight = g.Max(r => r.CreatedAt),
                TotalDataPoints = g.Sum(r => r.DataPointsAnalyzed)
            })
            .ToListAsync(cancellationToken);

        return results.Select(r => new Dictionary<string, object>
        {
            ["category"] = r.Category,
            ["totalInsights"] = r.TotalInsights,
            ["averageConfidence"] = r.AverageConfidence,
            ["latestInsight"] = r.LatestInsight,
            ["totalDataPoints"] = r.TotalDataPoints
        }).ToList();
    }

    public async Task<int> DeleteOldResultsAsync(int retentionDays, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
        var oldResults = await _context.MarketIntelligenceResults
            .Where(r => r.CreatedAt < cutoffDate)
            .ToListAsync(cancellationToken);

        _context.MarketIntelligenceResults.RemoveRange(oldResults);
        await _context.SaveChangesAsync(cancellationToken);

        return oldResults.Count;
    }
}
