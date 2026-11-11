namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed DTO for semantic insights report data (replaces Dictionary<string, object>)
/// </summary>
public class SemanticInsightsReport
{
    /// <summary>
    /// Report metadata and summary
    /// </summary>
    public ReportSummary Summary { get; set; } = new();

    /// <summary>
    /// Market intelligence insights
    /// </summary>
    public MarketIntelligenceInsights MarketIntelligence { get; set; } = new();

    /// <summary>
    /// Semantic clustering insights
    /// </summary>
    public SemanticClusteringInsights SemanticClustering { get; set; } = new();

    /// <summary>
    /// Recommendation system insights
    /// </summary>
    public SemanticRecommendationInsights Recommendations { get; set; } = new();

    /// <summary>
    /// Adaptive learning system insights
    /// </summary>
    public AdaptiveLearningInsights AdaptiveLearning { get; set; } = new();

    /// <summary>
    /// Performance trends over time
    /// </summary>
    public PerformanceTrends PerformanceTrends { get; set; } = new();

    /// <summary>
    /// Key insights and recommendations
    /// </summary>
    public List<string> KeyInsights { get; set; } = new();

    /// <summary>
    /// Report generation metadata
    /// </summary>
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    public string ReportId { get; set; } = Guid.NewGuid().ToString();
}

/// <summary>
/// Report summary and metadata
/// </summary>
public class ReportSummary
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }
    public int TotalAnalysesPerformed { get; set; }
    public int TotalScrapersAnalyzed { get; set; }
    public double AverageConfidenceScore { get; set; }
    public long TotalProcessingTimeMs { get; set; }
    public double SuccessRate { get; set; }
}

public class MarketIntelligenceInsights
{
    public int TotalMarketAnalyses { get; set; }
    public int SegmentsIdentified { get; set; }
    public int CompetitiveInsights { get; set; }
}

public class SemanticClusteringInsights
{
    public int TotalClustersCreated { get; set; }
    public double AverageClusterSize { get; set; }
    public double ClusterQualityScore { get; set; }
    public List<ClusterTypeCount> TopClusterTypes { get; set; } = new();
}

public class ClusterTypeCount
{
    public string Type { get; set; } = "";
    public int Count { get; set; }
}

/// <summary>
/// Recommendation system insights for the semantic intelligence dashboard.
/// Distinct from <see cref="SailNexus.DTOs.Boats.RecommendationInsights"/>, which
/// carries per-recommendation summary copy for the buyer-facing UI.
/// </summary>
public class SemanticRecommendationInsights
{
    public int TotalRecommendationsGenerated { get; set; }
    public double AverageConfidence { get; set; }
    public int UserInteractions { get; set; }
    public List<RecommendationCategoryCount> RecommendationCategories { get; set; } = new();
}

public class RecommendationCategoryCount
{
    public string Category { get; set; } = "";
    public int Count { get; set; }
}

/// <summary>
/// Adaptive learning system insights
/// </summary>
public class AdaptiveLearningInsights
{
    public int TotalRules { get; set; }
    public int ActiveRules { get; set; }
    public double AverageSuccessRate { get; set; }
    public int TotalApplications { get; set; }
    public double PerformanceImprovement { get; set; }
    public List<TopPerformingRule> TopPerformingRules { get; set; } = new();
}

public class TopPerformingRule
{
    public string Name { get; set; } = "";
    public double SuccessRate { get; set; }
    public int Applications { get; set; }
}

/// <summary>
/// Performance trends over time
/// </summary>
public class PerformanceTrends
{
    public List<DailyAnalysisCount> DailyAnalysisCounts { get; set; } = new();
    public List<ConfidenceTrend> ConfidenceTrend { get; set; } = new();
    public List<ProcessingTimeTrend> ProcessingTimeTrend { get; set; } = new();
}

public class DailyAnalysisCount
{
    public DateTime Date { get; set; }
    public int Analyses { get; set; }
}

public class ConfidenceTrend
{
    public DateTime Date { get; set; }
    public double Confidence { get; set; }
}

public class ProcessingTimeTrend
{
    public DateTime Date { get; set; }
    public double ProcessingTime { get; set; }
}