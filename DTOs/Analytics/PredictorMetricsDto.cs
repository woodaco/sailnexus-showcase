namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Response DTO for quality predictor performance metrics
/// </summary>
public class PredictorMetricsResponseDto
{
    public bool Success { get; set; }
    public PredictorMetricsDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

/// <summary>
/// Quality predictor performance metrics data
/// </summary>
public class PredictorMetricsDataDto
{
    public int TotalPredictions { get; set; }
    public double AverageAccuracy { get; set; }
    public double AverageConfidence { get; set; }
    public double ModelEfficiency { get; set; }
    public double CacheHitRate { get; set; }
    public double AveragePredictionTime { get; set; }
    public Dictionary<string, ModelPerformanceDto> ModelPerformance { get; set; } = new();
    public Dictionary<string, double> FeatureImportance { get; set; } = new();
    public List<PredictionAccuracyTrendDto> AccuracyTrends { get; set; } = new();
    public DateTime LastModelUpdate { get; set; }
    public int PredictionsToday { get; set; }
    public double TodaysAccuracy { get; set; }
}

/// <summary>
/// Performance metrics for a specific prediction model
/// </summary>
public class ModelPerformanceDto
{
    public string ModelName { get; set; } = string.Empty;
    public string ModelVersion { get; set; } = string.Empty;
    public int Predictions { get; set; }
    public double Accuracy { get; set; }
    public double Precision { get; set; }
    public double Recall { get; set; }
    public double F1Score { get; set; }
    public double AveragePredictionTime { get; set; }
    public DateTime LastUsed { get; set; }
    public Dictionary<string, double> QualityBreakdown { get; set; } = new();
}

/// <summary>
/// Prediction accuracy trend over time
/// </summary>
public class PredictionAccuracyTrendDto
{
    public DateTime Date { get; set; }
    public double Accuracy { get; set; }
    public int PredictionCount { get; set; }
    public double AverageConfidence { get; set; }
    public string ModelUsed { get; set; } = string.Empty;
}

/// <summary>
/// Request DTO for learning from prediction results
/// </summary>
public class LearningFromResultRequestDto
{
    public string Url { get; set; } = string.Empty;
    public double PredictedQuality { get; set; }
    public double ActualQuality { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}

/// <summary>
/// Response DTO for learning from prediction results
/// </summary>
public class LearningFromResultResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime Timestamp { get; set; }
    public double LearningImpact { get; set; }
    public bool ModelUpdated { get; set; }
}