namespace SailNexus.DTOs.Semantic;

public class RulePerformanceMetrics
{
    /// <summary>
    /// Number of times rule was applied
    /// </summary>
    public int ApplicationCount { get; set; }

    /// <summary>
    /// Success rate percentage
    /// </summary>
    public decimal SuccessRate { get; set; }

    public decimal AverageExecutionTimeMs { get; set; }

    /// <summary>
    /// Error rate percentage
    /// </summary>
    public decimal ErrorRate { get; set; }

    /// <summary>
    /// Quality score for rule outputs
    /// </summary>
    public decimal QualityScore { get; set; }

    /// <summary>
    /// Performance trend over time
    /// </summary>
    public string PerformanceTrend { get; set; } = "";
}