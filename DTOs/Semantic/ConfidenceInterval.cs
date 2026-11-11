namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Confidence interval for performance metric
/// </summary>
public class ConfidenceInterval
{
    /// <summary>
    /// Lower bound of confidence interval
    /// </summary>
    public decimal LowerBound { get; set; }

    /// <summary>
    /// Upper bound of confidence interval
    /// </summary>
    public decimal UpperBound { get; set; }

    /// <summary>
    /// Confidence level (e.g., 0.95 for 95%)
    /// </summary>
    public decimal ConfidenceLevel { get; set; }

    public decimal MarginOfError { get; set; }
}