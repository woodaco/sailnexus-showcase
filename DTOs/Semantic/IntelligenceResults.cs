namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed market intelligence results from Python service callbacks
/// </summary>
public class IntelligenceResults
{
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Whether the intelligence analysis completed successfully
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Overall confidence score for the intelligence analysis
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Total processing time for intelligence analysis
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Number of data points analyzed
    /// </summary>
    public int TotalItemsAnalyzed { get; set; }

    public string AnalysisScope { get; set; } = "";

    public MarketIntelligenceData MarketIntelligence { get; set; } = new();

    /// <summary>
    /// Error information if analysis failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp when the analysis was completed
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}