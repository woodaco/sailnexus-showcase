namespace SailNexus.DTOs.Journey;

/// <summary>
/// Top-level response for <c>GET /api/journey/summary</c>. Bundles everything
/// the frontend needs to bootstrap the Voyage tab in a single round-trip.
/// </summary>
public class JourneySummary
{
    public List<JourneyEvent> Events { get; set; } = new();
    public List<JourneyThread> Threads { get; set; } = new();
    public List<JourneyMilestone> Milestones { get; set; } = new();
    public List<JourneyStage> Stages { get; set; } = new();
    public JourneyInsights Insights { get; set; } = new();
    public JourneyStageCode CurrentStage { get; set; } = JourneyStageCode.Dreaming;

    /// <summary>
    /// Progress toward the next stage. Null when the user has already reached
    /// <see cref="JourneyStageCode.MadePort"/>.
    /// </summary>
    public JourneyStageGateProgress? StageGate { get; set; }

    /// <summary>
    /// Narrative callouts detected by the insights calculator. Rendered inline
    /// on the event ribbon and alongside clusters on the Story view.
    /// </summary>
    public List<JourneyCallout> Callouts { get; set; } = new();
}
