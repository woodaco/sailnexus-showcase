namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Response DTO for smart alert creation endpoints
/// </summary>
public class SmartAlertCreatedResponse
{
    /// <summary>
    /// The ID of the created alert
    /// </summary>
    public int AlertId { get; set; }

    /// <summary>
    /// The type of smart alert created (e.g., "SimilarToBoat", "GreatDeal", "NewInCluster")
    /// </summary>
    public string AlertType { get; set; } = "";

    /// <summary>
    /// Human-readable message describing the alert
    /// </summary>
    public string Message { get; set; } = "";
}

/// <summary>
/// Request DTO for creating a great deals smart alert
/// </summary>
public class WatchDealsRequest
{
    /// <summary>
    /// Optional custom name for the alert
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Optional description of what this alert monitors
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Minimum deal score (0-100) to trigger the alert. Default 75.
    /// </summary>
    public decimal? MinDealScore { get; set; }

    /// <summary>
    /// Minimum condition score (0-100) for quality filtering
    /// </summary>
    public decimal? MinConditionScore { get; set; }

    /// <summary>
    /// Whether to also include undervalued boats (market position = "undervalued")
    /// </summary>
    public bool IncludeUndervalued { get; set; } = false;

    /// <summary>
    /// List of boat manufacturers to include
    /// </summary>
    public List<string>? Makes { get; set; }

    /// <summary>
    /// List of boat models to include
    /// </summary>
    public List<string>? Models { get; set; }

    /// <summary>
    /// List of boat types to include
    /// </summary>
    public List<string>? BoatTypes { get; set; }

    /// <summary>
    /// Minimum price filter
    /// </summary>
    public decimal? MinPrice { get; set; }

    /// <summary>
    /// Maximum price filter
    /// </summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>
    /// Minimum length filter in feet
    /// </summary>
    public decimal? MinLength { get; set; }

    /// <summary>
    /// Maximum length filter in feet
    /// </summary>
    public decimal? MaxLength { get; set; }

    /// <summary>
    /// Minimum model year filter
    /// </summary>
    public int? MinYear { get; set; }

    /// <summary>
    /// Maximum model year filter
    /// </summary>
    public int? MaxYear { get; set; }
}

/// <summary>
/// Enumeration of smart alert types (types >= 10 require Pro+ subscription)
/// </summary>
public enum SmartAlertType
{
    /// <summary>
    /// Standard price drop alert (no subscription required)
    /// </summary>
    PriceDrop = 0,

    /// <summary>
    /// New listing alert (no subscription required)
    /// </summary>
    NewListing = 1,

    /// <summary>
    /// Criteria match alert (no subscription required)
    /// </summary>
    CriteriaMatch = 2,

    /// <summary>
    /// Great deal finder - high deal score boats (Pro+ required)
    /// </summary>
    GreatDeal = 10,

    /// <summary>
    /// Undervalued boats - market position = "undervalued" (Pro+ required)
    /// </summary>
    Undervalued = 11,

    /// <summary>
    /// Similar to specific boat (Pro+ required)
    /// </summary>
    SimilarToBoat = 20,

    /// <summary>
    /// Similar to user's favorites (Pro+ required)
    /// </summary>
    SimilarToFavorites = 21,

    /// <summary>
    /// New boats in watched semantic cluster (Pro+ required)
    /// </summary>
    NewInCluster = 22,

    /// <summary>
    /// Market segment growth detection (Pro+ required)
    /// </summary>
    MarketTrend = 30
}
