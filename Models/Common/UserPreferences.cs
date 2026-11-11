using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using SailNexus.Infrastructure;

namespace SailNexus.Models.Common;

public class UserPreferences
{
    public int Id { get; set; }

    /// <summary>
    /// References User.Id in the main database context
    /// </summary>
    [Required]
    public int UserId { get; set; }

    public decimal? PreferredMinPrice { get; set; }
    public decimal? PreferredMaxPrice { get; set; }
    public int? PreferredMinLength { get; set; }
    public int? PreferredMaxLength { get; set; }

    public string? PreferredMakesJson { get; set; }
    public string? PreferredLocationsJson { get; set; }
    public string? RequiredFeaturesJson { get; set; }
    public string? AvoidFeaturesJson { get; set; }
    public string? PreferredBoatTypesJson { get; set; }
    public string? FeatureWeightsJson { get; set; }
    public string? PreferredEquipmentJson { get; set; }

    [MaxLength(100)]
    public string IntendedUse { get; set; } = "";

    public int ExperienceLevel { get; set; }
    public decimal RiskTolerance { get; set; } // 0-10
    public bool PrefersNewBoats { get; set; }
    public bool PrefersProjectBoats { get; set; }
    public decimal MaxTravelDistance { get; set; }

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;

    // Additional properties required by controllers
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public string? PreferredPriceRange { get; set; }
    public string? PreferredLengthRange { get; set; }
    public string? PreferredYearRange { get; set; }
    public decimal? MaxBudget { get; set; }
    public bool BluewaterCruising { get; set; } = false;

    // Notification preferences
    public bool EmailNotifications { get; set; } = true;
    public bool SmsNotifications { get; set; } = false;
    public bool PushNotifications { get; set; } = true;

    // UI preferences
    public bool AutoSaveSearches { get; set; } = true;
    public bool ShowAdvancedFilters { get; set; } = false;
    public decimal DefaultSearchRadius { get; set; } = 100;

    // Localization preferences
    [MaxLength(10)]
    public string PreferredCurrency { get; set; } = "USD";

    [MaxLength(10)]
    public string PreferredLanguage { get; set; } = "en";

    [MaxLength(100)]
    public string TimeZone { get; set; } = "UTC";

    [MaxLength(20)]
    public string Theme { get; set; } = "light";

    /// <summary>
    /// Full JSON snapshot of the user's /app/settings preferences (display, notification
    /// categories, search defaults, dashboard layout). The individually-typed columns above
    /// (PreferredCurrency, Theme, TimeZone, EmailNotifications, PushNotifications,
    /// AutoSaveSearches) are kept in sync so other subsystems read consistent values; this
    /// blob carries the UI-only extras (measurement unit, date format, page size, sort/view,
    /// widget layout) without a column per field. Round-tripped by SettingsPreferencesController.
    /// </summary>
    public string? SettingsJson { get; set; }

    // Getters tolerate malformed or mistyped JSON — bad rows (e.g. legacy
    // feature-weight values that got written as strings instead of
    // decimals) would otherwise throw FormatException/JsonException every
    // time a user's preferences got materialized, polluting logs and
    // breaking recommendation serialization. Fall back to an empty
    // collection and leave the raw JSON untouched so it can still be
    // inspected. Shared helper lives in Infrastructure/SafeJson.cs.

    [NotMapped]
    public List<string> PreferredMakes
    {
        get => SafeJson.TryDeserializeOr(PreferredMakesJson, new List<string>());
        set => PreferredMakesJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> PreferredLocations
    {
        get => SafeJson.TryDeserializeOr(PreferredLocationsJson, new List<string>());
        set => PreferredLocationsJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> RequiredFeatures
    {
        get => SafeJson.TryDeserializeOr(RequiredFeaturesJson, new List<string>());
        set => RequiredFeaturesJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> AvoidFeatures
    {
        get => SafeJson.TryDeserializeOr(AvoidFeaturesJson, new List<string>());
        set => AvoidFeaturesJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> PreferredBoatTypes
    {
        get => SafeJson.TryDeserializeOr(PreferredBoatTypesJson, new List<string>());
        set => PreferredBoatTypesJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public Dictionary<string, decimal> FeatureWeights
    {
        get => SafeJson.TryDeserializeOr(FeatureWeightsJson, new Dictionary<string, decimal>());
        set => FeatureWeightsJson = SafeJson.Serialize(value);
    }

    [NotMapped]
    public List<string> PreferredEquipment
    {
        get => SafeJson.TryDeserializeOr(PreferredEquipmentJson, new List<string>());
        set => PreferredEquipmentJson = SafeJson.Serialize(value);
    }

    // Navigation properties
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }
}
