namespace SailNexus.Services.Users;
public interface ISubscriptionEnforcementService
{
    /// <summary>
    /// Check if the user can create a new price alert based on their subscription limits.
    /// Admins always return allowed.
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>Enforcement result with allowed status and limit details</returns>
    Task<EnforcementResult> CanCreateAlertAsync(int userId);

    /// <summary>
    /// Check if the user can add a new favorite based on their subscription limits.
    /// Admins always return allowed.
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>Enforcement result with allowed status and limit details</returns>
    Task<EnforcementResult> CanAddFavoriteAsync(int userId);

    /// <summary>
    /// Check if the user can create a new scraper based on their subscription limits.
    /// ENTERPRISE ONLY: Only Enterprise users can create scrapers.
    /// Admins always return allowed.
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>Enforcement result with allowed status and limit details</returns>
    Task<EnforcementResult> CanCreateScraperAsync(int userId);

    /// <summary>
    /// Check if the user can save a search based on their subscription limits.
    /// Free users cannot save searches (Basic+ feature).
    /// Admins always return allowed.
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>Enforcement result with allowed status and limit details</returns>
    Task<EnforcementResult> CanSaveSearchAsync(int userId);

    /// <summary>
    /// Check if a user has admin privileges (Admin or SuperAdmin role).
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>True if user is an admin</returns>
    Task<bool> IsAdminAsync(int userId);

    /// <summary>
    /// Get the subscription limits for a user.
    /// </summary>
    /// <param name="userId">The user's internal ID</param>
    /// <returns>Current subscription limits</returns>
    Task<SubscriptionLimits> GetLimitsAsync(int userId);

    // FEATURE FLAGS - Pro+ Features

    /// <summary>
    /// Check if user can use AI features (recommendations, similar boats, market intelligence, etc.).
    /// PRO+ FEATURE.
    /// </summary>
    Task<bool> CanUseAIFeaturesAsync(int userId);

    /// <summary>
    /// Check if user can receive SMS notifications.
    /// PRO+ FEATURE.
    /// </summary>
    Task<bool> CanUseSMSAsync(int userId);

    /// <summary>
    /// Check if user can export to CSV format.
    /// BASIC+ FEATURE.
    /// </summary>
    Task<bool> CanExportCSVAsync(int userId);

    /// <summary>
    /// Check if user can export to Excel/PDF formats.
    /// PRO+ FEATURE.
    /// </summary>
    Task<bool> CanExportExcelPdfAsync(int userId);

    /// <summary>
    /// Check if user can create custom scrapers.
    /// ENTERPRISE ONLY.
    /// </summary>
    Task<bool> CanCreateScrapersAsync(int userId);

    /// <summary>
    /// Check if user can access API.
    /// ENTERPRISE ONLY.
    /// </summary>
    Task<bool> CanAccessAPIAsync(int userId);
    Task<PlanFeatures> GetPlanFeaturesAsync(int userId);
}

/// <summary>
/// Result of an enforcement check.
/// </summary>
public class EnforcementResult
{
    /// <summary>Whether the operation is allowed.</summary>
    public bool Allowed { get; set; }

    /// <summary>Current usage count for this feature.</summary>
    public int CurrentUsage { get; set; }

    /// <summary>Maximum limit for this feature (-1 for unlimited).</summary>
    public int Limit { get; set; }

    /// <summary>The feature being checked (e.g., "alerts", "favorites", "ai_features").</summary>
    public string Feature { get; set; } = string.Empty;

    /// <summary>Suggested plan to upgrade to if limit reached.</summary>
    public string? SuggestedPlan { get; set; }

    /// <summary>Display name of the suggested plan.</summary>
    public string? SuggestedPlanName { get; set; }

    /// <summary>User-friendly message explaining the result.</summary>
    public string? Message { get; set; }

    /// <summary>
    /// Creates an allowed result.
    /// </summary>
    public static EnforcementResult Allow(string feature, int currentUsage, int limit)
    {
        return new EnforcementResult
        {
            Allowed = true,
            Feature = feature,
            CurrentUsage = currentUsage,
            Limit = limit
        };
    }

    /// <summary>
    /// Creates a denied result with upgrade suggestion.
    /// </summary>
    public static EnforcementResult Deny(string feature, int currentUsage, int limit, string suggestedPlan, string suggestedPlanName)
    {
        return new EnforcementResult
        {
            Allowed = false,
            Feature = feature,
            CurrentUsage = currentUsage,
            Limit = limit,
            SuggestedPlan = suggestedPlan,
            SuggestedPlanName = suggestedPlanName,
            Message = $"You've reached your {feature} limit ({currentUsage}/{limit}). Upgrade to {suggestedPlanName} for more."
        };
    }

    /// <summary>
    /// Creates a denied result for a feature flag (no numeric limit).
    /// </summary>
    public static EnforcementResult DenyFeature(string feature, string suggestedPlan, string suggestedPlanName)
    {
        return new EnforcementResult
        {
            Allowed = false,
            Feature = feature,
            CurrentUsage = 0,
            Limit = 0,
            SuggestedPlan = suggestedPlan,
            SuggestedPlanName = suggestedPlanName,
            Message = $"This feature requires {suggestedPlanName}. Upgrade to unlock {feature}."
        };
    }
}

/// <summary>
/// Feature-based plan configuration.
/// </summary>
public class PlanFeatures
{
    // Numeric limits
    public int MaxFavorites { get; set; }
    public int MaxAlerts { get; set; }
    public int MaxSavedSearches { get; set; }

    // Feature flags
    public bool CanUseAI { get; set; }
    public bool CanUseSMS { get; set; }
    public bool CanExportCSV { get; set; }
    public bool CanExportExcelPdf { get; set; }
    public bool CanCreateScrapers { get; set; }
    public bool CanAccessAPI { get; set; }

    // Plan info
    public string PlanId { get; set; } = "free";
    public string PlanName { get; set; } = "Free";
}

/// <summary>
/// Current subscription limits for a user.
/// </summary>
public class SubscriptionLimits
{
    /// <summary>Current plan ID.</summary>
    public string PlanId { get; set; } = "free";

    /// <summary>Current plan name.</summary>
    public string PlanName { get; set; } = "Free";

    /// <summary>Whether user is an admin (bypasses all limits).</summary>
    public bool IsAdmin { get; set; }

    /// <summary>Maximum alerts allowed (-1 for unlimited).</summary>
    public int MaxAlerts { get; set; } = 1;

    /// <summary>Maximum favorites allowed (-1 for unlimited).</summary>
    public int MaxFavorites { get; set; } = 5;

    /// <summary>Maximum scrapers allowed (-1 for unlimited, 0 for none).</summary>
    public int MaxScrapers { get; set; } = 0;

    /// <summary>Maximum saved searches allowed (-1 for unlimited, 0 for none).</summary>
    public int MaxSavedSearches { get; set; } = 0;

    /// <summary>Current alerts count.</summary>
    public int CurrentAlerts { get; set; }

    /// <summary>Current favorites count.</summary>
    public int CurrentFavorites { get; set; }

    /// <summary>Current scrapers count.</summary>
    public int CurrentScrapers { get; set; }

    /// <summary>Current saved searches count.</summary>
    public int CurrentSavedSearches { get; set; }

    // Feature flags for frontend display
    public bool CanUseAI { get; set; }
    public bool CanUseSMS { get; set; }
    public bool CanExportCSV { get; set; }
    public bool CanExportExcelPdf { get; set; }
    public bool CanCreateScrapers { get; set; }
    public bool CanAccessAPI { get; set; }
}
