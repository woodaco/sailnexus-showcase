namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Outcome quality assessment
/// </summary>
public class OutcomeQuality
{
    /// <summary>
    /// Overall quality score (0.0 - 1.0)
    /// </summary>
    public decimal OverallQuality { get; set; }

    /// <summary>
    /// Reliability of the outcomes
    /// </summary>
    public decimal Reliability { get; set; }

    /// <summary>
    /// Validity of the learning results
    /// </summary>
    public decimal Validity { get; set; }

    /// <summary>
    /// Generalizability of the learning
    /// </summary>
    public decimal Generalizability { get; set; }

    /// <summary>
    /// Actionability of the outcomes
    /// </summary>
    public decimal Actionability { get; set; }

    /// <summary>
    /// Quality factors affecting the assessment
    /// </summary>
    public List<string> QualityFactors { get; set; } = new();
}