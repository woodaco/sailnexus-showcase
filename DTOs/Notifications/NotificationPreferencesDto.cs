namespace SailNexus.DTOs.Notifications;

public class NotificationPreferencesDto
{
    public string? UserId { get; set; }
    public bool PriceAlerts { get; set; } = true;
    public bool NewListings { get; set; } = true;
    public bool MarketUpdates { get; set; } = false;
    public bool WeeklyDigest { get; set; } = true;
    public bool EmailEnabled { get; set; } = true;
    public bool PushEnabled { get; set; } = true;
    public bool SmsEnabled { get; set; } = false;
    public bool InAppEnabled { get; set; } = true;
    public string? EmailFrequency { get; set; } = "immediate";
    public string? PushFrequency { get; set; } = "immediate";

    /// <summary>
    /// Top-level email digest cadence that applies uniformly across every
    /// alert kind ("immediate" | "daily" | "weekly"). Sourced from the
    /// global <see cref="SailNexus.Models.Alerts.Criteria.EmailChannelBlock.DigestMode"/>.
    /// Null when no global default has been set yet.
    /// </summary>
    public string? EmailDigestFrequency { get; set; }
    public TimeSpan? QuietHoursStart { get; set; }
    public TimeSpan? QuietHoursEnd { get; set; }
    public string? TimeZone { get; set; }
    public decimal? PriceAlertThreshold { get; set; }
    public bool NewListingAlerts { get; set; } = true;
    public bool SystemAlerts { get; set; } = true;
    public bool MarketingEmails { get; set; } = false;

    /// <summary>
    /// When true, every newly-favorited boat listing automatically gets a
    /// FavoritePriceDrop watch alert created alongside it. Default ON so
    /// casual shoppers get value with one click instead of two.
    /// </summary>
    public bool AutoWatchFavorites { get; set; } = true;

    /// <summary>
    /// When true, favoriting a boat model automatically creates a
    /// NewListingForFavoritedModel alert.
    /// </summary>
    public bool AutoAlertFavoriteModels { get; set; } = true;

    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
}