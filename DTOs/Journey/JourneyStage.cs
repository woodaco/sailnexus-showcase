namespace SailNexus.DTOs.Journey;

/// <summary>
/// Stage membership for the voyage. One entry per stage, with the user's
/// current stage flagged as active.
/// </summary>
public class JourneyStage
{
    public JourneyStageCode Code { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public bool IsReached { get; set; }

    /// <summary>
    /// UTC timestamp the user first entered this stage, or <c>null</c> if not yet reached.
    /// </summary>
    public DateTime? EnteredAt { get; set; }

    /// <summary>
    /// Rough progress within the stage, 0..1. Only meaningful for the active stage.
    /// </summary>
    public double ProgressWithin { get; set; }
}
