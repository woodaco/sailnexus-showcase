namespace SailNexus.DTOs.Notifications;

public class UpdateNotificationPreferencesRequest
{
    public bool? EmailEnabled { get; set; }
    public bool? PushEnabled { get; set; }
    public bool? SmsEnabled { get; set; }
    public NotificationFrequency? Frequency { get; set; }
    public List<NotificationType>? EnabledTypes { get; set; }
    public Dictionary<string, bool>? ChannelPreferences { get; set; }
    public bool? PriceAlertsEnabled { get; set; }
    public bool? NewListingsEnabled { get; set; }
    public bool? MarketTrendsEnabled { get; set; }
    public bool? MaintenanceAlertsEnabled { get; set; }
    public bool? PromotionalEmailsEnabled { get; set; }

    /// <summary>
    /// When true, every newly-favorited boat listing automatically gets a
    /// FavoritePriceDrop watch alert created alongside it. Replaces the old
    /// localStorage-only theater toggle on /app/favorites.
    /// </summary>
    public bool? AutoWatchFavorites { get; set; }

    /// <summary>
    /// When true, favoriting a boat MODEL (design) automatically creates a
    /// NewListingForFavoritedModel alert so the user is notified whenever a
    /// new listing of that model hits the market.
    /// </summary>
    public bool? AutoAlertFavoriteModels { get; set; }

    public string? PriceAlertFrequency { get; set; }
    public string? MarketDigestFrequency { get; set; }

    /// <summary>
    /// Top-level email digest frequency that applies across ALL alert kinds.
    /// Accepted values (case-insensitive): "immediate" | "daily" | "weekly".
    /// When set, the email channel <see cref="SailNexus.Models.Notifications.DigestFrequency"/>
    /// is written to the global block AND to every per-kind override in
    /// <c>PerKindJson</c>, so the user's choice applies uniformly regardless
    /// of any prior per-kind email digest tweaks.
    /// </summary>
    public string? EmailDigestFrequency { get; set; }
    public TimeSpan? QuietHoursStart { get; set; }
    public TimeSpan? QuietHoursEnd { get; set; }
    public string? TimeZone { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public bool? PhoneNumberVerified { get; set; }
}