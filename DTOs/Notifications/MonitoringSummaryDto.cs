namespace SailNexus.DTOs.Notifications;

public class MonitoringSummaryDto
{
    public int WatchedBoats { get; set; }
    public int SavedSearches { get; set; }
    public int SmartDiscoveries { get; set; }
    public int MatchesThisWeek { get; set; }
    public TierLimitsDto TierLimits { get; set; } = new();
}

public class TierLimitsDto
{
    /// <summary>
    /// Maximum watched boats allowed. Null means unlimited (Pro/Enterprise).
    /// </summary>
    public int? MaxWatchedBoats { get; set; }

    /// <summary>
    /// Maximum saved searches allowed. Null means unlimited (Pro/Enterprise).
    /// </summary>
    public int? MaxSavedSearches { get; set; }

    public bool SmartDiscoveriesEnabled { get; set; }
}
