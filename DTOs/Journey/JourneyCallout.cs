namespace SailNexus.DTOs.Journey;

/// <summary>
/// A narrative annotation attached to a specific point on the voyage timeline.
/// Turns a dry event list into a story the user recognises — cluster bursts of
/// activity, long gaps, behavioural pivots, and stage-entry ceremonies all
/// surface as callouts.
/// </summary>
public class JourneyCallout
{
    public JourneyCalloutKind Kind { get; set; }

    /// <summary>UTC timestamp the callout anchors to (midpoint of a cluster, entry of a gap, etc.).</summary>
    public DateTime Timestamp { get; set; }

    /// <summary>Optional stable ids of the events the callout spans.</summary>
    public List<string> EventIds { get; set; } = new();

    /// <summary>Short headline rendered on the ribbon chip.</summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>Optional body for the expanded / Story view rendering.</summary>
    public string? Body { get; set; }

    /// <summary>Lucide icon name for the chip.</summary>
    public string Icon { get; set; } = "Sparkles";

    /// <summary>Tailwind-friendly accent color (matches the Journey palette family).</summary>
    public string Accent { get; set; } = "ocean-400";
}

public enum JourneyCalloutKind
{
    /// <summary>Burst of related events in a short window ("You viewed 17 boats in 3 days").</summary>
    Cluster = 0,

    /// <summary>A long quiet stretch between events.</summary>
    Gap = 1,

    /// <summary>Detected behavioural pivot (e.g., shifted from monohull to catamaran).</summary>
    Pivot = 2,

    /// <summary>A first-time ritual ("First weekend visiting boats in person").</summary>
    Ritual = 3,

    /// <summary>User advanced into a new voyage stage.</summary>
    StageEnter = 4,

    /// <summary>A milestone commendation was unlocked.</summary>
    Milestone = 5,
}
