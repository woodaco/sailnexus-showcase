namespace SailNexus.DTOs.Boats;

public class NegotiationStrategy
{
    public decimal TargetPrice { get; set; }

    public NegotiationApproachDetail Strategy { get; set; } = new();

    public NegotiationLeveragePoints LeveragePoints { get; set; } = new();

    public NegotiationTacticsDetail Tactics { get; set; } = new();

    public NegotiationPreparationPlan Preparation { get; set; } = new();

    public NegotiationRiskMitigation RiskMitigation { get; set; } = new();

    public NegotiationExpectedOutcome ExpectedOutcome { get; set; } = new();

    public List<NegotiationPhaseDetail> PhaseStrategy { get; set; } = new();

    public List<NegotiationContingencyPlan> ContingencyPlans { get; set; } = new();

    public CommunicationStrategy CommunicationStrategy { get; set; } = new();

    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// True when the result is a fallback/estimate because the LLM analysis failed.
    /// Callers and UI should treat these values as unreliable.
    /// </summary>
    public bool IsEstimated { get; set; }

    // Flat projections of nested fields for the NegotiationTipsCard UI
    public List<string> KeyPoints => Tactics.KeyTalkingPoints.Select(tp => tp.Point).ToList();
    public decimal Confidence => ExpectedOutcome.SuccessProbability / 100m;
    public decimal WalkAwayPrice => Strategy.WalkAwayPrice;
}