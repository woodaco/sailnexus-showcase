using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Managers.Concrete.Analytics;

/// <summary>
/// Pure functions used by the analytics manager family (T-0688 Wave C split).
/// Distribution buckets, timeframe parsing, seasonal factor, and the
/// EF-side top-makes / location aggregations are shared between
/// <see cref="GrowthForecastManager"/>, <see cref="MarketStatisticsManager"/>,
/// and <see cref="MarketInsightsManager"/>. Internal — these were private
/// helpers on the old god <c>AnalyticsManager</c> partial.
/// </summary>
internal static class AnalyticsDistributionHelpers
{
    public static List<string> ParseRelatedMakes(string? tags)
    {
        if (string.IsNullOrEmpty(tags)) return new List<string>();
        return tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
    }

    public static int ParseTimeframeToMonths(string timeframe)
    {
        if (string.IsNullOrEmpty(timeframe)) return 12;

        // Handle formats like "12m", "6m", "3m", "1y", "2y"
        timeframe = timeframe.ToLower().Trim();

        if (timeframe.EndsWith("m"))
        {
            if (int.TryParse(timeframe.TrimEnd('m'), out var months))
            {
                return Math.Min(Math.Max(months, 1), 24);
            }
        }
        else if (timeframe.EndsWith("y"))
        {
            if (int.TryParse(timeframe.TrimEnd('y'), out var years))
            {
                return Math.Min(Math.Max(years * 12, 12), 24);
            }
        }
        else if (int.TryParse(timeframe, out var numMonths))
        {
            return Math.Min(Math.Max(numMonths, 1), 24);
        }

        return 12; // Default to 12 months
    }

    public static decimal CalculateSeasonalFactor(int month)
    {
        // Sailboat market typically peaks in spring/summer
        return month switch
        {
            3 or 4 or 5 => 1.15m,   // Spring - high demand
            6 or 7 or 8 => 1.10m,   // Summer - moderate high
            9 or 10 => 1.0m,        // Fall - stable
            11 or 12 or 1 or 2 => 0.90m, // Winter - lower demand
            _ => 1.0m
        };
    }

    public static Dictionary<string, int> CalculatePriceDistribution(List<decimal> prices)
    {
        var distribution = new Dictionary<string, int>
        {
            { "Under $25K", prices.Count(p => p < 25000) },
            { "$25K-$50K", prices.Count(p => p >= 25000 && p < 50000) },
            { "$50K-$100K", prices.Count(p => p >= 50000 && p < 100000) },
            { "$100K-$250K", prices.Count(p => p >= 100000 && p < 250000) },
            { "$250K-$500K", prices.Count(p => p >= 250000 && p < 500000) },
            { "$500K+", prices.Count(p => p >= 500000) }
        };
        return distribution;
    }

    public static async Task<Dictionary<string, int>> CalculateTopMakesAsync(
        SailboatNexusContext ctx,
        CancellationToken ct,
        int limit = 10)
    {
        var topMakes = await ctx.BoatListings
            .Where(bl => bl.IsActive && !bl.IsDeleted && !string.IsNullOrEmpty(bl.Make))
            .GroupBy(bl => bl.Make)
            .OrderByDescending(g => g.Count())
            .Take(limit)
            .Select(g => new { Make = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Make ?? "Unknown", x => x.Count, ct);

        return topMakes;
    }

    public static async Task<Dictionary<string, int>> CalculateLocationDistributionAsync(
        SailboatNexusContext ctx,
        CancellationToken ct)
    {
        var distribution = await ctx.BoatListings
            .Where(bl => bl.IsActive && !bl.IsDeleted && !string.IsNullOrEmpty(bl.Country))
            .GroupBy(bl => bl.Country)
            .OrderByDescending(g => g.Count())
            .Take(10)
            .Select(g => new { Country = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Country ?? "Unknown", x => x.Count, ct);

        return distribution;
    }

    public static Dictionary<string, int> CalculateLengthDistribution(List<decimal> lengths)
    {
        var distribution = new Dictionary<string, int>
        {
            { "Under 30ft", lengths.Count(l => l < 30) },
            { "30-35ft", lengths.Count(l => l >= 30 && l < 35) },
            { "35-40ft", lengths.Count(l => l >= 35 && l < 40) },
            { "40-45ft", lengths.Count(l => l >= 40 && l < 45) },
            { "45-50ft", lengths.Count(l => l >= 45 && l < 50) },
            { "50ft+", lengths.Count(l => l >= 50) }
        };
        return distribution;
    }

    public static Dictionary<string, int> CalculateYearDistribution(List<int> years)
    {
        var distribution = new Dictionary<string, int>
        {
            { "Pre-1980", years.Count(y => y < 1980) },
            { "1980-1989", years.Count(y => y >= 1980 && y < 1990) },
            { "1990-1999", years.Count(y => y >= 1990 && y < 2000) },
            { "2000-2009", years.Count(y => y >= 2000 && y < 2010) },
            { "2010-2019", years.Count(y => y >= 2010 && y < 2020) },
            { "2020+", years.Count(y => y >= 2020) }
        };
        return distribution;
    }

    public static decimal CalculateMedian(List<decimal> values)
    {
        if (!values.Any()) return 0;

        var sorted = values.OrderBy(v => v).ToList();
        var count = sorted.Count;

        if (count % 2 == 0)
        {
            return (sorted[count / 2 - 1] + sorted[count / 2]) / 2;
        }

        return sorted[count / 2];
    }
}
