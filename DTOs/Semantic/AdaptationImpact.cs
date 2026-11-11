namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Adaptation impact assessment
/// </summary>
public class AdaptationImpact
{
    /// <summary>
    /// Impact level (low, medium, high)
    /// </summary>
    public string ImpactLevel { get; set; } = "";

    /// <summary>
    /// Areas affected by this adaptation
    /// </summary>
    public List<string> AffectedAreas { get; set; } = new();

    /// <summary>
    /// Quantified performance metrics
    /// </summary>
    public Dictionary<string, decimal> PerformanceMetrics { get; set; } = new();

    /// <summary>
    /// Risk assessment for this adaptation
    /// </summary>
    public decimal RiskScore { get; set; }

    public List<string> PotentialSideEffects { get; set; } = new();

    /// <summary>
    /// Rollback strategy if needed
    /// </summary>
    public string RollbackStrategy { get; set; } = "";
}