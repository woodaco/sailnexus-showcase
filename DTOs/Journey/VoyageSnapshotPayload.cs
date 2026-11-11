namespace SailNexus.DTOs.Journey;

/// <summary>
/// The JSON payload stored inside <see cref="Models.Journey.VoyageSnapshot.PayloadJson"/>
/// and returned from the public snapshot endpoint. Deliberately anonymized —
/// no email, no phone, no raw user inputs.
/// </summary>
public class VoyageSnapshotPayload
{
    /// <summary>
    /// Payload schema version. Bumped whenever the payload shape evolves in
    /// a non-additive way (e.g. a renamed field). Consumers that don't
    /// recognize a higher version should fall back to "show what they can,
    /// don't crash". Always non-zero on payloads written by the current
    /// server; defaults to 0 on legacy rows persisted before W8-12 so
    /// deserializers can tell them apart.
    /// </summary>
    public int SchemaVersion { get; set; } = 1;

    public string? DisplayName { get; set; }
    public DateTime PublishedAt { get; set; }
    public DateTime? VoyageStartedAt { get; set; }
    public JourneyStageCode CurrentStage { get; set; }
    public string CurrentStageName { get; set; } = string.Empty;

    public int TotalEvents { get; set; }
    public int PortsVisited { get; set; }
    public double TotalNauticalMiles { get; set; }
    public int DaysAtSea { get; set; }
    public int VoyageDayCount { get; set; }

    public string? StoryParagraph { get; set; }

    /// <summary>Public-safe event summaries — title/category/timestamp/location only.</summary>
    public List<VoyageSnapshotEvent> SignificantEvents { get; set; } = new();

    /// <summary>Top boats the user's engaged with (make/model/year/length; no PII).</summary>
    public List<VoyageSnapshotBoat> TopBoats { get; set; } = new();

    public List<JourneyStage> Stages { get; set; } = new();
    public List<JourneyMilestone> Milestones { get; set; } = new();
    public List<JourneyCallout> Callouts { get; set; } = new();
}

public class VoyageSnapshotEvent
{
    public string Id { get; set; } = string.Empty;
    public JourneyEventType Type { get; set; }
    public JourneyEventCategory Category { get; set; }
    public DateTime Timestamp { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public string? LocationDisplayName { get; set; }
    public string? BoatTitle { get; set; }
    public string Icon { get; set; } = "Circle";
    public string GradientFrom { get; set; } = "ocean-400";
    public string GradientTo { get; set; } = "aqua-400";
}

public class VoyageSnapshotBoat
{
    public string? Title { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
    public decimal? LengthFeet { get; set; }
    public int EventCount { get; set; }
    public string? LastInteraction { get; set; }
}

/// <summary>Response wrapper for the POST /api/journey/share endpoint.</summary>
public class VoyageShareResponse
{
    public string Token { get; set; } = string.Empty;
    public string PublicUrl { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
}
