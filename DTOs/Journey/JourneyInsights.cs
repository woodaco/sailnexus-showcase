namespace SailNexus.DTOs.Journey;

/// <summary>
/// Aggregate stats + narrative bullets for the voyage Insights view.
/// Computed server-side from the collected events — deterministic, not LLM-generated.
/// </summary>
public class JourneyInsights
{
    public int TotalEvents { get; set; }
    public double TotalNauticalMiles { get; set; }
    public int PortsVisited { get; set; }
    public int DaysAtSea { get; set; }

    /// <summary>Day-of-week label where the user is most active ("Wednesday"), or null.</summary>
    public string? ActiveDayOfWeek { get; set; }

    /// <summary>Three-hour block where activity is highest ("17:00–20:00"), or null.</summary>
    public string? ActiveHourBlock { get; set; }

    /// <summary>Category name → total event count, for the breakdown chart.</summary>
    public Dictionary<string, int> CategoryCounts { get; set; } = new();

    /// <summary>Short templated narrative strings shown on the Insights view.</summary>
    public List<string> NarrativeLines { get; set; } = new();

    /// <summary>
    /// A single prose paragraph that reads like a captain's log summary of
    /// the voyage so far. Templated (no LLM), deterministic. Intended to
    /// anchor the Insights view with a story beat before the bullet list.
    /// </summary>
    public string? StoryParagraph { get; set; }
}
