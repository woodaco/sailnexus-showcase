namespace SailNexus.DTOs.Semantic;

public class SemanticPerformanceMetricsDto
{
    public string MetricsId { get; set; } = "";
    public DateTime GeneratedAt { get; set; }
    public DateTime PeriodStart { get; set; }
    public DateTime PeriodEnd { get; set; }

    /// <summary>
    /// Overall system performance metrics
    /// </summary>
    public SystemPerformanceDto SystemPerformance { get; set; } = new();

    /// <summary>
    /// Analysis performance metrics
    /// </summary>
    public AnalysisPerformanceDto AnalysisPerformance { get; set; } = new();

    /// <summary>
    /// Recommendation system performance
    /// </summary>
    public RecommendationPerformanceDto RecommendationPerformance { get; set; } = new();

    /// <summary>
    /// Learning system performance
    /// </summary>
    public LearningPerformanceDto LearningPerformance { get; set; } = new();

    public QualityMetricsDto QualityMetrics { get; set; } = new();
}

/// <summary>
/// DTO for system performance metrics
/// </summary>
public class SystemPerformanceDto
{
    public decimal AverageResponseTime { get; set; }
    public decimal ThroughputPerSecond { get; set; }
    public decimal ErrorRate { get; set; }
    public decimal SystemUptime { get; set; }
    public long TotalRequests { get; set; }
    public long SuccessfulRequests { get; set; }
    public long FailedRequests { get; set; }
}

/// <summary>
/// DTO for analysis performance metrics
/// </summary>
public class AnalysisPerformanceDto
{
    public int TotalAnalyses { get; set; }
    public int SuccessfulAnalyses { get; set; }
    public decimal SuccessRate { get; set; }
    public decimal AverageProcessingTime { get; set; }
    public decimal AverageConfidenceScore { get; set; }
    public Dictionary<string, int> AnalysisTypeBreakdown { get; set; } = new();
}

/// <summary>
/// DTO for recommendation performance metrics
/// </summary>
public class RecommendationPerformanceDto
{
    public int TotalRecommendations { get; set; }
    public decimal ClickThroughRate { get; set; }
    public decimal ConversionRate { get; set; }
    public decimal AverageRelevanceScore { get; set; }
    public decimal UserSatisfactionScore { get; set; }
}

/// <summary>
/// DTO for learning performance metrics
/// </summary>
public class LearningPerformanceDto
{
    public int ActiveRules { get; set; }
    public int RulesApplied { get; set; }
    public decimal LearningEffectiveness { get; set; }
    public decimal AdaptationSpeed { get; set; }
    public decimal ModelAccuracy { get; set; }
}

public class QualityMetricsDto
{
    public decimal DataQualityScore { get; set; }
    public decimal PredictionAccuracy { get; set; }
    public decimal ConsistencyScore { get; set; }
    public decimal ReliabilityScore { get; set; }
    public List<string> QualityIssues { get; set; } = new();
}