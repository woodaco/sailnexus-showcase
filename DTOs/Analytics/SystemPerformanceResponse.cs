namespace SailNexus.DTOs.Analytics;

public class SystemPerformanceResponse
{
    public bool DataQualityValid { get; set; }
    public bool ModelAccuracyValid { get; set; }
    public AnalyticsHealthMetrics AnalyticsHealthMetrics { get; set; } = new();
    public IntelligenceHealthMetrics IntelligenceHealthMetrics { get; set; } = new();
}

public class AnalyticsHealthMetrics
{
    public decimal ModelAccuracy { get; set; }
    public int PredictionCount { get; set; }
    public decimal AverageConfidence { get; set; }
    public DateTime LastModelUpdate { get; set; }
    public List<ModelPerformance> ModelPerformances { get; set; } = new();
}

public class ModelPerformance
{
    public string ModelName { get; set; } = string.Empty;
    public decimal Accuracy { get; set; }
    public int SampleSize { get; set; }
    public DateTime LastTrained { get; set; }
}

public class IntelligenceHealthMetrics
{
    public int ActiveAlerts { get; set; }
    public int AlertsTriggeredToday { get; set; }
    public decimal AlertAccuracy { get; set; }
    public int ScheduledAnalysisCount { get; set; }
    public DateTime LastAnalysisRun { get; set; }
}