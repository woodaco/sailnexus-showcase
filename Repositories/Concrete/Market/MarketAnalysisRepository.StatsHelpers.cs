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

    private (double Slope, double Intercept, double RSquared) CalculateLinearRegression(List<int> xValues, List<double> yValues)
    {
        if (xValues.Count != yValues.Count || xValues.Count < 2)
            return (0, 0, 0);

        var n = xValues.Count;
        var sumX = xValues.Sum();
        var sumY = yValues.Sum();
        var sumXY = xValues.Zip(yValues, (x, y) => x * y).Sum();
        var sumX2 = xValues.Sum(x => x * x);
        var sumY2 = yValues.Sum(y => y * y);

        var denominator = n * sumX2 - sumX * sumX;
        if (Math.Abs(denominator) < 1e-10) return (0, 0, 0);

        var slope = (n * sumXY - sumX * sumY) / denominator;
        var intercept = (sumY - slope * sumX) / n;

        // Calculate R-squared
        var avgY = sumY / n;
        var totalSumSquares = yValues.Sum(y => Math.Pow(y - avgY, 2));
        var residualSumSquares = xValues.Zip(yValues, (x, y) => Math.Pow(y - (slope * x + intercept), 2)).Sum();
        var rSquared = totalSumSquares > 0 ? 1 - (residualSumSquares / totalSumSquares) : 0;

        return (slope, intercept, rSquared);
    }

    private decimal CalculateDemandScore(List<BoatListing> currentPeriod, List<BoatListing> comparisonPeriod,
                                       decimal priceTrend, decimal inventoryVelocity)
    {
        var demandFactors = new List<(decimal weight, decimal score)>();

        // Price trend factor (rising prices = higher demand)
        var priceTrendScore = Math.Min(100m, Math.Max(0m, 50m + priceTrend * 2m));
        demandFactors.Add((0.25m, priceTrendScore));

        // Inventory velocity factor (higher turnover = higher demand)
        var velocityScore = Math.Min(100m, inventoryVelocity * 200m);
        demandFactors.Add((0.20m, velocityScore));

        // New listing frequency factor
        var currentNewListings = currentPeriod.Count(l => l.FirstSeenDate >= DateTime.UtcNow.AddDays(-30));
        var comparisonNewListings = comparisonPeriod.Count(l => l.FirstSeenDate >= l.FirstSeenDate.AddDays(-30));
        var newListingGrowth = comparisonNewListings > 0
            ? (decimal)(currentNewListings - comparisonNewListings) / comparisonNewListings * 100
            : 0;
        var newListingScore = Math.Min(100m, Math.Max(0m, 50m + newListingGrowth));
        demandFactors.Add((0.15m, newListingScore));

        // Days on market factor (shorter DOM = higher demand)
        var soldListings = currentPeriod.Where(l => !l.IsActive).ToList();
        if (soldListings.Any())
        {
            var avgDaysOnMarket = soldListings.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days);
            var domScore = Math.Min(100m, Math.Max(0m, 100m - (decimal)avgDaysOnMarket / 2m));
            demandFactors.Add((0.20m, domScore));
        }

        // Price volatility factor (moderate volatility preferred)
        var prices = currentPeriod.Select(l => l.Price).ToList();
        if (prices.Count > 1)
        {
            var avgPrice = prices.Average();
            var stdDev = CalculateStandardDeviation(prices, avgPrice);
            var coefficientOfVariation = stdDev / avgPrice;
            var volatilityScore = coefficientOfVariation switch
            {
                <= 0.05m => 90m,  // Very stable
                <= 0.10m => 100m, // Ideal volatility
                <= 0.15m => 85m,  // Slightly volatile
                <= 0.25m => 60m,  // High volatility
                _ => 30m           // Extreme volatility
            };
            demandFactors.Add((0.10m, volatilityScore));
        }

        // Regional interest factor
        var stateCount = currentPeriod.Select(l => l.State).Distinct().Count();
        var regionalScore = Math.Min(100m, stateCount * 20m); // More geographic spread = higher demand
        demandFactors.Add((0.10m, regionalScore));

        // Calculate weighted score
        var totalWeight = demandFactors.Sum(f => f.weight);
        var weightedScore = demandFactors.Sum(f => f.weight * f.score) / totalWeight;

        return Math.Round(weightedScore, 1);
    }

    private decimal GetSeasonalMultiplier(int month)
    {
        // Boat market seasonality - higher in spring/summer
        return month switch
        {
            1 => 0.75m,  // January - slow season
            2 => 0.80m,  // February - still slow
            3 => 0.95m,  // March - picking up
            4 => 1.10m,  // April - spring start
            5 => 1.20m,  // May - prime season begins
            6 => 1.25m,  // June - peak season
            7 => 1.25m,  // July - peak season
            8 => 1.20m,  // August - still strong
            9 => 1.10m,  // September - beginning decline
            10 => 0.95m, // October - fall market
            11 => 0.85m, // November - slower
            12 => 0.80m, // December - holiday slowdown
            _ => 1.0m
        };
    }

    private decimal CalculateMonthlyDemandScore(List<BoatListing> monthListings)
    {
        if (!monthListings.Any()) return 0m;

        var factors = new List<decimal>();

        // Activity level (more listings = higher demand signal)
        var activityScore = Math.Min(100m, monthListings.Count * 10m);
        factors.Add(activityScore);

        // Price competitiveness
        var prices = monthListings.Select(l => l.Price).ToList();
        var avgPrice = prices.Average();
        var medianPrice = CalculateMedian(prices);
        var priceCompetitiveness = medianPrice > 0 ? Math.Min(100m, (1m - Math.Abs(avgPrice - medianPrice) / medianPrice) * 100m) : 50m;
        factors.Add(priceCompetitiveness);

        // Geographic diversity
        var uniqueStates = monthListings.Select(l => l.State).Where(s => !string.IsNullOrEmpty(s)).Distinct().Count();
        var geoScore = Math.Min(100m, uniqueStates * 25m);
        factors.Add(geoScore);

        return factors.Average();
    }

    private async Task<List<BoatListing>> FindExactComparables(string make, string model, int year, decimal length, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model && bl.IsActive &&
                        bl.Year == year &&
                        bl.LengthOverall >= length - 1 && bl.LengthOverall <= length + 1)
            .OrderBy(bl => Math.Abs(bl.LengthOverall!.Value - length))
            .ToListAsync(cancellationToken);
    }

    private async Task<List<BoatListing>> FindCloseComparables(string make, string model, int year, decimal length, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(bl => bl.Make == make && bl.Model == model && bl.IsActive &&
                        bl.Year >= year - 2 && bl.Year <= year + 2 &&
                        bl.LengthOverall >= length - 3 && bl.LengthOverall <= length + 3)
            .OrderBy(bl => Math.Abs(bl.Year!.Value - year) + Math.Abs(bl.LengthOverall!.Value - length))
            .ToListAsync(cancellationToken);
    }

    private async Task<List<BoatListing>> FindBroadComparables(string make, string model, int year, decimal length, CancellationToken cancellationToken = default)
    {
        return await _context.BoatListings
            .Where(bl => bl.Make == make && bl.IsActive &&
                        bl.Year >= year - 5 && bl.Year <= year + 5 &&
                        bl.LengthOverall >= length - 5 && bl.LengthOverall <= length + 5)
            .OrderBy(bl => Math.Abs(bl.Year!.Value - year) + Math.Abs(bl.LengthOverall!.Value - length))
            .Take(50) // Limit broad search
            .ToListAsync(cancellationToken);
    }

    private decimal CalculateDepreciationRate(string make, string model, int year)
    {
        // Sophisticated depreciation modeling based on boat type and brand
        var currentYear = DateTime.UtcNow.Year;
        var age = currentYear - year;

        // Base depreciation rates by category
        var baseRate = make.ToLowerInvariant() switch
        {
            // Premium brands depreciate slower
            var m when m.Contains("hinckley") || m.Contains("sabre") || m.Contains("shannon") => 3.5m,
            var m when m.Contains("catalina") || m.Contains("hunter") || m.Contains("beneteau") => 4.5m,
            var m when m.Contains("pearson") || m.Contains("cal") || m.Contains("columbia") => 5.0m,
            // Production boats
            _ => 6.0m
        };

        // Adjust for age curve - depreciation slows after 15 years
        var ageMultiplier = age switch
        {
            <= 5 => 1.2m,      // Higher depreciation when new
            <= 10 => 1.0m,     // Standard depreciation
            <= 15 => 0.8m,     // Slower depreciation
            <= 25 => 0.6m,     // Much slower
            _ => 0.3m           // Minimal depreciation for classics
        };

        return baseRate * ageMultiplier;
    }

    private decimal CalculateLengthAdjustment(decimal basePrice, decimal lengthDiff)
    {
        // Price typically scales with length squared (rule of thumb in marine industry)
        var adjustmentRate = basePrice * 0.08m; // 8% per foot base rate
        var scalingFactor = Math.Abs(lengthDiff) > 3m ? 1.2m : 1.0m; // Larger differences cost more per foot

        return lengthDiff * adjustmentRate * scalingFactor;
    }

    private decimal CalculateConditionAdjustment(decimal basePrice, string condition)
    {
        var multiplier = condition.ToLowerInvariant() switch
        {
            var c when c.Contains("excellent") || c.Contains("bristol") => 0.15m,
            var c when c.Contains("very good") || c.Contains("good") => 0.05m,
            var c when c.Contains("fair") => -0.10m,
            var c when c.Contains("poor") || c.Contains("project") => -0.25m,
            var c when c.Contains("needs work") || c.Contains("fixer") => -0.30m,
            _ => 0m // Unknown condition
        };

        return basePrice * multiplier;
    }

    private async Task<decimal> CalculateMarketConditionAdjustment(string make, string model, decimal basePrice)
    {
        // Get recent market trends for this boat
        var recentTrends = await GetMarketTrendsAsync(make, model, 6);

        if (recentTrends.Any())
        {
            var trend = recentTrends.First();
            var marketMultiplier = trend.PriceChangePercent / 100m * 0.5m; // 50% of trend applied
            return basePrice * marketMultiplier;
        }

        return 0m;
    }

    private decimal CalculateStandardError(List<decimal> values)
    {
        if (values.Count <= 1) return 0m;

        var mean = values.Average();
        var variance = values.Sum(v => (v - mean) * (v - mean)) / (values.Count - 1);
        var standardDeviation = (decimal)Math.Sqrt((double)variance);

        return standardDeviation / (decimal)Math.Sqrt(values.Count);
    }

    private decimal CalculateTrimmedMean(List<decimal> values, decimal trimPercent)
    {
        if (!values.Any()) return 0m;

        var sorted = values.OrderBy(v => v).ToList();
        var trimCount = (int)(sorted.Count * trimPercent);

        if (trimCount * 2 >= sorted.Count) return sorted.Average();

        var trimmed = sorted.Skip(trimCount).Take(sorted.Count - (trimCount * 2));
        return trimmed.Average();
    }

    private decimal CalculatePriceSeasonality(List<decimal> monthPrices, List<decimal> allPrices)
    {
        if (!monthPrices.Any() || !allPrices.Any()) return 0m;

        var monthAvgPrice = monthPrices.Average();
        var overallAvgPrice = allPrices.Average();

        if (overallAvgPrice == 0) return 0m;

        // Calculate how much this month deviates from annual average
        var priceDeviation = (monthAvgPrice - overallAvgPrice) / overallAvgPrice * 100m;

        // Normalize to 0-100 scale where 50 is average
        return 50m + priceDeviation;
    }

    private decimal CalculateVolumeSeasonality(List<int> monthVolumes, List<int> allVolumes)
    {
        if (!monthVolumes.Any() || !allVolumes.Any()) return 0m;

        var monthAvgVolume = monthVolumes.Average();
        var overallAvgVolume = allVolumes.Average();

        if (overallAvgVolume == 0) return 0m;

        // Calculate how much this month's volume deviates from annual average
        var volumeDeviation = ((decimal)monthAvgVolume - (decimal)overallAvgVolume) / (decimal)overallAvgVolume * 100m;

        // Normalize to 0-100 scale where 50 is average
        return 50m + volumeDeviation;
    }

    private decimal CalculateVelocitySeasonality(List<dynamic> monthData)
    {
        if (!monthData.Any()) return 0m;

        // Calculate sales velocity (sold/total ratio) for this month
        var totalListings = monthData.Sum(md => (int)md.ListingCount);
        var totalSold = monthData.Sum(md => (int)md.SoldListings);

        if (totalListings == 0) return 0m;

        var velocity = (decimal)totalSold / totalListings;

        // Scale velocity to 0-100 where typical velocity (0.1-0.3) maps to 30-70
        return Math.Min(100m, Math.Max(0m, velocity * 200m + 20m));
    }

    private decimal CalculateVolumeGrowth(int currentCount, int previousCount)
    {
        if (previousCount == 0) return currentCount > 0 ? 100m : 0m;

        return ((decimal)(currentCount - previousCount) / previousCount) * 100m;
    }

    private decimal CalculatePriceChange(decimal currentPrice, decimal previousPrice)
    {
        if (previousPrice == 0) return 0m;

        return ((currentPrice - previousPrice) / previousPrice) * 100m;
    }

    private decimal CalculateMarketVelocity(int activeCount, int soldCount, double avgDaysOnMarket)
    {
        var totalCount = activeCount + soldCount;
        if (totalCount == 0) return 0m;

        // Velocity based on sales ratio and speed of sales
        var salesRatio = (decimal)soldCount / totalCount;
        var speedFactor = avgDaysOnMarket > 0 ? Math.Min(1m, 90m / (decimal)avgDaysOnMarket) : 0m;

        return (salesRatio * 50m) + (speedFactor * 50m);
    }

    private decimal CalculateSearchInterest(List<BoatListing> currentListings, List<dynamic> historicalData)
    {
        // Use listing frequency as proxy for search interest
        var currentMonthCount = currentListings.Count;
        var historicalAverage = historicalData.Any()
            ? historicalData.Average(h => (int)h.MonthlyCount)
            : currentMonthCount;

        if (historicalAverage == 0) return 50m;

        var interestIndex = ((decimal)currentMonthCount / (decimal)historicalAverage) * 50m;
        return Math.Min(100m, Math.Max(0m, interestIndex));
    }

    private decimal CalculateMarketMomentum(dynamic current, List<dynamic> historicalData)
    {
        if (!historicalData.Any()) return 50m;

        // Calculate trend acceleration over time
        var recentMonths = historicalData.OrderByDescending(h => new DateTime((int)h.Year, (int)h.Month, 1)).Take(3).ToList();
        var olderMonths = historicalData.OrderByDescending(h => new DateTime((int)h.Year, (int)h.Month, 1)).Skip(3).Take(3).ToList();

        if (!recentMonths.Any() || !olderMonths.Any()) return 50m;

        var recentAvg = recentMonths.Average(m => (int)m.MonthlyCount);
        var olderAvg = olderMonths.Average(m => (int)m.MonthlyCount);

        if (olderAvg == 0) return recentAvg > 0 ? 75m : 25m;

        var momentum = (((decimal)recentAvg - (decimal)olderAvg) / (decimal)olderAvg) * 50m + 50m;
        return Math.Min(100m, Math.Max(0m, momentum));
    }

    private decimal CalculateGeographicDiversity(List<BoatListing> listings)
    {
        var uniqueStates = listings.Where(l => !string.IsNullOrEmpty(l.State))
                                  .Select(l => l.State)
                                  .Distinct()
                                  .Count();

        // More geographic diversity = higher trending potential
        return Math.Min(100m, uniqueStates * 20m);
    }

    private decimal CalculatePriceCompetitiveness(decimal avgPrice, decimal medianPrice, decimal volatility)
    {
        // Price competitiveness based on price distribution and volatility
        var priceSpread = avgPrice > 0 ? Math.Abs(avgPrice - medianPrice) / avgPrice : 0m;
        var spreadScore = Math.Max(0m, 100m - (priceSpread * 200m)); // Lower spread = higher score

        var volatilityScore = volatility switch
        {
            <= 0.05m => 90m,  // Very stable
            <= 0.10m => 100m, // Ideal volatility
            <= 0.20m => 80m,  // Moderate volatility
            <= 0.30m => 60m,  // High volatility
            _ => 30m           // Extreme volatility
        };

        return (spreadScore * 0.4m) + (volatilityScore * 0.6m);
    }

    private decimal CalculateCompositeTrendingScore(decimal volumeGrowth, decimal priceChange, decimal velocity,
                                                   decimal searchInterest, decimal momentum, decimal geoScore, decimal priceScore)
    {
        var weights = new Dictionary<string, decimal>
        {
            ["Volume"] = 0.25m,
            ["Price"] = 0.15m,
            ["Velocity"] = 0.20m,
            ["Search"] = 0.15m,
            ["Momentum"] = 0.15m,
            ["Geographic"] = 0.05m,
            ["PriceComp"] = 0.05m
        };

        // Normalize scores to 0-100 scale
        var normalizedVolume = Math.Min(100m, Math.Max(0m, volumeGrowth + 50m));
        var normalizedPrice = Math.Min(100m, Math.Max(0m, priceChange + 50m));

        var weightedScore =
            (weights["Volume"] * normalizedVolume) +
            (weights["Price"] * normalizedPrice) +
            (weights["Velocity"] * velocity) +
            (weights["Search"] * searchInterest) +
            (weights["Momentum"] * momentum) +
            (weights["Geographic"] * geoScore) +
            (weights["PriceComp"] * priceScore);

        return Math.Round(weightedScore, 1);
    }

    private decimal CalculateDaysOnMarketTrend(double currentDays, double previousDays)
    {
        if (previousDays == 0) return currentDays > 0 ? -50m : 0m;

        var change = ((currentDays - previousDays) / previousDays) * 100;
        return (decimal)(-change); // Negative because lower days on market is better
    }

    private decimal CalculateOverallTrendingRank(TrendingBoatResult boat, List<dynamic> allBoats)
    {
        // Multi-factor ranking considering volume, price trends, and market activity
        var volumeRank = allBoats.Count > 0
            ? (decimal)allBoats.Count(b => (int)b.CurrentCount < boat.ListingCount) / allBoats.Count * 100m
            : 50m;

        var priceRank = Math.Min(100m, Math.Max(0m, boat.PriceChangePercent + 50m));
        var velocityRank = Math.Abs(boat.DaysOnMarketTrend);

        return (volumeRank * 0.4m) + (priceRank * 0.3m) + (velocityRank * 0.3m);
    }

    private decimal CalculateRegionalCompetitiveness(List<BoatListing> listings, decimal inventoryTurnover,
                                                   decimal priceVolatility, double avgDaysOnMarket)
    {
        // Multi-factor regional competitiveness score
        var turnoverScore = Math.Min(100m, inventoryTurnover * 200m); // Higher turnover = more competitive
        var volatilityScore = priceVolatility switch
        {
            <= 0.10m => 90m,  // Low volatility = stable market
            <= 0.20m => 100m, // Moderate volatility = healthy competition
            <= 0.30m => 70m,  // High volatility = uncertain market
            _ => 40m           // Extreme volatility = poor market conditions
        };

        var speedScore = avgDaysOnMarket > 0 ? Math.Min(100m, 180m / (decimal)avgDaysOnMarket * 10m) : 50m;

        return (turnoverScore * 0.4m) + (volatilityScore * 0.3m) + (speedScore * 0.3m);
    }

    private decimal CalculateVolumeGrowthPercent(decimal currentVolume, decimal previousVolume)
    {
        if (previousVolume == 0) return currentVolume > 0 ? 100m : 0m;

        return ((currentVolume - previousVolume) / previousVolume) * 100m;
    }

    private decimal CalculateListingGrowthPercent(int currentCount, int previousCount)
    {
        if (previousCount == 0) return currentCount > 0 ? 100m : 0m;

        return ((decimal)(currentCount - previousCount) / previousCount) * 100m;
    }

    private decimal CalculatePriceVelocity(decimal currentPrice, decimal previousPrice)
    {
        if (previousPrice == 0) return 0m;

        var change = ((currentPrice - previousPrice) / previousPrice) * 100m;
        return Math.Abs(change); // Velocity is about rate of change, not direction
    }

    private decimal CalculateMarketDiversity(List<BoatListing> listings, int uniqueModels)
    {
        if (!listings.Any()) return 0m;

        // Diversity based on model variety and price ranges
        var modelDiversityScore = Math.Min(100m, uniqueModels * 10m);

        var prices = listings.Select(l => l.Price).ToList();
        var priceRange = prices.Max() - prices.Min();
        var avgPrice = prices.Average();
        var priceRangeScore = avgPrice > 0 ? Math.Min(100m, (priceRange / avgPrice) * 50m) : 0m;

        return (modelDiversityScore * 0.6m) + (priceRangeScore * 0.4m);
    }

    private decimal CalculateMarketLiquidity(List<BoatListing> listings)
    {
        if (!listings.Any()) return 0m;

        // Liquidity based on inventory turnover and time to sale
        var soldListings = listings.Where(l => !l.IsActive).ToList();
        var turnoverRatio = (decimal)soldListings.Count / listings.Count;

        var avgDaysOnMarket = soldListings.Any()
            ? soldListings.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days)
            : 180; // Default high value for no sales

        var turnoverScore = Math.Min(100m, turnoverRatio * 200m);
        var speedScore = Math.Min(100m, 180m / (decimal)avgDaysOnMarket * 100m);

        return (turnoverScore * 0.6m) + (speedScore * 0.4m);
    }

    private decimal CalculateCompositeActivityScore(decimal volumeGrowth, decimal listingGrowth, decimal priceVelocity,
                                                  decimal diversityScore, decimal liquidityScore, int activeCount)
    {
        // Normalize growth metrics to 0-100 scale
        var normalizedVolumeGrowth = Math.Min(100m, Math.Max(0m, volumeGrowth + 50m));
        var normalizedListingGrowth = Math.Min(100m, Math.Max(0m, listingGrowth + 50m));
        var normalizedPriceVelocity = Math.Min(100m, priceVelocity);

        // Scale factor based on absolute activity level
        var scaleMultiplier = Math.Min(1.2m, Math.Max(0.8m, activeCount / 20m));

        var baseScore =
            (normalizedVolumeGrowth * 0.25m) +
            (normalizedListingGrowth * 0.25m) +
            (normalizedPriceVelocity * 0.15m) +
            (diversityScore * 0.15m) +
            (liquidityScore * 0.20m);

        return Math.Round(baseScore * scaleMultiplier, 1);
    }

    private List<string> ParseComparisonFactors(string? comparisonFactors)
    {
        if (string.IsNullOrEmpty(comparisonFactors))
            return new List<string>();

        try
        {
            var factors = JsonSerializer.Deserialize<Dictionary<string, object>>(comparisonFactors);
            return factors?.Keys.ToList() ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private decimal CalculatePriceTrend(List<BoatListing> listings)
    {
        if (listings.Count < 2) return 0;

        var orderedListings = listings.OrderBy(l => l.FirstSeenDate).ToList();
        var firstHalf = orderedListings.Take(orderedListings.Count / 2);
        var secondHalf = orderedListings.Skip(orderedListings.Count / 2);

        var firstAvg = firstHalf.Average(l => l.Price);
        var secondAvg = secondHalf.Average(l => l.Price);

        return ((secondAvg - firstAvg) / firstAvg) * 100;
    }

    private decimal CalculateVolumeTrend(List<BoatListing> listings, int periodMonths)
    {
        var recentMonthCount = listings.Count(l => l.FirstSeenDate >= DateTime.UtcNow.AddMonths(-1));
        var avgMonthlyCount = (decimal)listings.Count / periodMonths;

        return avgMonthlyCount > 0 ? ((recentMonthCount - avgMonthlyCount) / avgMonthlyCount) * 100 : 0;
    }

    private decimal CalculateDaysOnMarketTrend(List<BoatListing> listings)
    {
        var soldListings = listings.Where(l => !l.IsActive).ToList();
        if (soldListings.Count < 2) return 0;

        var recentSold = soldListings.Where(l => l.LastUpdatedDate >= DateTime.UtcNow.AddDays(-30));
        var olderSold = soldListings.Where(l => l.LastUpdatedDate < DateTime.UtcNow.AddDays(-30));

        if (!recentSold.Any() || !olderSold.Any()) return 0;

        var recentAvgDays = recentSold.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days);
        var olderAvgDays = olderSold.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days);

        return (decimal)((recentAvgDays - olderAvgDays) / olderAvgDays * 100);
    }

    private decimal CalculateConfidence(int sampleSize)
    {
        return Math.Min(0.95m, sampleSize * 0.05m + 0.3m);
    }

    private double CalculateLinearTrend(List<double> values)
    {
        if (values.Count < 2) return 0;

        var n = values.Count;
        var sumX = Enumerable.Range(0, n).Sum();
        var sumY = values.Sum();
        var sumXY = values.Select((y, i) => i * y).Sum();
        var sumX2 = Enumerable.Range(0, n).Sum(i => i * i);

        return (n * sumXY - sumX * sumY) / (n * sumX2 - sumX * sumX);
    }

    private decimal CalculateMedian(List<decimal> values)
    {
        var sorted = values.OrderBy(v => v).ToList();
        var count = sorted.Count;

        if (count == 0) return 0;
        if (count % 2 == 0)
            return (sorted[count / 2 - 1] + sorted[count / 2]) / 2;
        else
            return sorted[count / 2];
    }

    private decimal CalculateStandardDeviation(List<decimal> values, decimal average)
    {
        if (values.Count <= 1) return 0;

        var sumOfSquares = values.Sum(v => (v - average) * (v - average));
        return (decimal)Math.Sqrt((double)(sumOfSquares / (values.Count - 1)));
    }

    private int CalculateAverageDaysOnMarket(List<BoatListing> listings)
    {
        var soldListings = listings.Where(l => !l.IsActive).ToList();
        if (!soldListings.Any()) return 0;

        var avgDays = soldListings.Average(l => (l.LastUpdatedDate - l.FirstSeenDate).Days);
        return (int)avgDays;
    }

    private decimal CalculateYearOverYearChange(List<dynamic> monthData)
    {
        if (monthData.Count < 2) return 0;

        var ordered = monthData.OrderByDescending(md => md.Year).ToList();
        var recent = ordered[0];
        var previous = ordered.Skip(1).FirstOrDefault();

        if (previous == null) return 0;

        return ((decimal)recent.AveragePrice - (decimal)previous.AveragePrice) / (decimal)previous.AveragePrice * 100;
    }
}
