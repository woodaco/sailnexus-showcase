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

    public async Task<PriceAnalysisResult> GetPriceAnalysisAsync(string make, string model, (int? minYear, int? maxYear)? yearRange = null, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatListings.Where(bl => bl.Make == make && bl.Model == model && bl.IsActive);

        if (yearRange.HasValue)
        {
            if (yearRange.Value.minYear.HasValue)
                query = query.Where(bl => bl.Year >= yearRange.Value.minYear);
            if (yearRange.Value.maxYear.HasValue)
                query = query.Where(bl => bl.Year <= yearRange.Value.maxYear);
        }

        var listings = await query.ToListAsync(cancellationToken);

        if (!listings.Any())
        {
            return new PriceAnalysisResult
            {
                Make = make,
                Model = model,
                SampleSize = 0
            };
        }

        var prices = listings.Select(l => l.Price).ToList();
        var avgPrice = prices.Average();
        var medianPrice = CalculateMedian(prices);
        var stdDev = CalculateStandardDeviation(prices, avgPrice);
        var avgLength = listings.Where(l => l.LengthOverall.HasValue && l.LengthOverall > 0).Average(l => l.LengthOverall!.Value);

        var pricesByYear = listings
            .Where(l => l.Year.HasValue)
            .GroupBy(l => l.Year!.Value)
            .Select(g => new PriceByYear
            {
                Year = g.Key,
                AveragePrice = g.Average(l => l.Price),
                Count = g.Count()
            })
            .OrderBy(p => p.Year)
            .ToList();

        return new PriceAnalysisResult
        {
            Make = make,
            Model = model,
            AveragePrice = avgPrice,
            MedianPrice = medianPrice,
            MinPrice = prices.Min(),
            MaxPrice = prices.Max(),
            StandardDeviation = stdDev,
            SampleSize = listings.Count,
            PricePerFoot = avgLength > 0 ? avgPrice / (decimal)avgLength : 0,
            PricesByYear = pricesByYear
        };
    }

    public async Task<PriceDistributionResult> GetPriceDistributionAsync(
        string? make = null,
        (decimal? min, decimal? max)? lengthRange = null,
        (int? min, int? max)? yearRange = null, CancellationToken cancellationToken = default)
    {
        var query = _context.BoatListings.Where(bl => bl.IsActive);

        if (!string.IsNullOrEmpty(make))
            query = query.Where(bl => bl.Make == make);

        if (lengthRange.HasValue)
        {
            if (lengthRange.Value.min.HasValue)
                query = query.Where(bl => bl.LengthOverall >= lengthRange.Value.min);
            if (lengthRange.Value.max.HasValue)
                query = query.Where(bl => bl.LengthOverall <= lengthRange.Value.max);
        }

        if (yearRange.HasValue)
        {
            if (yearRange.Value.min.HasValue)
                query = query.Where(bl => bl.Year >= yearRange.Value.min);
            if (yearRange.Value.max.HasValue)
                query = query.Where(bl => bl.Year <= yearRange.Value.max);
        }

        var listings = await query.ToListAsync(cancellationToken);

        if (!listings.Any())
        {
            return new PriceDistributionResult
            {
                TotalListings = 0,
                Buckets = new List<PriceBucket>()
            };
        }

        var prices = listings.Select(l => l.Price).OrderBy(p => p).ToList();
        var minPrice = prices.Min();
        var maxPrice = prices.Max();
        var bucketSize = (maxPrice - minPrice) / 10;

        var buckets = new List<PriceBucket>();
        for (int i = 0; i < 10; i++)
        {
            var bucketMin = minPrice + (i * bucketSize);
            var bucketMax = i == 9 ? maxPrice : bucketMin + bucketSize;
            var count = prices.Count(p => p >= bucketMin && (i == 9 ? p <= bucketMax : p < bucketMax));

            buckets.Add(new PriceBucket
            {
                MinPrice = bucketMin,
                MaxPrice = bucketMax,
                Count = count,
                Percentage = (decimal)count / listings.Count * 100
            });
        }

        return new PriceDistributionResult
        {
            Buckets = buckets,
            OverallAverage = prices.Average(),
            OverallMedian = CalculateMedian(prices),
            TotalListings = listings.Count
        };
    }

    public async Task<MarketValueEstimation> GetMarketValueEstimationAsync(
        string make,
        string model,
        int year,
        decimal length,
        string? condition = null)
    {
        // Multi-tier comparable search with weighted scoring
        var exactComparables = await FindExactComparables(make, model, year, length);
        var closeComparables = await FindCloseComparables(make, model, year, length);
        var broadComparables = await FindBroadComparables(make, model, year, length);

        var allComparables = new List<(BoatListing listing, decimal weight)>();

        // Weight exact matches highest
        allComparables.AddRange(exactComparables.Select(c => (c, 1.0m)));

        // Close matches get medium weight
        allComparables.AddRange(closeComparables.Where(c => !exactComparables.Contains(c))
                                                .Select(c => (c, 0.7m)));

        // Broad matches get lower weight
        allComparables.AddRange(broadComparables.Where(c => !exactComparables.Contains(c) && !closeComparables.Contains(c))
                                                .Select(c => (c, 0.4m)));

        if (!allComparables.Any())
        {
            return new MarketValueEstimation
            {
                Make = make,
                Model = model,
                Year = year,
                Length = length,
                ComparableCount = 0,
                ConfidenceScore = 0m,
                FactorsConsidered = new List<string> { "No comparable boats found in database" }
            };
        }

        // Advanced depreciation modeling
        var depreciationAdjustedPrices = new List<decimal>();
        var adjustmentFactors = new List<string>();

        foreach (var (listing, weight) in allComparables.Take(20)) // Limit to top 20 for performance
        {
            var adjustedPrice = listing.Price;
            var adjustments = new List<string>();

            // Year-based depreciation adjustment
            if (listing.Year.HasValue && listing.Year != year)
            {
                var yearDiff = year - listing.Year.Value;
                var depreciationRate = CalculateDepreciationRate(make, model, listing.Year.Value);
                var yearAdjustment = adjustedPrice * (depreciationRate * yearDiff / 100m);
                adjustedPrice += yearAdjustment;
                adjustments.Add($"Year adjustment: {yearAdjustment:C0} ({yearDiff} years)");
            }

            // Length adjustment
            if (listing.LengthOverall.HasValue && Math.Abs(listing.LengthOverall.Value - length) > 1m)
            {
                var lengthDiff = length - listing.LengthOverall.Value;
                var lengthAdjustment = CalculateLengthAdjustment(adjustedPrice, lengthDiff);
                adjustedPrice += lengthAdjustment;
                adjustments.Add($"Length adjustment: {lengthAdjustment:C0} ({lengthDiff:F1}' diff)");
            }

            // Condition adjustment
            if (!string.IsNullOrEmpty(condition))
            {
                var conditionAdjustment = CalculateConditionAdjustment(adjustedPrice, condition);
                adjustedPrice += conditionAdjustment;
                adjustments.Add($"Condition adjustment: {conditionAdjustment:C0} ({condition})");
            }

            // Market condition adjustment based on regional trends
            var marketAdjustment = await CalculateMarketConditionAdjustment(make, model, adjustedPrice);
            adjustedPrice += marketAdjustment;
            if (marketAdjustment != 0)
                adjustments.Add($"Market trend adjustment: {marketAdjustment:C0}");

            // Weight the adjusted price
            var weightedPrice = adjustedPrice * weight;
            depreciationAdjustedPrices.Add(weightedPrice);

            if (adjustments.Any())
                adjustmentFactors.AddRange(adjustments);
        }

        // Statistical analysis of comparable prices
        var weightedAverage = depreciationAdjustedPrices.Average();
        var medianPrice = CalculateMedian(depreciationAdjustedPrices);
        var standardError = CalculateStandardError(depreciationAdjustedPrices);

        // Use trimmed mean to reduce outlier impact
        var trimmedMean = CalculateTrimmedMean(depreciationAdjustedPrices, 0.1m); // Remove top/bottom 10%

        // Final estimated value using multiple methods
        var estimatedValue = (weightedAverage * 0.4m + medianPrice * 0.3m + trimmedMean * 0.3m);

        // Confidence intervals
        var marginOfError = standardError * 1.96m; // 95% confidence interval
        var valueLow = estimatedValue - marginOfError;
        var valueHigh = estimatedValue + marginOfError;

        // Confidence score based on sample size, variance, and comparable quality
        var sampleSizeScore = Math.Min(1m, allComparables.Count / 10m);
        var varianceScore = standardError > 0 ? Math.Max(0m, 1m - (standardError / estimatedValue)) : 1m;
        var exactMatchScore = exactComparables.Any() ? 1m : (closeComparables.Any() ? 0.7m : 0.4m);
        var confidenceScore = (sampleSizeScore * 0.4m + varianceScore * 0.4m + exactMatchScore * 0.2m);

        // factors considered
        var factorsConsidered = new List<string>
        {
            $"Analysis of {allComparables.Count} comparable boats",
            $"Exact matches: {exactComparables.Count}",
            $"Close matches: {closeComparables.Count}",
            $"Broad matches: {broadComparables.Count}",
            "Advanced depreciation modeling",
            "Market condition adjustments",
            "Statistical outlier filtering",
            "Multi-method valuation approach"
        };

        factorsConsidered.AddRange(adjustmentFactors.Distinct());

        return new MarketValueEstimation
        {
            Make = make,
            Model = model,
            Year = year,
            Length = length,
            EstimatedValue = Math.Round(estimatedValue, 0),
            ValueRangeLow = Math.Round(Math.Max(0, valueLow), 0),
            ValueRangeHigh = Math.Round(valueHigh, 0),
            ConfidenceScore = Math.Round(confidenceScore, 2),
            ComparableCount = allComparables.Count,
            FactorsConsidered = factorsConsidered
        };
    }

    // GEOGRAPHIC ANALYSIS OPERATIONS

    public async Task<List<RegionalPriceAnalysis>> GetRegionalPriceAnalysisAsync(string make, string model, CancellationToken cancellationToken = default)
    {
        var allListings = await _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model && bl.IsActive && !string.IsNullOrEmpty(bl.State))
            .ToListAsync(cancellationToken);

        if (!allListings.Any())
            return new List<RegionalPriceAnalysis>();

        // Group by state and calculate regional metrics
        var regionalData = allListings
            .GroupBy(bl => bl.State!)
            .Where(g => g.Count() >= 2) // Minimum sample size for statistical significance
            .Select(g =>
            {
                var listings = g.ToList();
                var prices = listings.Select(l => l.Price).ToList();
                var avgPrice = prices.Average();
                var medianPrice = CalculateMedian(prices);
                var priceStdDev = CalculateStandardDeviation(prices, avgPrice);

                // Calculate days on market for this region
                var soldListings = listings.Where(l => !l.IsActive).ToList();
                var avgDaysOnMarket = soldListings.Any()
                    ? soldListings.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days)
                    : 0;

                // Calculate regional market health indicators
                var inventoryTurnover = listings.Count > 0 ? (decimal)soldListings.Count / listings.Count : 0m;
                var priceVolatility = avgPrice > 0 ? priceStdDev / avgPrice : 0m;

                // Price per foot analysis
                var avgLength = listings.Where(l => l.LengthOverall.HasValue && l.LengthOverall > 0)
                                      .Select(l => l.LengthOverall!.Value)
                                      .DefaultIfEmpty(0)
                                      .Average();
                var avgPricePerFoot = avgLength > 0 ? avgPrice / avgLength : 0m;

                // Regional competitiveness score
                var competitivenessScore = CalculateRegionalCompetitiveness(
                    listings, inventoryTurnover, priceVolatility, avgDaysOnMarket);

                return new RegionalPriceAnalysis
                {
                    Region = g.Key,
                    AveragePrice = avgPrice,
                    MedianPrice = medianPrice,
                    ListingCount = listings.Count
                };
            })
            .OrderByDescending(r => r.ListingCount)
            .ToList();

        // Add market position analysis - compare each region to overall market
        var overallAvgPrice = allListings.Average(l => l.Price);
        var overallMedianPrice = CalculateMedian(allListings.Select(l => l.Price).ToList());

        foreach (var region in regionalData)
        {
            // Calculate relative position metrics
            var priceIndexToOverall = overallAvgPrice > 0 ? (region.AveragePrice / overallAvgPrice) * 100m : 100m;
            var marketSharePercent = (decimal)region.ListingCount / allListings.Count * 100m;

            // Could extend RegionalPriceAnalysis to include these metrics
            // For now, they're calculated but not stored in the basic DTO
        }

        return regionalData;
    }

    public async Task<List<RegionalMarketActivity>> GetRegionalMarketActivityAsync(int periodDays = 30, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-periodDays);
        var comparisonCutoffDate = cutoffDate.AddDays(-periodDays);

        // Current period activity
        var currentPeriodData = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= cutoffDate && !string.IsNullOrEmpty(bl.State))
            .GroupBy(bl => bl.State!)
            .Select(g => new
            {
                State = g.Key,
                Listings = g.ToList(),
                ActiveListings = g.Count(bl => bl.IsActive),
                NewListings = g.Count(bl => bl.FirstSeenDate >= DateTime.UtcNow.AddDays(-7)),
                SoldListings = g.Count(bl => !bl.IsActive),
                AveragePrice = g.Average(bl => bl.Price),
                MedianPrice = CalculateMedian(g.Select(bl => bl.Price).ToList()),
                TotalVolume = g.Sum(bl => bl.Price),
                UniqueModels = g.Select(bl => new { bl.Make, bl.Model }).Distinct().Count()
            })
            .ToListAsync(cancellationToken);

        // Previous period for comparison
        var previousPeriodData = await _context.BoatListings
            .Where(bl => bl.FirstSeenDate >= comparisonCutoffDate && bl.FirstSeenDate < cutoffDate && !string.IsNullOrEmpty(bl.State))
            .GroupBy(bl => bl.State!)
            .Select(g => new
            {
                State = g.Key,
                PreviousActiveListings = g.Count(bl => bl.IsActive),
                PreviousAveragePrice = g.Average(bl => bl.Price),
                PreviousTotalVolume = g.Sum(bl => bl.Price)
            })
            .ToDictionaryAsync(x => x.State, cancellationToken);

        var regionalActivity = new List<RegionalMarketActivity>();

        foreach (var current in currentPeriodData.Where(c => c.ActiveListings >= 1))
        {
            var previous = previousPeriodData.GetValueOrDefault(current.State);

            // Calculate sophisticated activity metrics
            var volumeGrowth = CalculateVolumeGrowthPercent(current.TotalVolume, previous?.PreviousTotalVolume ?? 0);
            var listingGrowth = CalculateListingGrowthPercent(current.ActiveListings, previous?.PreviousActiveListings ?? 0);
            var priceVelocity = CalculatePriceVelocity(current.AveragePrice, previous?.PreviousAveragePrice ?? current.AveragePrice);

            // Market diversity score
            var diversityScore = CalculateMarketDiversity(current.Listings, current.UniqueModels);

            // Liquidity score based on turnover and days on market
            var liquidityScore = CalculateMarketLiquidity(current.Listings);

            // Composite activity score
            var activityScore = CalculateCompositeActivityScore(
                volumeGrowth, listingGrowth, priceVelocity, diversityScore, liquidityScore, current.ActiveListings);

            var activity = new RegionalMarketActivity
            {
                Region = current.State,
                ActiveListings = current.ActiveListings,
                AveragePrice = current.AveragePrice,
                NewListings = current.NewListings,
                SoldListings = current.SoldListings,
                ActivityScore = activityScore
            };

            regionalActivity.Add(activity);
        }

        return regionalActivity
            .OrderByDescending(r => r.ActivityScore)
            .ToList();
    }

    // TIME-BASED ANALYSIS OPERATIONS

}
