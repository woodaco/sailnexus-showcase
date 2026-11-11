namespace SailNexus.DTOs.Notifications;

/// <summary>
/// Request DTO for creating a notification-based price alert with filtering and notification options.
/// </summary>
public class CreateUserPriceAlertRequest
{
    /// <summary>
    /// The ID of the specific listing to monitor, or 0 for filter-based alerts.
    /// </summary>
    public int ListingId { get; set; }

    /// <summary>
    /// The target price threshold for triggering the alert.
    /// </summary>
    public decimal TargetPrice { get; set; }

    /// <summary>
    /// The type of price change that triggers the alert.
    /// </summary>
    public DataQualityAlertType AlertType { get; set; } = DataQualityAlertType.PriceReduction;

    /// <summary>
    /// Whether the alert is currently active. Defaults to true.
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Optional user notes about this alert.
    /// </summary>
    public string? Notes { get; set; }

    /// <summary>
    /// Display name for the alert.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// Description of what this alert monitors.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Maximum price filter for matching boats.
    /// </summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>
    /// Minimum price filter for matching boats.
    /// </summary>
    public decimal? MinPrice { get; set; }

    /// <summary>
    /// Minimum length filter in feet.
    /// </summary>
    public decimal? MinLength { get; set; }

    /// <summary>
    /// Maximum length filter in feet.
    /// </summary>
    public decimal? MaxLength { get; set; }

    /// <summary>
    /// Minimum model year filter.
    /// </summary>
    public int? MinYear { get; set; }

    /// <summary>
    /// Maximum model year filter.
    /// </summary>
    public int? MaxYear { get; set; }

    /// <summary>
    /// List of boat manufacturers to include.
    /// </summary>
    public List<string>? Makes { get; set; }

    /// <summary>
    /// List of boat models to include.
    /// </summary>
    public List<string>? Models { get; set; }

    /// <summary>
    /// List of geographic locations to monitor.
    /// </summary>
    public List<string>? Locations { get; set; }

    /// <summary>
    /// List of boat types to include.
    /// </summary>
    public List<string>? BoatTypes { get; set; }

    /// <summary>
    /// List of required features for matching boats.
    /// </summary>
    public List<string>? RequiredFeatures { get; set; }

    /// <summary>
    /// Whether to send email notifications. Defaults to true.
    /// </summary>
    public bool EmailEnabled { get; set; } = true;

    /// <summary>
    /// Whether to send SMS notifications. Defaults to false.
    /// </summary>
    public bool SmsEnabled { get; set; } = false;

    /// <summary>
    /// Whether to send push notifications. Defaults to true.
    /// </summary>
    public bool PushEnabled { get; set; } = true;

    /// <summary>
    /// How often to send notifications (e.g., "immediate", "daily", "weekly").
    /// </summary>
    public string? AlertFrequency { get; set; }

    /// <summary>
    /// Minimum percentage price drop to trigger the alert.
    /// </summary>
    public decimal? PriceDropThreshold { get; set; }

    // ===== SMART ALERT FIELDS (Pro+ subscription required) =====

    /// <summary>
    /// Smart Alert Type: 0=PriceDrop, 1=NewListing, 2=CriteriaMatch,
    /// 10=GreatDeal, 11=Undervalued, 20=SimilarToBoat, 21=SimilarToFavorites,
    /// 22=NewInCluster, 30=MarketTrend.
    /// Types >= 10 require Pro+ subscription.
    /// </summary>
    public int SmartAlertType { get; set; } = 0;

    /// <summary>
    /// Minimum deal score (0-100) for GreatDeal (type 10) alerts.
    /// </summary>
    public decimal? MinDealScore { get; set; }

    /// <summary>
    /// Minimum condition score (0-100) for quality filtering.
    /// </summary>
    public decimal? MinConditionScore { get; set; }

    /// <summary>
    /// Target market position: "undervalued", "fair", or null for any.
    /// </summary>
    public string? TargetMarketPosition { get; set; }

    /// <summary>
    /// For SimilarToBoat (type 20) alerts: the boat listing ID to find similar boats for.
    /// </summary>
    public int? WatchedBoatListingId { get; set; }

    /// <summary>
    /// Similarity threshold (0.0-1.0) for similarity alerts. Default 0.7.
    /// </summary>
    public decimal? SimilarityThreshold { get; set; }

    /// <summary>
    /// For SimilarToFavorites (type 21) alerts: alert on boats similar to ANY favorite.
    /// </summary>
    public bool WatchFavoriteSimilar { get; set; } = false;

    /// <summary>
    /// For NewInCluster (type 22) alerts: the semantic cluster ID to watch.
    /// </summary>
    public int? WatchedClusterId { get; set; }

    /// <summary>
    /// For MarketTrend (type 30) alerts: the market segment ID to watch.
    /// </summary>
    public int? WatchedMarketSegmentId { get; set; }

    /// <summary>
    /// Market growth threshold percentage for trend alerts.
    /// </summary>
    public decimal? MarketGrowthThreshold { get; set; }
}

/// <summary>
/// Enumeration of alert trigger types for price monitoring.
/// NOTE: This enum was previously named "AlertType" which caused naming conflicts with DTOs.Alerts.AlertType.
/// For new code, prefer using this explicitly named enum.
/// </summary>
public enum PriceAlertTriggerType
{
    /// <summary>
    /// Alert triggers when price decreases.
    /// </summary>
    PriceReduction = 0,

    /// <summary>
    /// Alert triggers when price increases.
    /// </summary>
    PriceIncrease = 1,

    /// <summary>
    /// Alert triggers when price reaches the target value.
    /// </summary>
    TargetPriceReached = 2,

    /// <summary>
    /// Alert triggers when price changes by a specified percentage.
    /// </summary>
    PercentageChange = 3
}

