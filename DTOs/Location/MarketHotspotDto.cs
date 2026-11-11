namespace SailNexus.DTOs.Location;

/// <summary>
/// Represents a market hotspot - a location with high demand and activity
/// </summary>
public class MarketHotspotDto
{
    public string Id { get; set; } = "";
    public string Location { get; set; } = "";
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }

    // Listing metrics
    public int ActiveListings { get; set; }
    public int TotalListings { get; set; }

    // Price metrics
    public decimal AveragePrice { get; set; }
    /// <summary>
    /// True statistical median over the location's active listings. Null when
    /// the location has no qualifying listings — never falls back to the mean
    /// (W7-2).
    /// </summary>
    public decimal? MedianPrice { get; set; }
    public decimal? PriceChange { get; set; }

    // Demand metrics
    public decimal DemandScore { get; set; } // 0-100
    public decimal MarketVelocity { get; set; } // Listings sold per month
    public decimal AverageDaysOnMarket { get; set; }

    // Market classification
    public string MarketTrend { get; set; } = ""; // "rising", "stable", "declining"
    public string MarketType { get; set; } = ""; // "Hot Market", "Balanced Market", "Buyer's Market"
    public string ActivityLevel { get; set; } = ""; // "high", "medium", "low"

    // Insights
    public List<string> Insights { get; set; } = new();
    public List<string> PopularBoatTypes { get; set; } = new();

    // Distance (if user location provided)
    public decimal? DistanceFromUser { get; set; }
    public TravelCostEstimateDto? EstimatedTravelCost { get; set; }
}

/// <summary>
/// Simple travel cost estimate for hotspot distances
/// </summary>
public class TravelCostEstimateDto
{
    public decimal Distance { get; set; }
    public decimal EstimatedCost { get; set; }
    public string TravelMethod { get; set; } = "";
    public decimal? TravelTimeHours { get; set; }
    public List<string> Notes { get; set; } = new();
}
