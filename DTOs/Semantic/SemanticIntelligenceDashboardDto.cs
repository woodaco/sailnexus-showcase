namespace SailNexus.DTOs.Semantic;

public class SemanticIntelligenceDashboardDto
{
    public SemanticIntelligenceSystemDto SystemOverview { get; set; } = new();
    public SemanticPerformanceMetricsDto PerformanceMetrics { get; set; } = new();
    public List<SemanticAnalysisResultDto> RecentAnalyses { get; set; } = new();
    public List<SemanticClusterDto> TopClusters { get; set; } = new();
    public List<SemanticRecommendationResultDto> RecentRecommendations { get; set; } = new();
    public MarketInsightsSummaryDto MarketInsights { get; set; } = new();
    public LearningSystemStatisticsDto LearningStatistics { get; set; } = new();
    public List<MarketSegmentDto> TopMarketSegments { get; set; } = new();
    public List<AdaptiveLearningResultDto> RecentLearning { get; set; } = new();
    public RecommendationStatisticsDto RecommendationStats { get; set; } = new();
    public List<AlertDto> SystemAlerts { get; set; } = new();
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
}

public class SemanticIntelligenceDashboardRequest
{
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public List<int>? ScraperIds { get; set; }
    public bool IncludeDetailedMetrics { get; set; } = true;
    public bool IncludeRecentAnalyses { get; set; } = true;
    public bool IncludeMarketInsights { get; set; } = true;
    public bool IncludeLearningStatistics { get; set; } = true;
    public int MaxRecentItems { get; set; } = 10;
    public int? Limit { get; set; }
}

public class MarketInsightsDto
{
    public List<MarketTrendDto> MarketTrends { get; set; } = new();
    public List<MarketPricePredictionDto> PricePredictions { get; set; } = new();
    public List<DemandForecastDto> DemandForecasts { get; set; } = new();
    public MarketSegmentAnalysisDto SegmentAnalysis { get; set; } = new();
    public double ConfidenceScore { get; set; }
    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Summary DTO for market insights matching the frontend MarketInsightsSummaryDto shape.
/// Used by the dashboard to display user-facing market intelligence.
/// </summary>
public class MarketInsightsSummaryDto
{
    public List<string> TopInsights { get; set; } = new();
    public string MarketTrend { get; set; } = "Stable";
    public string PriceMovement { get; set; } = "Stable";
    public string DemandIndicator { get; set; } = "Moderate";
    public List<string> KeyOpportunities { get; set; } = new();
    public List<string> WatchItems { get; set; } = new();
}

/// <summary>
/// DTO for market trends
/// </summary>
public class MarketTrendDto
{
    public string TrendType { get; set; } = "";
    public string Description { get; set; } = "";
    public double TrendStrength { get; set; }
    public TimeSpan Duration { get; set; }
    public Dictionary<string, object> Data { get; set; } = new();
}

/// <summary>
/// DTO for category-level market price predictions (distinct from the per-listing
/// PricePredictionDto in DTOs.Analytics, which is keyed by BoatListingId).
/// </summary>
public class MarketPricePredictionDto
{
    public string Category { get; set; } = "";
    public decimal PredictedPriceMin { get; set; }
    public decimal PredictedPriceMax { get; set; }
    public decimal ConfidenceInterval { get; set; }
    public DateTime PredictionDate { get; set; }
    public string Rationale { get; set; } = "";
}


public class MarketSegmentAnalysisDto
{
    public List<MarketSegmentDto> Segments { get; set; } = new();
    public MarketSegmentDto DominantSegment { get; set; } = new();
    public MarketSegmentDto EmergingSegment { get; set; } = new();
}


/// <summary>
/// DTO for system alerts
/// </summary>
public class AlertDto
{
    public string AlertType { get; set; } = "";
    public string Message { get; set; } = "";
    public string Severity { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public bool IsResolved { get; set; }
}