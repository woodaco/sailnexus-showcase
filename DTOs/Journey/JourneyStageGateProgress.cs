namespace SailNexus.DTOs.Journey;

/// <summary>
/// Describes what the user needs to do to advance from their current voyage stage
/// to the next one. Populated by <see cref="Managers.Concrete.Journey.JourneyStageCalculator"/>
/// and surfaced on the voyage page's stage-and-next-step strip so users see
/// concrete progress toward the next stage instead of an opaque label.
/// </summary>
public class JourneyStageGateProgress
{
    /// <summary>The stage the user is currently in.</summary>
    public JourneyStageCode FromStage { get; set; }

    /// <summary>The stage the user will advance to when the gate is met.</summary>
    public JourneyStageCode ToStage { get; set; }

    /// <summary>Short name of the destination stage — useful for microcopy.</summary>
    public string ToStageName { get; set; } = string.Empty;

    /// <summary>Human label of the gating action (e.g. "View 5 boats").</summary>
    public string GateLabel { get; set; } = string.Empty;

    /// <summary>How many of the gate requirement the user has completed so far.</summary>
    public int Current { get; set; }

    /// <summary>Total required to cross the gate. Zero means no meaningful count.</summary>
    public int Target { get; set; }

    /// <summary>Evidence line the user sees under the stage chip: "You've viewed 3 boats."</summary>
    public string? WhyCurrent { get; set; }

    /// <summary>Optional CTA route to help the user complete the gate.</summary>
    public string? ActionUrl { get; set; }

    /// <summary>Optional CTA label.</summary>
    public string? ActionLabel { get; set; }
}
