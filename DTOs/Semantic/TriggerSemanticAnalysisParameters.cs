namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed parameters for triggering semantic analysis
/// </summary>
public class TriggerSemanticAnalysisParameters
{
    /// <summary>
    /// Content items to analyze
    /// </summary>
    public List<ContentItemData> ContentItems { get; set; } = new();

    /// <summary>
    /// Clustering configuration options
    /// </summary>
    public ClusteringConfiguration? ClusteringConfig { get; set; }

    /// <summary>
    /// Market analysis configuration
    /// </summary>
    public TriggerMarketAnalysisConfiguration? MarketConfig { get; set; }

    /// <summary>
    /// Recommendation generation configuration
    /// </summary>
    public RecommendationConfiguration? RecommendationConfig { get; set; }

    /// <summary>
    /// Adaptive learning configuration
    /// </summary>
    public TriggerAdaptiveLearningConfiguration? LearningConfig { get; set; }

    /// <summary>
    /// Analysis types to perform
    /// </summary>
    public List<string> AnalysisTypes { get; set; } = new();

    /// <summary>
    /// Additional context data for analysis
    /// </summary>
    public AnalysisContextData? ContextData { get; set; }
}

/// <summary>
/// Content item data for semantic analysis
/// </summary>
public class ContentItemData
{
    public string Id { get; set; } = "";
    public string Title { get; set; } = "";
    public string Content { get; set; } = "";
    public string Url { get; set; } = "";
    public Dictionary<string, string> Metadata { get; set; } = new();
    public List<string> Tags { get; set; } = new();
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Clustering configuration options
/// </summary>
public class ClusteringConfiguration
{
    public int MinClusterSize { get; set; } = 3;
    public int MaxClusters { get; set; } = 10;
    public decimal SimilarityThreshold { get; set; } = 0.7m;
    public string Algorithm { get; set; } = "hybrid";
    public List<string> FeatureTypes { get; set; } = new();
    public bool IncludeInsights { get; set; } = true;
}

/// <summary>
/// Market analysis configuration options carried on the semantic-analysis
/// trigger payload. Distinct from
/// <see cref="SailNexus.Models.Configuration.MarketAnalysisConfiguration"/>,
/// which is the persisted configuration entity.
/// </summary>
public class TriggerMarketAnalysisConfiguration
{
    public string AnalysisScope { get; set; } = "comprehensive";
    public List<string> TargetSegments { get; set; } = new();
    public decimal PriceRangeMin { get; set; }
    public decimal PriceRangeMax { get; set; }
    public string MarketRegion { get; set; } = "";
    public bool IncludePredictions { get; set; } = true;
    public bool IncludeRiskAssessment { get; set; } = true;
    public int ForecastDays { get; set; } = 30;
}

/// <summary>
/// Recommendation configuration options
/// </summary>
public class RecommendationConfiguration
{
    public string RecommendationType { get; set; } = "personalized";
    public string Context { get; set; } = "buyer";
    public int MaxRecommendations { get; set; } = 10;
    public decimal MinConfidenceScore { get; set; } = 0.7m;
    public UserPreferencesData? UserPreferences { get; set; }
    public bool IncludeMarketAnalysis { get; set; } = true;
}

/// <summary>
/// Adaptive learning configuration carried on the semantic-analysis trigger
/// payload. Distinct from
/// <see cref="SailNexus.Models.Configuration.AdaptiveLearningConfiguration"/>,
/// which is the persisted configuration entity.
/// </summary>
public class TriggerAdaptiveLearningConfiguration
{
    public string LearningMode { get; set; } = "hybrid";
    public decimal LearningRate { get; set; } = 0.1m;
    public decimal ConfidenceThreshold { get; set; } = 0.8m;
    public bool AutoOptimization { get; set; } = true;
    public int MaxRulesPerScraper { get; set; } = 50;
    public decimal PerformanceThreshold { get; set; } = 0.7m;
}

/// <summary>
/// User preferences for recommendations
/// </summary>
public class UserPreferencesData
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public List<string> PreferredMakes { get; set; } = new();
    public List<string> PreferredTypes { get; set; } = new();
    public List<string> PreferredLocations { get; set; } = new();
    public List<string> RequiredFeatures { get; set; } = new();
    public List<string> ExcludedFeatures { get; set; } = new();
    public string InvestmentGoal { get; set; } = "";
}

public class AnalysisContextData
{
    public string UserId { get; set; } = "";
    public string SessionId { get; set; } = "";
    public DateTime RequestTimestamp { get; set; } = DateTime.UtcNow;
    public string ClientType { get; set; } = "";
    public Dictionary<string, string> Environment { get; set; } = new();
    public List<string> PreviousAnalyses { get; set; } = new();
}