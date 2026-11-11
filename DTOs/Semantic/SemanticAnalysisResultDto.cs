namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic analysis results
/// </summary>
public class SemanticAnalysisResultDto
{
    public int Id { get; set; }
    public int? ScraperRunId { get; set; }
    public int? ScraperId { get; set; }
    public string AnalysisId { get; set; } = "";
    public string AnalysisType { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
    public string[] ComponentsUsed { get; set; } = Array.Empty<string>();
    public string? InsightsSummary { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }

    // Dynamic results based on analysis type
    public SemanticClusteringSummaryDto? ClusteringResults { get; set; }
    public MarketIntelligenceSummaryDto? MarketIntelligenceResults { get; set; }
    public RecommendationsSummaryDto? RecommendationsResults { get; set; }
    public AdaptiveLearningsSummaryDto? AdaptiveLearningResults { get; set; }

    // Analysis metadata (replaces MetadataJson)
    public List<AnalysisMetadataDto> Metadata { get; set; } = new();
}

/// <summary>
/// DTO for clustering analysis summary
/// </summary>
public class SemanticClusteringSummaryDto
{
    public int ClustersFound { get; set; }
    public string? AlgorithmUsed { get; set; }
    public decimal? SilhouetteScore { get; set; }
    public List<SemanticClusterDto> Clusters { get; set; } = new();
    public List<string> Insights { get; set; } = new();
}

public class MarketIntelligenceSummaryDto
{
    public string? MarketOverview { get; set; }
    public int DataPointsAnalyzed { get; set; }
    public List<string> KeyInsights { get; set; } = new();
    public List<MarketSegmentDto> TopSegments { get; set; } = new();
    public MarketPriceAnalysisDto? PriceAnalysis { get; set; }
    public MarketTrendAnalysisDto? TrendAnalysis { get; set; }
}

public class RecommendationsSummaryDto
{
    public string RecommendationType { get; set; } = "";
    public int TotalRecommendations { get; set; }
    public decimal ConfidenceScore { get; set; }
    public string? Explanation { get; set; }
    public List<SemanticRecommendationItemDto> TopRecommendations { get; set; } = new();
    public PersonalizationFactorsDto? PersonalizationFactors { get; set; }
}

/// <summary>
/// DTO for adaptive learning summary
/// </summary>
public class AdaptiveLearningsSummaryDto
{
    public decimal LearningValue { get; set; }
    public int NewRulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public int PatternsDiscovered { get; set; }
    public List<string> Recommendations { get; set; } = new();
    public List<AdaptiveLearningRuleDto> NewRules { get; set; } = new();
}
