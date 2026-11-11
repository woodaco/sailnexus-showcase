namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Outcome data from learning process
/// </summary>
public class OutcomeData
{
    /// <summary>
    /// Overall learning success indicator
    /// </summary>
    public bool LearningSuccessful { get; set; }

    /// <summary>
    /// Primary outcome achieved
    /// </summary>
    public string PrimaryOutcome { get; set; } = "";

    /// <summary>
    /// Secondary outcomes achieved
    /// </summary>
    public List<string> SecondaryOutcomes { get; set; } = new();

    /// <summary>
    /// Performance improvement metrics
    /// </summary>
    public Dictionary<string, decimal> ImprovementMetrics { get; set; } = new();

    /// <summary>
    /// Learning objectives met
    /// </summary>
    public List<string> ObjectivesMet { get; set; } = new();

    /// <summary>
    /// Learning objectives missed
    /// </summary>
    public List<string> ObjectivesMissed { get; set; } = new();

    /// <summary>
    /// Unexpected outcomes discovered
    /// </summary>
    public List<string> UnexpectedOutcomes { get; set; } = new();

    /// <summary>
    /// Outcome quality assessment
    /// </summary>
    public OutcomeQuality Quality { get; set; } = new();
}