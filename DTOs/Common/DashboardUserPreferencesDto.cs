namespace SailNexus.DTOs.Common;

/// <summary>
/// The full /app/settings preferences payload. Read and written symmetrically by
/// <c>SettingsPreferencesController</c> (GET/PUT <c>/api/dashboard/preferences/settings</c>).
/// Mirrors the shape the SvelteKit settings page already produces. Persisted via the
/// <c>UserPreferences.SettingsJson</c> blob, with display/notification/search fields that have
/// dedicated columns (currency, theme, timezone, email/push, autoSave) kept in sync so other
/// subsystems read consistent values.
/// </summary>
public class DashboardUserPreferencesDto
{
    public SettingsDisplayDto DisplaySettings { get; set; } = new();
    public SettingsNotificationsDto Notifications { get; set; } = new();
    public SettingsSearchDefaultsDto SearchDefaults { get; set; } = new();
    public SettingsPrivacyDto Privacy { get; set; } = new();
    public SettingsDashboardLayoutDto DashboardLayout { get; set; } = new();
}

public class SettingsDisplayDto
{
    public string Currency { get; set; } = "USD";
    /// <summary>"metric" | "imperial".</summary>
    public string MeasurementUnit { get; set; } = "imperial";
    public string DateFormat { get; set; } = "MM/DD/YYYY";
    public string Timezone { get; set; } = "UTC";
    /// <summary>"light" | "dark" | "system".</summary>
    public string Theme { get; set; } = "light";
    public decimal DefaultSearchRadius { get; set; } = 100;
    public bool ShowPriceHistory { get; set; } = true;
}

public class SettingsNotificationsDto
{
    public bool EmailEnabled { get; set; } = true;
    public bool PushEnabled { get; set; }
    public bool PriceAlertNotifications { get; set; } = true;
    public bool NewListingNotifications { get; set; } = true;
    public bool SavedSearchNotifications { get; set; } = true;
    public bool MarketUpdateNotifications { get; set; }
    public bool WeeklyDigest { get; set; } = true;
    /// <summary>"realtime" | "daily" | "weekly".</summary>
    public string Frequency { get; set; } = "realtime";
}

public class SettingsSearchDefaultsDto
{
    public string DefaultSortBy { get; set; } = "date_desc";
    public int DefaultPageSize { get; set; } = 20;
    public string DefaultViewMode { get; set; } = "grid";
    public bool RememberLastSearch { get; set; }
}

public class SettingsPrivacyDto
{
    public bool ShowProfile { get; set; } = true;
    public bool ShareSearchHistory { get; set; }
    public bool AllowAnalytics { get; set; } = true;
    public bool MarketingEmails { get; set; }
}

public class SettingsDashboardLayoutDto
{
    public bool ShowFavorites { get; set; } = true;
    public bool ShowSavedSearches { get; set; } = true;
    public bool ShowPriceAlerts { get; set; } = true;
    public bool ShowRecommendations { get; set; } = true;
    public bool ShowMarketSnapshot { get; set; }
    public List<string> WidgetOrder { get; set; } = new();
}
