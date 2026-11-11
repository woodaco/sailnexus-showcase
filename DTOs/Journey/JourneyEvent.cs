namespace SailNexus.DTOs.Journey;

/// <summary>
/// Canonical shape for a single entry on the user's voyage timeline.
/// One <see cref="JourneyEvent"/> is produced per source-entity row by a collector.
/// </summary>
public class JourneyEvent
{
    /// <summary>
    /// Stable composite identifier: <c>"{sourceEntity}:{primaryKey}"</c>. Used by
    /// the frontend for list keying and by the store for live-event dedupe.
    /// </summary>
    public string Id { get; set; } = string.Empty;

    public JourneyEventType Type { get; set; }

    public JourneyEventCategory Category { get; set; }

    /// <summary>UTC timestamp. Primary sort key across the entire feed.</summary>
    public DateTime Timestamp { get; set; }

    /// <summary>Themed, user-facing title (e.g. "Dropped Anchor on Hunter 36").</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Secondary line (e.g. "Asking $89,500 · Annapolis, MD").</summary>
    public string? Subtitle { get; set; }

    /// <summary>Longer narrative used in the logbook detail view.</summary>
    public string? Description { get; set; }

    public JourneyEventLocation? Location { get; set; }

    public JourneyBoatContext? Boat { get; set; }

    public JourneySearchContext? Search { get; set; }

    /// <summary>
    /// Identifier grouping this event into a story arc (boat thread or saved-search
    /// thread). Null for system/stand-alone events. Format:
    /// <c>boat:{BoatListingId}</c> or <c>search:{SavedSearchId}</c>.
    /// </summary>
    public string? ThreadKey { get; set; }

    /// <summary>
    /// The buyer stage the user was in at the moment this event occurred. Populated
    /// by the stage calculator in a second pass after events are collected.
    /// </summary>
    public JourneyStageCode? StageAtEvent { get; set; }

    /// <summary>
    /// Free-form extra data (price drop amount, match score, rating, etc.).
    /// Keys are documented per event type in <see cref="JourneyEventMetadataKeys"/>.
    /// </summary>
    public Dictionary<string, object?> Metadata { get; set; } = new();

    /// <summary>Lucide icon name to render on the card and waypoint.</summary>
    public string Icon { get; set; } = "Circle";

    /// <summary>Tailwind-friendly gradient start color (e.g. "ocean-400").</summary>
    public string GradientFrom { get; set; } = "ocean-400";

    /// <summary>Tailwind-friendly gradient end color.</summary>
    public string GradientTo { get; set; } = "aqua-400";

    /// <summary>Deep link to navigate when the card or waypoint is clicked.</summary>
    public string? ActionUrl { get; set; }

    public bool IsMilestone { get; set; }

    public string? MilestoneCode { get; set; }
}

/// <summary>
/// Well-known keys used inside <see cref="JourneyEvent.Metadata"/>. Kept here as
/// constants so the frontend type file can mirror them without drift.
/// </summary>
public static class JourneyEventMetadataKeys
{
    public const string PriceDropAmount = "priceDropAmount";
    public const string PriceDropPercentage = "priceDropPercentage";
    public const string MatchScore = "matchScore";
    public const string MatchingBoatCount = "matchingBoatCount";
    public const string Rating = "rating";
    public const string SearchQuery = "searchQuery";
    public const string ResultCount = "resultCount";
    public const string ViewCount = "viewCount";
    public const string SmartAlertType = "smartAlertType";
    public const string TriggerReason = "triggerReason";
    public const string Status = "status";
    public const string Amount = "amount";
    public const string Currency = "currency";
    public const string DurationSeconds = "durationSeconds";
    public const string DistanceMiles = "distanceMiles";
    public const string TransportMethod = "transportMethod";
}
