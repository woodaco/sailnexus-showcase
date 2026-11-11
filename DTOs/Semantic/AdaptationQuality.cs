namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Adaptation quality assessment
/// </summary>
public class AdaptationQuality
{
    /// <summary>
    /// Overall adaptation quality score (0.0 - 1.0)
    /// </summary>
    public decimal OverallQuality { get; set; }

    /// <summary>
    /// Accuracy of the adaptations
    /// </summary>
    public decimal Accuracy { get; set; }

    /// <summary>
    /// Robustness of the adaptations
    /// </summary>
    public decimal Robustness { get; set; }

    /// <summary>
    /// Effectiveness of the adaptations
    /// </summary>
    public decimal Effectiveness { get; set; }

    /// <summary>
    /// Efficiency of the learning process
    /// </summary>
    public decimal Efficiency { get; set; }

    /// <summary>
    /// Quality breakdown by category
    /// </summary>
    public AdaptationQualityBreakdown QualityBreakdown { get; set; } = new();
}