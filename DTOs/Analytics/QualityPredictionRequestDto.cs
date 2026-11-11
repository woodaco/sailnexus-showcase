namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Request DTO for quality prediction from Python service
/// </summary>
public class QualityPredictionRequestDto
{
    public string Url { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Response DTO for quality prediction from Python service
/// </summary>
public class QualityPredictionResponseDto
{
    public bool Success { get; set; }
    public QualityPredictionDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// Quality prediction data returned by Python service
/// </summary>
public class QualityPredictionDataDto
{
    public double PredictedQuality { get; set; }
    public double ConfidenceScore { get; set; }
    public Dictionary<string, double> QualityBreakdown { get; set; } = new();
    public double RecommendedThreshold { get; set; }
    public int ProcessingPriority { get; set; }
    public bool ShouldProcess { get; set; }
    public string RecommendedStrategy { get; set; } = string.Empty;
    public List<string> FallbackStrategies { get; set; } = new();
    public string ModelUsed { get; set; } = string.Empty;
    public List<string> FeaturesUsed { get; set; } = new();
    public DateTime PredictionTime { get; set; }
}