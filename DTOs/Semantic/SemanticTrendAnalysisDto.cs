namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic trend analysis results
/// </summary>
public class SemanticTrendAnalysisDto
{
    public string TrendId { get; set; } = "";
    public string TrendType { get; set; } = "";
    public string TrendCategory { get; set; } = "";
    public string TrendName { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal TrendStrength { get; set; }
    public decimal ConfidenceScore { get; set; }
    public string Direction { get; set; } = ""; // "up", "down", "stable"
    public decimal PercentageChange { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime DetectedAt { get; set; }

    /// <summary>
    /// Data points that support this trend
    /// </summary>
    public List<TrendDataPointDto> DataPoints { get; set; } = new();

    /// <summary>
    /// Key factors contributing to this trend
    /// </summary>
    public List<TrendFactorDto> ContributingFactors { get; set; } = new();

    /// <summary>
    /// Predictions based on this trend
    /// </summary>
    public TrendPredictionDto? Prediction { get; set; }
}

