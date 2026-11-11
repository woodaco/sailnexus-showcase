using SailNexus.DTOs.Analytics;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Missing DTOs for semantic intelligence requests and responses
/// </summary>

/// <summary>
/// Request for triggering semantic analysis
/// </summary>
public class MissingTriggerSemanticAnalysisRequest
{
    public int? ScraperRunId { get; set; }
    public int? ScraperId { get; set; }
    public List<string>? ContentItems { get; set; }
    public SemanticAnalysisConfigDto? Configuration { get; set; }
    public string AnalysisType { get; set; } = "comprehensive";
    public bool IncludeRecommendations { get; set; } = true;
    public TriggerSemanticAnalysisParameters? Parameters { get; set; }
}

/// <summary>
/// Response for triggering semantic analysis
/// </summary>
public class MissingTriggerSemanticAnalysisResponse
{
    public bool Success { get; set; }
    public string? AnalysisId { get; set; }
    public string Message { get; set; } = "";
    public DateTime TriggeredAt { get; set; } = DateTime.UtcNow;
    public string? EstimatedCompletionTime { get; set; }
}

/// <summary>
/// Request for generating market insights
/// </summary>
public class MissingGenerateMarketInsightsRequest
{
    public string? UserId { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<int>? ScraperIds { get; set; }
    public bool IncludeCompetitiveAnalysis { get; set; } = true;
    public bool IncludeTrendAnalysis { get; set; } = true;
    public bool IncludeInvestmentOpportunities { get; set; } = true;
}

/// <summary>
/// Response for market insights
/// </summary>
public class MissingMarketInsightsResponse
{
    public bool Success { get; set; }
    public MarketInsightsDataDto? Insights { get; set; }
    public DateTime GeneratedAt { get; set; }
    public InsightsTimeRange TimeRange { get; set; } = new();
    public string? ErrorMessage { get; set; }
}

// InsightsTimeRange is now defined in MarketInsightsDto.cs

/// <summary>
/// Filters for learning events
/// </summary>
public class MissingLearningEventsFilters
{
    public int? ScraperId { get; set; }
    public string? EventType { get; set; }
    public string? Impact { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int? Limit { get; set; }
}

/// <summary>
/// DTO for scraper learning profile
/// </summary>
public class MissingScraperLearningProfileDto
{
    public int ScraperId { get; set; }
    public string ScraperName { get; set; } = "";
    public int TotalRules { get; set; }
    public int ActiveRules { get; set; }
    public decimal AveragePerformance { get; set; }
    public string LearningMaturity { get; set; } = "";
    public List<string> Strengths { get; set; } = new();
    public List<string> ImprovementAreas { get; set; } = new();
    public List<LearningEventDto> RecentLearnings { get; set; } = new();
    public List<PerformanceDataPointDto> PerformanceTrends { get; set; } = new();
    public DateTime? LastOptimization { get; set; }
    public DateTime? NextOptimizationRecommended { get; set; }
}

/// <summary>
/// DTO for performance data point
/// </summary>
public class MissingPerformanceDataPointDto
{
    public DateTime Timestamp { get; set; }
    public decimal Value { get; set; }
    public string Metric { get; set; } = "";
    public string? Label { get; set; }
}

/// <summary>
/// Optimization DTOs for integration
/// </summary>
public class SemanticOptimizationStatusDto
{
    public bool IsOptimized { get; set; }
    public decimal OptimizationScore { get; set; }
    public DateTime LastOptimization { get; set; }
    public List<string> OptimizationAreas { get; set; } = new();
    public OptimizationMetricsDto OptimizationMetrics { get; set; } = new();
    public bool IsOptimizing { get; set; }
    public DateTime Timestamp { get; set; }
    public OptimizationConfigDto CurrentConfig { get; set; } = new();
    public OptimizationMetricsDto CurrentMetrics { get; set; } = new();
    public Dictionary<string, double> PerformanceBaselines { get; set; } = new();
    public TuningParametersDto TuningParameters { get; set; } = new();
    public List<string> RecentActions { get; set; } = new();
}

public class SemanticQualityPredictionResponseDto
{
    public bool Success { get; set; }
    public decimal QualityScore { get; set; }
    public decimal ConfidenceLevel { get; set; }
    public Dictionary<string, double> QualityFactors { get; set; } = new();
    public List<string> Recommendations { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public QualityPredictionDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class SemanticDuplicateDetectionResponseDto
{
    public bool Success { get; set; }
    public int DuplicatesFound { get; set; }
    public List<DuplicateGroupDto> DuplicateGroups { get; set; } = new();
    public decimal ConfidenceScore { get; set; }
    public DuplicateDetectionMetricsDto DetectionMetrics { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public DuplicateDetectionDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class DuplicateGroupDto
{
    public string GroupId { get; set; } = "";
    public List<string> ItemIds { get; set; } = new();
    public decimal SimilarityScore { get; set; }
    public string? RecommendedAction { get; set; }
}

public class SemanticTestingResultsResponseDto
{
    public bool Success { get; set; }
    public TestResultsDto TestResults { get; set; } = new();
    public decimal OverallScore { get; set; }
    public List<string> PassedTests { get; set; } = new();
    public List<string> FailedTests { get; set; } = new();
    public string? ErrorMessage { get; set; }
    public TestingResultsDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class SemanticTriggerValidationRequestDto
{
    public List<string> ValidationScope { get; set; } = new();
    public string Priority { get; set; } = "normal";
    public bool IncludePerformanceBenchmarks { get; set; } = true;
    public bool IncludeDataIntegrityChecks { get; set; } = true;
    public ValidationOptionsDto ValidationOptions { get; set; } = new();
}

public class SemanticTriggerValidationResponseDto
{
    public bool Success { get; set; }
    public string? ValidationId { get; set; }
    public string Message { get; set; } = "";
    public DateTime StartedAt { get; set; } = DateTime.UtcNow;
    public string? EstimatedDuration { get; set; }
    public string Status { get; set; } = "";
    public int? EstimatedDurationMinutes { get; set; }
    public string ValidationScope { get; set; } = "";
    public string? ProgressUrl { get; set; }
}

public class SemanticValidationProgressResponseDto
{
    public string ValidationId { get; set; } = "";
    public decimal ProgressPercentage { get; set; }
    public string CurrentPhase { get; set; } = "";
    public List<string> CompletedSteps { get; set; } = new();
    public List<string> RemainingSteps { get; set; } = new();
    public bool IsComplete { get; set; }
    public ValidationResultsDto? Results { get; set; }
    public bool Success { get; set; }
    public ValidationProgressDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class SemanticPredictorMetricsResponseDto
{
    public bool Success { get; set; }
    public Dictionary<string, double> Metrics { get; set; } = new();
    public decimal AccuracyScore { get; set; }
    public decimal PrecisionScore { get; set; }
    public decimal RecallScore { get; set; }
    public int TotalPredictions { get; set; }
    public DateTime LastTraining { get; set; }
    public PredictorMetricsDataDto Data { get; set; } = new();
    public DateTime Timestamp { get; set; }
}

public class SemanticLearningFromResultRequestDto
{
    public string Url { get; set; } = "";
    public decimal PredictedQuality { get; set; }
    public decimal ActualQuality { get; set; }
    public LearningRequestMetadataDto? AdditionalData { get; set; }
    public LearningRequestMetadataDto Metadata { get; set; } = new();
}

public class SemanticLearningFromResultResponseDto
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public decimal ModelImprovementScore { get; set; }
    public LearningMetricsDto? LearningMetrics { get; set; }
    public DateTime Timestamp { get; set; }
    public string LearningImpact { get; set; } = "";
    public bool ModelUpdated { get; set; }
}

