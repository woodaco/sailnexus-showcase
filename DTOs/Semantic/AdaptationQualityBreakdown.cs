namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Quality breakdown for adaptations
/// </summary>
public class AdaptationQualityBreakdown
{
    /// <summary>
    /// Data quality score
    /// </summary>
    public decimal DataQuality { get; set; }

    /// <summary>
    /// Algorithm performance score
    /// </summary>
    public decimal AlgorithmPerformance { get; set; }

    /// <summary>
    /// Model accuracy score
    /// </summary>
    public decimal ModelAccuracy { get; set; }

    /// <summary>
    /// Validation success score
    /// </summary>
    public decimal ValidationSuccess { get; set; }

    /// <summary>
    /// Learning convergence score
    /// </summary>
    public decimal LearningConvergence { get; set; }

    /// <summary>
    /// Quality factors identified
    /// </summary>
    public List<string> QualityFactors { get; set; } = new();
}