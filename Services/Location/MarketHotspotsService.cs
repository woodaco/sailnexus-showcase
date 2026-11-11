using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Location;
using SailNexus.Engines.Abstract;

namespace SailNexus.Services.Location;

/// <summary>
/// Aggregates active listings into geographic "hotspot" market summaries.
/// Replaces the Hotspots partial of the old LocationIntelligenceService
/// god-class (T-0688).
/// </summary>
public class MarketHotspotsService : IMarketHotspotsService
{
    private readonly SailboatNexusContext _context;
    private readonly IGeoSpatialEngine _geoEngine;
    private readonly ILogger<MarketHotspotsService> _logger;

    public MarketHotspotsService(
        SailboatNexusContext context,
        IGeoSpatialEngine geoEngine,
        ILogger<MarketHotspotsService> logger)
    {
        _context = context;
        _geoEngine = geoEngine;
        _logger = logger;
    }

    public async Task<List<MarketHotspotDto>> GetMarketHotspotsAsync(
        decimal? userLatitude,
        decimal? userLongitude,
        decimal radiusMiles,
        int maxResults)
    {
        var hotspots = new List<MarketHotspotDto>();

        try
        {
            // Note: EF Core can't translate DateDiffDay inside GroupBy aggregate, so we calculate days on market client-side
            var locationGroups = await _context.BoatListings
                .Where(b => b.IsActive && b.Latitude.HasValue && b.Longitude.HasValue)
                .GroupBy(b => new { b.State, b.City })
                .Select(g => new
                {
                    State = g.Key.State,
                    City = g.Key.City,
                    ActiveListings = g.Count(),
                    AvgPrice = g.Average(b => b.Price),
                    AvgLat = g.Average(b => b.Latitude ?? 0),
                    AvgLong = g.Average(b => b.Longitude ?? 0),
                    // Cast to nullable DateTime to ensure EF Core can translate Min/Max aggregates
                    MinCreatedAt = g.Min(b => (DateTime?)b.FirstSeenDate),
                    MaxCreatedAt = g.Max(b => (DateTime?)b.FirstSeenDate)
                })
                .Where(g => g.ActiveListings >= 3) // Minimum 3 listings to be a hotspot
                .OrderByDescending(g => g.ActiveListings)
                .Take(maxResults * 2) // Get more than needed for filtering
                .ToListAsync();

            // (EF Core can't translate collection subqueries like .Select().Distinct().Take() in projections)
            var boatTypeRawData = await _context.BoatListings
                .Where(b => b.IsActive && b.Latitude.HasValue && b.Longitude.HasValue)
                .Select(b => new { b.State, b.City, BoatType = b.BoatType ?? "Unknown" })
                .ToListAsync();

            var boatTypesByLocation = boatTypeRawData
                .GroupBy(b => b.State + "_" + b.City)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(b => b.BoatType).Distinct().Take(5).ToList()
                );

            // W7-2: pull per-location price arrays so we can compute the true
            // statistical median client-side. The aggregation above gives us
            // mean — useful, but mean ≠ median in a skewed listings distribution.
            // Locations with no qualifying listings expose a null MedianPrice
            // instead of silently substituting the mean.
            var locationKeys = locationGroups
                .Select(g => $"{g.State}_{g.City}")
                .ToHashSet();
            var pricesByLocation = await _context.BoatListings
                .Where(b => b.IsActive && b.Latitude.HasValue && b.Longitude.HasValue && b.Price > 0m)
                .Select(b => new { b.State, b.City, b.Price })
                .ToListAsync();
            var medianPriceByLocation = pricesByLocation
                .GroupBy(p => $"{p.State}_{p.City}")
                .Where(g => locationKeys.Contains(g.Key))
                .ToDictionary(
                    g => g.Key,
                    g => CalculateMedian(g.Select(p => p.Price).ToList()));

            foreach (var location in locationGroups)
            {
                // Calculate average days on market client-side using min/max CreatedAt
                var minDays = location.MinCreatedAt.HasValue ? (DateTime.UtcNow - location.MinCreatedAt.Value).Days : 30;
                var maxDays = location.MaxCreatedAt.HasValue ? (DateTime.UtcNow - location.MaxCreatedAt.Value).Days : 30;
                var avgDaysOnMarket = (minDays + maxDays) / 2.0;

                var hotspot = new MarketHotspotDto
                {
                    Id = $"{location.State}_{location.City}".Replace(" ", "_"),
                    Location = $"{location.City}, {location.State}",
                    Latitude = (decimal)(location.AvgLat),
                    Longitude = (decimal)(location.AvgLong),
                    ActiveListings = location.ActiveListings,
                    TotalListings = location.ActiveListings,
                    AveragePrice = (decimal)location.AvgPrice,
                    MedianPrice = medianPriceByLocation.TryGetValue($"{location.State}_{location.City}", out var median)
                        ? median
                        : null, // No qualifying listings — emit null, never a lie.
                    AverageDaysOnMarket = (decimal)avgDaysOnMarket,
                    PopularBoatTypes = boatTypesByLocation.TryGetValue($"{location.State}_{location.City}", out var types) ? types : new List<string>()
                };

                hotspot.DemandScore = Math.Min(100, location.ActiveListings * 5);

                // Calculate market velocity (estimated)
                hotspot.MarketVelocity = Math.Max(0.5m, 10m - (decimal)(avgDaysOnMarket / 10.0));

                // Determine market trend
                hotspot.MarketTrend = hotspot.MarketVelocity > 5 ? "rising" :
                    hotspot.MarketVelocity > 2 ? "stable" : "declining";

                // Determine market type
                hotspot.MarketType = hotspot.DemandScore > 70 ? "Hot Market" :
                    hotspot.DemandScore > 40 ? "Balanced Market" : "Buyer's Market";

                hotspot.ActivityLevel = location.ActiveListings > 20 ? "high" :
                    location.ActiveListings > 10 ? "medium" : "low";

                if (userLatitude.HasValue && userLongitude.HasValue)
                {
                    var distance = _geoEngine.CalculateDistance(
                        (double)userLatitude.Value,
                        (double)userLongitude.Value,
                        (double)location.AvgLat,
                        (double)location.AvgLong);

                    hotspot.DistanceFromUser = (decimal)distance;

                    // Only include if within radius
                    if (distance > (double)radiusMiles)
                        continue;

                    hotspot.EstimatedTravelCost = new TravelCostEstimateDto
                    {
                        Distance = (decimal)distance,
                        EstimatedCost = CalculateSimpleTravelCost(distance),
                        TravelMethod = distance < 300 ? "Driving" : "Flying",
                        TravelTimeHours = distance < 300 ? (decimal)(distance / 50) : (decimal)(distance / 400 + 3),
                        Notes = new List<string>()
                    };
                }

                hotspot.Insights = GenerateHotspotInsights(hotspot);

                hotspots.Add(hotspot);
            }

            return hotspots
                .OrderByDescending(h => h.DemandScore)
                .ThenByDescending(h => h.ActiveListings)
                .Take(maxResults)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting market hotspots");
            return hotspots;
        }
    }

    /// <summary>
    /// True statistical median over an unsorted price list. Returns null
    /// when the list is empty — never fakes a value (W7-2).
    /// </summary>
    private static decimal? CalculateMedian(IReadOnlyList<decimal> prices)
    {
        if (prices.Count == 0) return null;
        var sorted = prices.OrderBy(p => p).ToArray();
        var mid = sorted.Length / 2;
        return sorted.Length % 2 == 1
            ? sorted[mid]
            : (sorted[mid - 1] + sorted[mid]) / 2m;
    }

    private static decimal CalculateSimpleTravelCost(double distance)
    {
        if (distance < 300) // Driving
        {
            var fuelCost = (decimal)(distance * 2 * 0.15);
            var meals = (decimal)(distance / 250 * 30);
            return fuelCost + meals;
        }
        else // Flying
        {
            var flightCost = 150m + (decimal)(distance * 0.20);
            var carRental = 85m;
            return flightCost + carRental;
        }
    }

    private static List<string> GenerateHotspotInsights(MarketHotspotDto hotspot)
    {
        var insights = new List<string>();

        if (hotspot.DemandScore > 70)
            insights.Add("High buyer activity in this area");
        if (hotspot.AverageDaysOnMarket < 30)
            insights.Add("Boats sell quickly here");
        if (hotspot.AverageDaysOnMarket > 90)
            insights.Add("Longer selling times may offer negotiation opportunities");
        if (hotspot.ActiveListings > 15)
            insights.Add("Good selection of boats available");
        if (hotspot.PopularBoatTypes.Count > 3)
            insights.Add("Diverse boat types available");

        return insights;
    }
}
