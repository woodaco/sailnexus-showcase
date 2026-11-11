using System;

namespace SailNexus.Models.Notifications;

/// <summary>
/// Per-user notification preferences, canonical source of the 3-level
/// resolution hierarchy (global → per-Kind → per-subscription). Replaced the
/// legacy JSON-blob <c>NotificationPreferences</c> table (which wrapped
/// <c>NotificationPreferencesEntity</c> from the deleted NotificationService).
/// </summary>
public class NotificationPreferences
{
    public int Id { get; set; }

    /// <summary>
    /// Foreign key into <c>Users.Id</c>. 1:1 with User (unique index).
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// Global default <c>PreferenceBlock</c>. Applies to every subscription
    /// unless overridden by a per-Kind or per-subscription block.
    /// </summary>
    public string GlobalJson { get; set; } = "{}";

    /// <summary>
    /// Per-Kind override map. Shape:
    /// <c>{ "1": PreferenceBlock, "4": PreferenceBlock, ... }</c> keyed by
    /// <see cref="AlertSubscriptionKind"/> as string. Missing keys inherit
    /// from global.
    /// </summary>
    public string PerKindJson { get; set; } = "{}";

    /// <summary>
    /// Start of quiet hours in the user's local timezone. Null = no quiet
    /// hours configured.
    /// </summary>
    public TimeSpan? QuietHoursStart { get; set; }

    /// <summary>
    /// End of quiet hours in the user's local timezone.
    /// Midnight-spanning ranges (e.g., 22:00 → 07:00) are supported by the
    /// resolver.
    /// </summary>
    public TimeSpan? QuietHoursEnd { get; set; }

    /// <summary>
    /// How the resolver treats non-Urgent events inside quiet hours.
    /// </summary>
    public QuietHoursBehavior QuietHoursBehavior { get; set; } = QuietHoursBehavior.Suppress;

    /// <summary>
    /// IANA timezone identifier, e.g. <c>"America/New_York"</c>. Used to
    /// convert event timestamps for quiet hours and digest scheduling.
    /// </summary>
    public string TimeZone { get; set; } = "UTC";

    /// <summary>
    /// Cached email address from ASP.NET Identity. Avoids a cross-context
    /// join on every delivery. Updated via <c>PreferencesManager</c> when
    /// the user edits their identity email.
    /// </summary>
    public string? Email { get; set; }

    /// <summary>
    /// User phone number in E.164 format for SMS delivery. Null if not
    /// configured. The SMS adapter also requires opt-in + verification
    /// flags that live on the user-subscription / onboarding side.
    /// </summary>
    public string? PhoneE164 { get; set; }

    /// <summary>
    /// When true, favoriting a boat listing auto-creates a FavoritePriceDrop
    /// BoatWatch subscription so the user gets price-drop notifications without
    /// a second click. Read by <c>BoatListingFavoritesManager</c> on every
    /// favorite-add; toggled from the /app/favorites auto-watch switch.
    /// Default true preserves the historical always-on behavior.
    /// </summary>
    public bool AutoWatchFavorites { get; set; } = true;

    /// <summary>
    /// When true, favoriting a boat MODEL auto-creates a
    /// NewListingForFavoritedModel alert so the user is notified whenever a new
    /// listing of that model hits the market. Read by
    /// <c>BoatModelFavoritesManager</c> on every model-favorite-add.
    /// </summary>
    public bool AutoAlertFavoriteModels { get; set; } = true;

    public DateTime UpdatedAt { get; set; }
}
