namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Represents an AI-generated market insight.
/// </summary>
public class MarketInsightDto
{
    /// <summary>
    /// Unique identifier for the insight.
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Short title summarizing the insight.
    /// </summary>
    public string Title { get; set; } = string.Empty;

    /// <summary>
    /// Detailed insight text explaining the market observation.
    /// </summary>
    public string Insight { get; set; } = string.Empty;

    /// <summary>
    /// Confidence score as a percentage (0-100).
    /// </summary>
    public int Confidence { get; set; }

    /// <summary>
    /// Potential impact level: "Low", "Medium", or "High".
    /// </summary>
    public string Impact { get; set; } = "Medium";

    /// <summary>
    /// Category of the insight (e.g., "pricing", "demand", "inventory", "trend", "opportunity").
    /// </summary>
    public string Category { get; set; } = "general";

    /// <summary>
    /// Timestamp when the insight was generated.
    /// </summary>
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Description of the data sources used to generate the insight.
    /// </summary>
    public string? SourceData { get; set; }

    /// <summary>
    /// Suggested action based on the insight.
    /// </summary>
    public string? RecommendedAction { get; set; }

    /// <summary>
    /// List of boat manufacturers related to this insight.
    /// </summary>
    public List<string> RelatedMakes { get; set; } = new();

    /// <summary>
    /// Timeframe during which this insight applies (e.g., "next 30 days", "Q1 2024").
    /// </summary>
    public string? TimeframeApplies { get; set; }

    /// <summary>
    /// Structured statistical attribution for this insight: sample size,
    /// time window, variance/concentration coefficient, computed-at timestamp.
    /// Frontend renders these in a tooltip on the confidence badge so users
    /// can see WHY a confidence number is what it is.
    /// </summary>
    public InsightAttribution? Attribution { get; set; }
}
