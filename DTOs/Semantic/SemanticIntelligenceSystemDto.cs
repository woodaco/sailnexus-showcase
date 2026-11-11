namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for overall semantic intelligence system status and overview
/// </summary>
public class SemanticIntelligenceSystemDto
{
    public bool IsAvailable { get; set; }
    public string SystemHealth { get; set; } = "";
    public DateTime LastUpdate { get; set; }

    /// <summary>
    /// Component availability status
    /// </summary>
    public SemanticIntelligenceComponentsDto Components { get; set; } = new();

    /// <summary>
    /// System performance metrics
    /// </summary>
    public SemanticIntelligencePerformanceDto Performance { get; set; } = new();

    /// <summary>
    /// Recent activity summary
    /// </summary>
    public SemanticIntelligenceActivityDto RecentActivity { get; set; } = new();

    /// <summary>
    /// System-wide statistics
    /// </summary>
    public SemanticIntelligenceStatsDto Statistics { get; set; } = new();
}

/// <summary>
/// DTO for semantic intelligence component status
/// </summary>
public class SemanticIntelligenceComponentsDto
{
    public bool SemanticClusteringEngine { get; set; }
    public bool SemanticIntelligenceCoordinator { get; set; }
    public bool MarketIntelligenceAnalyzer { get; set; }
    public bool AdaptiveLearningSystem { get; set; }
    public bool SemanticSearchEngine { get; set; }
    public bool VectorDatabase { get; set; }
    public bool PythonService { get; set; }
}

/// <summary>
/// DTO for semantic intelligence system performance
/// </summary>
public class SemanticIntelligencePerformanceDto
{
    public decimal AverageProcessingTimeMs { get; set; }
    public int ActiveOperations { get; set; }
    public int QueuedOperations { get; set; }
    public decimal SuccessRate { get; set; }
    public decimal AverageConfidenceScore { get; set; }
    public DateTime LastOperationAt { get; set; }
}

/// <summary>
/// DTO for recent semantic intelligence activity
/// </summary>
public class SemanticIntelligenceActivityDto
{
    public int AnalysesLast24Hours { get; set; }
    public int ClustersCreatedLast24Hours { get; set; }
    public int RecommendationsGeneratedLast24Hours { get; set; }
    public int LearningEventsLast24Hours { get; set; }
    public List<RecentAnalysisDto> RecentAnalyses { get; set; } = new();
}

/// <summary>
/// DTO for recent analysis summary
/// </summary>
public class RecentAnalysisDto
{
    public int Id { get; set; }
    public string AnalysisType { get; set; } = "";
    public string AnalysisId { get; set; } = "";
    public bool Success { get; set; }
    public decimal? ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? ScraperName { get; set; }
}

/// <summary>
/// DTO for semantic intelligence system statistics
/// </summary>
public class SemanticIntelligenceStatsDto
{
    public int TotalAnalyses { get; set; }
    public int TotalClusters { get; set; }
    public int TotalRecommendations { get; set; }
    public int TotalLearningRules { get; set; }
    public int TotalMarketSegments { get; set; }

    public Dictionary<string, int> AnalysisTypeBreakdown { get; set; } = new();

    /// <summary>
    /// Success rates by analysis type
    /// </summary>
    public Dictionary<string, decimal> SuccessRatesByType { get; set; } = new();

    /// <summary>
    /// Average processing times by analysis type
    /// </summary>
    public Dictionary<string, decimal> AvgProcessingTimesByType { get; set; } = new();
}

/// <summary>
/// Request DTO for semantic intelligence dashboard data
/// </summary>
public class SemanticIntelligenceSystemDashboardRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<string>? AnalysisTypes { get; set; }
    public List<int>? ScraperIds { get; set; }
    public int? Limit { get; set; } = 50;
    public bool IncludeDetails { get; set; } = true;
}

/// <summary>
/// Response DTO for semantic intelligence dashboard
/// </summary>
public class SemanticIntelligenceSystemDashboardDto
{
    public SemanticIntelligenceSystemDto SystemOverview { get; set; } = new();
    public List<SemanticAnalysisResultDto> RecentAnalyses { get; set; } = new();
    public List<SemanticClusterDto> TopClusters { get; set; } = new();
    public List<MarketSegmentDto> TopMarketSegments { get; set; } = new();
    public List<SemanticRecommendationResultDto> RecentRecommendations { get; set; } = new();
    public List<AdaptiveLearningResultDto> RecentLearning { get; set; } = new();
    public RecommendationStatisticsDto RecommendationStats { get; set; } = new();
    public LearningSystemStatisticsDto LearningStats { get; set; } = new();
}

/// <summary>
/// Request DTO for triggering semantic intelligence analysis
/// </summary>
public class TriggerSemanticAnalysisRequest
{
    public string RequestId { get; set; } = Guid.NewGuid().ToString();
    public int ScraperId { get; set; }
    public int? ScraperRunId { get; set; }
    public List<string> AnalysisTypes { get; set; } = new();
    public TriggerSemanticAnalysisParameters Parameters { get; set; } = new();
    public string Priority { get; set; } = "normal"; // low, normal, high
    public bool WaitForCompletion { get; set; } = false;
}

/// <summary>
/// Response DTO for triggered semantic analysis
/// </summary>
public class TriggerSemanticAnalysisResponse
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public List<string> TriggeredAnalyses { get; set; } = new();
    public List<string> FailedAnalyses { get; set; } = new();
    public int? EstimatedCompletionTimeMs { get; set; }
    public DateTime? EstimatedCompletionAt { get; set; }
}

/// <summary>
/// DTO for semantic intelligence health check
/// </summary>
public class SemanticIntelligenceSystemHealthDto
{
    public bool IsHealthy { get; set; }
    public string OverallStatus { get; set; } = "";
    public List<SemanticComponentHealthDto> ComponentHealth { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public DateTime LastHealthCheck { get; set; }
    public int? RecommendedAction { get; set; } // 0 = none, 1 = restart, 2 = investigate
}

/// <summary>
/// DTO for individual component health
/// </summary>
public class SemanticComponentHealthDto
{
    public string ComponentName { get; set; } = "";
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "";
    public string? ErrorMessage { get; set; }
    public DateTime? LastSuccessfulOperation { get; set; }
    public int? OperationsInLast24Hours { get; set; }
    public decimal? SuccessRate { get; set; }
}