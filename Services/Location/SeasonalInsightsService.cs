using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;
using SeasonalPattern = (decimal DemandMultiplier, decimal PriceVariance, int InventoryLevel, decimal DaysOnMarket);

namespace SailNexus.Services.Location;

/// <summary>
/// Computes seasonal market-timing insights for a city / state / lat-lon.
/// Replaces the Seasonal partial of the old LocationIntelligenceService
/// god-class (T-0688). The historical-merge helper + the
/// HistoricalSeasonalAggregate record stay on this class as
/// internal-statics — the regression-pinning unit tests in
/// Tests/Unit/Services/Location/SeasonalMergeTests.cs reference them by name.
/// </summary>
public class SeasonalInsightsService : ISeasonalInsightsService
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SeasonalInsightsService> _logger;

    public SeasonalInsightsService(
        SailboatNexusContext context,
        ILogger<SeasonalInsightsService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task<SeasonalLocationInsightsDto> GetSeasonalInsightsAsync(
        decimal? latitude,
        decimal? longitude,
        string? city,
        string? state)
    {
        var currentMonth = DateTime.UtcNow.Month;
        var currentSeason = GetSeason(currentMonth);
        var region = DetermineRegion(state, latitude);

        var insights = new SeasonalLocationInsightsDto
        {
            Location = !string.IsNullOrEmpty(city) && !string.IsNullOrEmpty(state)
                ? $"{city}, {state}"
                : state ?? "Unknown",
            CurrentSeason = currentSeason
        };

        try
        {
            // W7-3: prefer MarketTrend-derived aggregates (region + period→season)
            // over the hardcoded regional table. When MarketTrend has no rows for
            // a season, drop to BoatListings-derived history; when both are
            // empty, fall back to the regional default and log a warning so
            // we can spot regions that need backfill.
            var trendData = await GetMarketTrendSeasonalDataAsync(region);
            var listingData = await GetHistoricalSeasonalDataAsync(state, city);

            var basePatterns = GetRegionalSeasonalPatterns(region);
            var afterTrend = MergeTrendIntoSeasonalPatterns(basePatterns, trendData, region);
            var seasonalPatterns = MergeHistoricalIntoSeasonalPatterns(afterTrend, listingData);

            insights.SeasonalDemandMultiplier = seasonalPatterns[currentSeason].DemandMultiplier;
            insights.SeasonalPriceVariance = seasonalPatterns[currentSeason].PriceVariance;

            // Determine best buying times (lowest demand = best price for buyer)
            var bestSeason = seasonalPatterns.MinBy(s => s.Value.DemandMultiplier);
            var worstSeason = seasonalPatterns.MaxBy(s => s.Value.DemandMultiplier);

            insights.BestBuyingSeason = bestSeason.Key;
            insights.WorstBuyingSeason = worstSeason.Key;
            insights.BestBuyingMonths = GetMonthsForSeason(bestSeason.Key);

            // Generate advice based on current season
            insights.CurrentSeasonAdvice = GenerateSeasonalAdvice(currentSeason, region, seasonalPatterns);
            insights.Description = $"The {region} region experiences {GetSeasonalDescription(region)}";

            foreach (var pattern in seasonalPatterns)
            {
                insights.SeasonalTrends.Add(new SeasonalTrendDto
                {
                    Season = pattern.Key,
                    DemandMultiplier = pattern.Value.DemandMultiplier,
                    AveragePriceChange = pattern.Value.PriceVariance,
                    AverageInventory = pattern.Value.InventoryLevel,
                    AverageDaysOnMarket = pattern.Value.DaysOnMarket,
                    Description = GetSeasonDescription(pattern.Key, region)
                });
            }

            insights.WeatherConsiderations = GetWeatherConsiderations(region, currentSeason);

            insights.MarketTimingTips = GetMarketTimingTips(region, currentSeason, seasonalPatterns);

            insights.Advice = new List<string>
            {
                insights.CurrentSeasonAdvice,
                $"Best time to buy: {insights.BestBuyingSeason} ({string.Join(", ", insights.BestBuyingMonths)})",
                $"Peak prices typically occur in: {insights.WorstBuyingSeason}"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating seasonal insights");
            insights.CurrentSeasonAdvice = "Unable to calculate detailed seasonal patterns for this location";
        }

        return insights;
    }

    private static Season GetSeason(int month)
    {
        return month switch
        {
            12 or 1 or 2 => Season.Winter,
            3 or 4 or 5 => Season.Spring,
            6 or 7 or 8 => Season.Summer,
            _ => Season.Fall
        };
    }

    private static string DetermineRegion(string? state, decimal? latitude)
    {
        if (!string.IsNullOrEmpty(state))
        {
            var northernStates = new[] { "ME", "NH", "VT", "MA", "CT", "RI", "NY", "NJ", "PA", "OH", "MI", "WI", "MN", "WA", "OR" };
            var southernStates = new[] { "FL", "TX", "LA", "MS", "AL", "GA", "SC", "NC" };
            var westCoastStates = new[] { "CA", "OR", "WA" };

            if (northernStates.Contains(state, StringComparer.OrdinalIgnoreCase))
                return "Northern";
            if (southernStates.Contains(state, StringComparer.OrdinalIgnoreCase))
                return "Southern";
            if (westCoastStates.Contains(state, StringComparer.OrdinalIgnoreCase))
                return "West Coast";
        }

        if (latitude.HasValue)
        {
            if (latitude > 40) return "Northern";
            if (latitude < 35) return "Southern";
        }

        return "Mid-Atlantic";
    }

    private static Dictionary<Season, SeasonalPattern> GetRegionalSeasonalPatterns(string region)
    {
        return region switch
        {
            "Northern" => new Dictionary<Season, SeasonalPattern>
            {
                [Season.Spring] = (1.2m, 0.05m, 150, 45m),
                [Season.Summer] = (1.5m, 0.10m, 200, 35m),
                [Season.Fall] = (0.9m, -0.05m, 180, 55m),
                [Season.Winter] = (0.6m, -0.15m, 100, 90m)
            },
            "Southern" => new Dictionary<Season, SeasonalPattern>
            {
                [Season.Spring] = (1.1m, 0.03m, 180, 40m),
                [Season.Summer] = (0.9m, -0.02m, 160, 50m), // Too hot
                [Season.Fall] = (1.2m, 0.05m, 190, 38m),
                [Season.Winter] = (1.3m, 0.08m, 200, 35m) // Snowbirds
            },
            "West Coast" => new Dictionary<Season, SeasonalPattern>
            {
                [Season.Spring] = (1.15m, 0.04m, 170, 42m),
                [Season.Summer] = (1.25m, 0.06m, 190, 38m),
                [Season.Fall] = (1.0m, 0.00m, 175, 45m),
                [Season.Winter] = (0.85m, -0.05m, 140, 55m)
            },
            _ => new Dictionary<Season, SeasonalPattern>
            {
                [Season.Spring] = (1.1m, 0.03m, 165, 43m),
                [Season.Summer] = (1.2m, 0.05m, 180, 40m),
                [Season.Fall] = (0.95m, -0.02m, 170, 48m),
                [Season.Winter] = (0.75m, -0.10m, 120, 65m)
            }
        };
    }

    private static List<string> GetMonthsForSeason(Season season)
    {
        return season switch
        {
            Season.Winter => new List<string> { "December", "January", "February" },
            Season.Spring => new List<string> { "March", "April", "May" },
            Season.Summer => new List<string> { "June", "July", "August" },
            _ => new List<string> { "September", "October", "November" }
        };
    }

    private static string GenerateSeasonalAdvice(Season currentSeason, string region, Dictionary<Season, SeasonalPattern> patterns)
    {
        var currentPattern = patterns[currentSeason];

        if (currentPattern.DemandMultiplier < 0.9m)
            return $"Good time to buy in the {region} region - lower demand means more negotiating power";
        if (currentPattern.DemandMultiplier > 1.2m)
            return $"Peak season in the {region} region - expect higher prices and faster sales";
        return $"Moderate market conditions in the {region} region - balanced buyer/seller dynamics";
    }

    private static string GetSeasonalDescription(string region)
    {
        return region switch
        {
            "Northern" => "significant seasonal variation with peak activity in summer and reduced activity in winter due to weather",
            "Southern" => "year-round activity with increased demand during winter months from seasonal residents",
            "West Coast" => "relatively stable conditions year-round with slight summer peak",
            _ => "typical seasonal patterns with spring and summer peaks"
        };
    }

    private static string GetSeasonDescription(Season season, string region)
    {
        return (season, region) switch
        {
            (Season.Winter, "Northern") => "Reduced activity due to cold weather; good negotiating opportunities",
            (Season.Winter, "Southern") => "Peak season with snowbird migration; higher demand and prices",
            (Season.Summer, "Northern") => "Peak boating and buying season; highest prices and fastest sales",
            (Season.Summer, "Southern") => "Slower season due to heat; potential for deals",
            _ => $"Typical {season.ToLowerString()} conditions for the {region} region"
        };
    }

    private static List<string> GetWeatherConsiderations(string region, Season currentSeason)
    {
        var considerations = new List<string>();

        if (region == "Northern" && currentSeason == Season.Winter)
        {
            considerations.Add("Boats may be winterized and difficult to sea trial");
            considerations.Add("Ice and snow may limit marina access");
        }
        if (region == "Southern" && (currentSeason == Season.Summer || currentSeason == Season.Fall))
        {
            considerations.Add("Hurricane season considerations for Florida and Gulf states");
        }
        if (region == "West Coast")
        {
            considerations.Add("Generally favorable conditions year-round");
        }

        considerations.Add("Check local weather forecasts when planning boat inspections");
        return considerations;
    }

    private static List<string> GetMarketTimingTips(string region, Season currentSeason, Dictionary<Season, SeasonalPattern> patterns)
    {
        var tips = new List<string>();
        var current = patterns[currentSeason];

        if (current.DemandMultiplier < 0.9m)
            tips.Add("Lower demand season - more room for price negotiation");
        if (current.InventoryLevel > 170)
            tips.Add("Good inventory levels - more boats to choose from");
        if (current.DaysOnMarket > 50)
            tips.Add("Longer listing times - sellers may be more motivated");

        tips.Add($"Current average days on market: {current.DaysOnMarket:N0} days");
        return tips;
    }

    /// <summary>
    /// Per-season aggregates pulled from the MarketTrend table for the
    /// region. Each row carries demand + price-variance signals that come
    /// from the aggregation job, which is more durable than re-deriving them
    /// from BoatListings on every call (W7-3).
    /// </summary>
    internal sealed record MarketTrendSeasonalAggregate(
        Season Season,
        int TotalActiveListings,
        decimal AveragePrice,
        decimal AveragePricePerFoot,
        decimal AverageDemandScore,
        decimal AverageDaysOnMarket);

    private async Task<IReadOnlyDictionary<Season, MarketTrendSeasonalAggregate>>
        GetMarketTrendSeasonalDataAsync(string region)
    {
        var empty = (IReadOnlyDictionary<Season, MarketTrendSeasonalAggregate>)
            new Dictionary<Season, MarketTrendSeasonalAggregate>();

        if (string.IsNullOrWhiteSpace(region)) return empty;

        var cutoff = DateTime.UtcNow.AddMonths(-24);

        // Pull only what we need from MarketTrend; bucket by PeriodStart month
        // into a season in memory (EF can't translate the month→season switch).
        var rows = await _context.MarketTrends
            .AsNoTracking()
            .Where(t => t.Region == region && t.PeriodStart >= cutoff)
            .Select(t => new
            {
                t.PeriodStart,
                t.ActiveListingCount,
                t.AveragePrice,
                t.AveragePricePerFoot,
                t.DemandScore,
                t.AverageDaysOnMarket,
            })
            .ToListAsync();

        if (rows.Count == 0) return empty;

        var bySeason = rows
            .GroupBy(r => GetSeason(r.PeriodStart.Month))
            .ToDictionary(
                g => g.Key,
                g => new MarketTrendSeasonalAggregate(
                    Season: g.Key,
                    TotalActiveListings: g.Sum(r => r.ActiveListingCount),
                    AveragePrice: g.Sum(r => r.ActiveListingCount) > 0
                        ? g.Sum(r => r.AveragePrice * r.ActiveListingCount) / g.Sum(r => r.ActiveListingCount)
                        : 0m,
                    AveragePricePerFoot: g.Average(r => r.AveragePricePerFoot),
                    AverageDemandScore: g.Average(r => r.DemandScore),
                    AverageDaysOnMarket: (decimal)g.Average(r => r.AverageDaysOnMarket)));

        return bySeason;
    }

    internal const int MinListingsPerSeasonForTrendOverride = 25;

    /// <summary>
    /// Merges MarketTrend-derived aggregates into the seasonal-pattern table.
    /// A season switches to trend-derived numbers only once the cumulative
    /// listing volume crosses the threshold so a single sparse month can't
    /// hijack the panel. Logs a warning per region+season that stays on the
    /// hardcoded fallback so we can spot data gaps (W7-3).
    /// </summary>
    private Dictionary<Season, SeasonalPattern> MergeTrendIntoSeasonalPatterns(
        Dictionary<Season, SeasonalPattern> patterns,
        IReadOnlyDictionary<Season, MarketTrendSeasonalAggregate> trends,
        string region)
    {
        if (trends.Count == 0)
        {
            _logger.LogWarning(
                "No MarketTrend rows for region {Region}; falling back to hardcoded seasonal pattern",
                region);
            return patterns;
        }

        var totalListings = trends.Values.Sum(a => a.TotalActiveListings);
        if (totalListings <= 0) return patterns;

        var yearAvgPrice = trends.Values.Sum(a => a.AveragePrice * a.TotalActiveListings) / totalListings;

        var merged = new Dictionary<Season, SeasonalPattern>(patterns);
        foreach (var (season, agg) in trends)
        {
            if (agg.TotalActiveListings < MinListingsPerSeasonForTrendOverride)
            {
                _logger.LogWarning(
                    "MarketTrend coverage thin for region {Region} season {Season}: " +
                    "{Count} listings (<{Min}); keeping hardcoded default",
                    region, season, agg.TotalActiveListings, MinListingsPerSeasonForTrendOverride);
                continue;
            }

            var demand = totalListings > 0
                ? Math.Round((decimal)agg.TotalActiveListings / totalListings * 4m, 3)
                : patterns[season].DemandMultiplier;

            var priceVariance = yearAvgPrice > 0
                ? Math.Round((agg.AveragePrice - yearAvgPrice) / yearAvgPrice, 3)
                : patterns[season].PriceVariance;

            merged[season] = (
                DemandMultiplier: demand,
                PriceVariance: priceVariance,
                InventoryLevel: agg.TotalActiveListings,
                DaysOnMarket: Math.Round(agg.AverageDaysOnMarket, 1));
        }

        return merged;
    }

    /// <summary>
    /// Per-season aggregates pulled from BoatListings for a given location.
    /// A season's row is null when sample size falls below
    /// MinSamplesPerSeasonForOverride — the caller keeps the regional default
    /// for that season instead of overriding it with noise.
    /// </summary>
    internal sealed record HistoricalSeasonalAggregate(
        Season Season,
        int ListingCount,
        decimal AveragePrice,
        decimal MedianDaysOnMarket);

    internal const int MinSamplesPerSeasonForOverride = 5;

    private async Task<IReadOnlyDictionary<Season, HistoricalSeasonalAggregate>>
        GetHistoricalSeasonalDataAsync(string? state, string? city)
    {
        var empty = (IReadOnlyDictionary<Season, HistoricalSeasonalAggregate>)
            new Dictionary<Season, HistoricalSeasonalAggregate>();

        if (string.IsNullOrWhiteSpace(state) && string.IsNullOrWhiteSpace(city))
            return empty;

        // 24 months of history balances signal vs. relevance — older listings
        // sit on stale macro conditions (interest rates, fuel prices) that
        // distort current seasonality.
        var cutoff = DateTime.UtcNow.AddMonths(-24);

        var query = _context.BoatListings
            .AsNoTracking()
            .Where(b => b.FirstSeenDate >= cutoff && b.Price > 0);

        // City narrows when supplied; otherwise fall back to state-wide so a
        // sparse city still benefits from regional history.
        if (!string.IsNullOrWhiteSpace(city))
            query = query.Where(b => b.City == city);
        else
            query = query.Where(b => b.State == state);

        // Pull only the columns we need, project into memory, then bucket by
        // season here — EF can't translate the month→season switch.
        var rows = await query
            .Select(b => new
            {
                b.FirstSeenDate,
                b.LastSeenDate,
                b.Price,
            })
            .ToListAsync();

        if (rows.Count == 0)
            return empty;

        var bySeason = rows
            .GroupBy(r => GetSeason(r.FirstSeenDate.Month))
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var prices = g.Select(r => r.Price).OrderBy(p => p).ToList();
                    var dom = g
                        .Select(r => (decimal)Math.Max(0, (r.LastSeenDate - r.FirstSeenDate).TotalDays))
                        .OrderBy(d => d)
                        .ToList();
                    return new HistoricalSeasonalAggregate(
                        Season: g.Key,
                        ListingCount: g.Count(),
                        AveragePrice: prices.Average(),
                        MedianDaysOnMarket: Median(dom));
                });

        return bySeason;
    }

    private static decimal Median(IReadOnlyList<decimal> sorted)
    {
        if (sorted.Count == 0) return 0m;
        var mid = sorted.Count / 2;
        return sorted.Count % 2 == 1
            ? sorted[mid]
            : (sorted[mid - 1] + sorted[mid]) / 2m;
    }

    /// <summary>
    /// Overlays real per-season DB aggregates onto the hardcoded regional
    /// pattern dictionary. Each season independently switches to DB-derived
    /// values once it crosses the minimum sample threshold; under-sampled
    /// seasons keep the regional default so the panel never shows a multiplier
    /// computed from one or two listings.
    /// </summary>
    internal static Dictionary<Season, SeasonalPattern>
        MergeHistoricalIntoSeasonalPatterns(
            Dictionary<Season, SeasonalPattern> patterns,
            IReadOnlyDictionary<Season, HistoricalSeasonalAggregate> history)
    {
        if (history.Count == 0) return patterns;

        // Use total volume as the baseline so each season's DemandMultiplier
        // is its share of the year's listings × 4 (so 1.0 = average season).
        var totalListings = history.Values.Sum(a => a.ListingCount);
        if (totalListings <= 0) return patterns;

        // Average price across ALL seasons becomes the price-variance pivot;
        // each season's variance is (seasonAvg - yearAvg) / yearAvg.
        var yearAvgPrice = history.Values.Sum(a => a.AveragePrice * a.ListingCount) / totalListings;

        var merged = new Dictionary<Season, SeasonalPattern>(patterns);
        foreach (var (season, agg) in history)
        {
            if (agg.ListingCount < MinSamplesPerSeasonForOverride) continue;

            var demand = totalListings > 0
                ? Math.Round((decimal)agg.ListingCount / totalListings * 4m, 3)
                : patterns[season].DemandMultiplier;

            var priceVariance = yearAvgPrice > 0
                ? Math.Round((agg.AveragePrice - yearAvgPrice) / yearAvgPrice, 3)
                : patterns[season].PriceVariance;

            merged[season] = (
                DemandMultiplier: demand,
                PriceVariance: priceVariance,
                InventoryLevel: agg.ListingCount,
                DaysOnMarket: Math.Round(agg.MedianDaysOnMarket, 1));
        }

        return merged;
    }
}
