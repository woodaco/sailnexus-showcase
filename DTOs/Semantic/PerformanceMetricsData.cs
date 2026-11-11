namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Performance metrics data for learning
/// </summary>
public class PerformanceMetricsData
{
    /// <summary>
    /// Baseline performance before learning
    /// </summary>
    public Dictionary<string, decimal> BaselineMetrics { get; set; } = new();

    /// <summary>
    /// Performance after learning adaptation
    /// </summary>
    public Dictionary<string, decimal> PostLearningMetrics { get; set; } = new();

    /// <summary>
    /// Performance improvement deltas
    /// </summary>
    public Dictionary<string, decimal> ImprovementDeltas { get; set; } = new();

    /// <summary>
    /// Performance trends over time
    /// </summary>
    public List<PerformanceDataPoint> PerformanceTrends { get; set; } = new();

    /// <summary>
    /// Statistical significance of improvements
    /// </summary>
    public decimal StatisticalSignificance { get; set; }

    /// <summary>
    /// Confidence intervals for metrics
    /// </summary>
    public Dictionary<string, ConfidenceInterval> ConfidenceIntervals { get; set; } = new();
}