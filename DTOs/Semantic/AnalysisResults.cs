namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed analysis results from semantic intelligence processing
/// </summary>
public class AnalysisResults
{
    public string AnalysisId { get; set; } = "";

    public string AnalysisType { get; set; } = "";

    /// <summary>
    /// Whether the analysis completed successfully
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Analysis confidence score (0.0 - 1.0)
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Components used in the analysis
    /// </summary>
    public List<string> ComponentsUsed { get; set; } = new();

    /// <summary>
    /// Summary of key insights discovered
    /// </summary>
    public string InsightsSummary { get; set; } = "";

    public ClusteringResults? ClusteringResults { get; set; }

    /// <summary>
    /// Market intelligence results if market analysis was performed
    /// </summary>
    public MarketIntelligenceResults? MarketIntelligenceResults { get; set; }

    /// <summary>
    /// Recommendation results if recommendations were generated
    /// </summary>
    public RecommendationResults? RecommendationResults { get; set; }

    /// <summary>
    /// Adaptive learning results if learning was performed
    /// </summary>
    public AdaptiveLearningResults? LearningResults { get; set; }

    /// <summary>
    /// Pattern recognition results if pattern discovery was performed
    /// </summary>
    public PatternRecognitionResults? PatternRecognitionResults { get; set; }

    /// <summary>
    /// Intelligent decision results if decision making was performed
    /// </summary>
    public DecisionResults? DecisionResults { get; set; }

    /// <summary>
    /// Error information if analysis failed
    /// </summary>
    public AnalysisError? Error { get; set; }

    /// <summary>
    /// Metadata about the analysis execution
    /// </summary>
    public AnalysisExecutionMetadata Metadata { get; set; } = new();
}

/// <summary>
/// Clustering analysis results
/// </summary>
public class ClusteringResults
{
    public bool Success { get; set; }
    public int ClustersFound { get; set; }
    public string AlgorithmUsed { get; set; } = "";
    public decimal SilhouetteScore { get; set; }
    public List<ClusterResult> Clusters { get; set; } = new();
    public List<string> Insights { get; set; } = new();
    public decimal ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
}

public class ClusterResult
{
    public string ClusterId { get; set; } = "";
    public string Label { get; set; } = "";
    public int Size { get; set; }
    public Dictionary<string, decimal> CentroidFeatures { get; set; } = new();
    public decimal CoherenceScore { get; set; }
    public List<RepresentativeItem> RepresentativeItems { get; set; } = new();
    public List<string> KeyThemes { get; set; } = new();
    public string MarketCategory { get; set; } = "";

    /// <summary>
    /// Full cluster membership. Populated when the Python payload is v2 or
    /// later. Empty for legacy v1 payloads; in that case only
    /// <see cref="RepresentativeItems"/> survive the writeback.
    /// </summary>
    public List<ClusterItemDto> Items { get; set; } = new();

    /// <summary>
    /// Silhouette score for THIS cluster (-1..1). Distinct from the
    /// run-level ClusteringResults.SilhouetteScore.
    /// </summary>
    public decimal? SilhouetteScore { get; set; }

    /// <summary>
    /// Sub-algorithm that actually produced this cluster (semantic-hybrid runs
    /// surface the picked sub-algo here; otherwise matches the run-level
    /// AlgorithmUsed).
    /// </summary>
    public string? AlgorithmUsed { get; set; }

    /// <summary>10th percentile asking price for boats in this cluster.</summary>
    public decimal? CentroidPriceP10 { get; set; }
    /// <summary>Median asking price for boats in this cluster.</summary>
    public decimal? CentroidPriceP50 { get; set; }
    /// <summary>90th percentile asking price for boats in this cluster.</summary>
    public decimal? CentroidPriceP90 { get; set; }
}

/// <summary>
/// Representative item in a cluster
/// </summary>
public class RepresentativeItem
{
    public string ItemId { get; set; } = "";
    public string Title { get; set; } = "";
    public decimal SimilarityScore { get; set; }
    public Dictionary<string, string> Properties { get; set; } = new();
}

/// <summary>
/// One row of a cluster's full membership. ItemId is the BoatListing id as a
/// string (Python emits <c>id</c> = boat row id from .NET's content-item build).
/// Price is included so the .NET callback can compute PriceResidual per row
/// without a join.
/// </summary>
public class ClusterItemDto
{
    public string ItemId { get; set; } = "";
    public string? Title { get; set; }
    public decimal SimilarityScore { get; set; }
    public decimal? Price { get; set; }
    public bool IsRepresentative { get; set; }
}

/// <summary>
/// Market intelligence analysis results
/// </summary>
public class MarketIntelligenceResults
{
    public bool Success { get; set; }
    public MarketOverviewData MarketOverview { get; set; } = new();
    public MarketPriceAnalysisDto PriceAnalysis { get; set; } = new();
    public List<MarketSegmentDto> SegmentAnalysis { get; set; } = new();
    public MarketTrendAnalysisDto TrendAnalysis { get; set; } = new();
    public CompetitiveLandscapeDto CompetitiveLandscape { get; set; } = new();
    public List<InvestmentOpportunityDto> InvestmentOpportunities { get; set; } = new();
    public MarketPredictionsDto MarketPredictions { get; set; } = new();
    public RiskAssessmentDto RiskAssessment { get; set; } = new();
    public List<BusinessInsightDto> BusinessInsights { get; set; } = new();
    public decimal ConfidenceScore { get; set; }
    public long ProcessingTimeMs { get; set; }
}

public class MarketOverviewData
{
    public string Summary { get; set; } = "";
    public int TotalListings { get; set; }
    public decimal AveragePrice { get; set; }
    public decimal MedianPrice { get; set; }
    public decimal PriceRange { get; set; }
    public string MarketCondition { get; set; } = "";
    public string TrendDirection { get; set; } = "";
    public decimal ActivityLevel { get; set; }
}

public class InvestmentOpportunityData
{
    public string OpportunityType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal PotentialReturn { get; set; }
    public string RiskLevel { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public List<string> RequiredActions { get; set; } = new();
    public DateTime? Timeline { get; set; }
}

public class BusinessInsightData
{
    public string Category { get; set; } = "";
    public string Insight { get; set; } = "";
    public string Impact { get; set; } = "";
    public decimal Confidence { get; set; }
    public List<string> ActionItems { get; set; } = new();
    public bool IsActionable { get; set; }
}

/// <summary>
/// Recommendation analysis results
/// </summary>
public class RecommendationResults
{
    public bool Success { get; set; }
    public string RecommendationType { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public int TotalRecommendations { get; set; }
    public List<RecommendationItem> Recommendations { get; set; } = new();
    public MarketContextData MarketContext { get; set; } = new();
    public PersonalizationFactorsData PersonalizationFactors { get; set; } = new();
    public string Explanation { get; set; } = "";
    public List<string> RelatedSearches { get; set; } = new();
    public long ProcessingTimeMs { get; set; }
}

// RecommendationItem moved to RecommendationsResults.cs - using that version

/// <summary>
/// Boat data in recommendation
/// </summary>
public class BoatData
{
    public string Title { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public decimal Price { get; set; }
    public decimal Length { get; set; }
    public string Location { get; set; } = "";
    public string Type { get; set; } = "";
    public Dictionary<string, string> Features { get; set; } = new();
}

/// <summary>
/// Market context for recommendations
/// </summary>
public class MarketContextData
{
    public string MarketCondition { get; set; } = "";
    public string PricingTrend { get; set; } = "";
    public decimal DemandLevel { get; set; }
    public decimal SupplyLevel { get; set; }
    public string SeasonalFactors { get; set; } = "";
    public List<string> MarketDrivers { get; set; } = new();
}

/// <summary>
/// Personalization factors used in recommendations
/// </summary>
public class PersonalizationFactorsData
{
    public List<string> UserPreferences { get; set; } = new();
    public List<string> SearchHistory { get; set; } = new();
    public List<string> ViewingPatterns { get; set; } = new();
    public Dictionary<string, decimal> PreferenceWeights { get; set; } = new();
    public string UserProfile { get; set; } = "";
}

// RecommendationReason moved to RecommendationsResults.cs - using that version

// RecommendationMarketAnalysis moved to RecommendationsResults.cs - using that version

public class AdaptiveLearningResults
{
    public bool Success { get; set; }
    public string LearningEventId { get; set; } = "";
    public decimal LearningValue { get; set; }
    public int NewRulesCreated { get; set; }
    public int AdaptationsApplied { get; set; }
    public decimal PerformanceImprovement { get; set; }
    public int PatternsDiscovered { get; set; }
    public int ModelUpdates { get; set; }
    public List<string> Recommendations { get; set; } = new();
    public SessionData SessionData { get; set; } = new();
    public OutcomeData Outcomes { get; set; } = new();
    public PerformanceMetricsData PerformanceMetrics { get; set; } = new();
    public long ProcessingTimeMs { get; set; }
}

public class DecisionResults
{
    public bool Success { get; set; }
    public string DecisionType { get; set; } = "";
    public string RecommendedAction { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public List<string> Reasoning { get; set; } = new();
    public List<AlternativeAction> AlternativeActions { get; set; } = new();
    public ExpectedOutcome ExpectedOutcome { get; set; } = new();
    public RiskAssessmentDto RiskAssessment { get; set; } = new();
    public ImplementationDetails ImplementationDetails { get; set; } = new();
    public long ProcessingTimeMs { get; set; }
}

/// <summary>
/// Alternative action for decision
/// </summary>
public class AlternativeAction
{
    public string Action { get; set; } = "";
    public decimal Confidence { get; set; }
    public string Reasoning { get; set; } = "";
    public decimal EstimatedImpact { get; set; }
}

/// <summary>
/// Expected outcome from decision
/// </summary>
public class ExpectedOutcome
{
    public string Description { get; set; } = "";
    public decimal Probability { get; set; }
    public string Impact { get; set; } = "";
    public Dictionary<string, decimal> Metrics { get; set; } = new();
}

// RiskAssessment moved to IntelligenceResults.cs - using that version

public class RiskFactor
{
    public string RiskType { get; set; } = "";
    public string Description { get; set; } = "";
    public string Severity { get; set; } = "";
    public decimal Probability { get; set; }
    public string Mitigation { get; set; } = "";
}

/// <summary>
/// Implementation details for decision
/// </summary>
public class ImplementationDetails
{
    public List<ImplementationStep> Steps { get; set; } = new();
    public Dictionary<string, string> Configuration { get; set; } = new();
    public int EstimatedTimeMinutes { get; set; }
    public List<string> Prerequisites { get; set; } = new();
}

public class ImplementationStep
{
    public string StepName { get; set; } = "";
    public string Description { get; set; } = "";
    public int Order { get; set; }
    public bool IsRequired { get; set; }
    public Dictionary<string, string> Parameters { get; set; } = new();
}

public class AnalysisError
{
    public string ErrorType { get; set; } = "";
    public string ErrorMessage { get; set; } = "";
    public string ErrorCode { get; set; } = "";
    public string ComponentFailed { get; set; } = "";
    public Dictionary<string, string> ErrorDetails { get; set; } = new();
    public DateTime ErrorTimestamp { get; set; } = DateTime.UtcNow;
}

public class AnalysisExecutionMetadata
{
    public DateTime StartTime { get; set; } = DateTime.UtcNow;
    public DateTime? EndTime { get; set; }
    public string ExecutionEnvironment { get; set; } = "";
    public string Version { get; set; } = "";
    public Dictionary<string, string> SystemInfo { get; set; } = new();
    public List<string> ProcessingSteps { get; set; } = new();
    public Dictionary<string, decimal> PerformanceMetrics { get; set; } = new();
}

/// <summary>
/// Pattern recognition analysis results
/// </summary>
public class PatternRecognitionResults
{
    public bool Success { get; set; }
    public int PatternsDiscovered { get; set; }
    public string AlgorithmUsed { get; set; } = "";
    public long ProcessingTimeMs { get; set; }
    public decimal ConfidenceScore { get; set; }
    public int AnalysisWindowDays { get; set; }
    public int EventsAnalyzed { get; set; }
    public List<PatternRecognitionResultDto> Patterns { get; set; } = new();
    public List<string> PatternCategories { get; set; } = new();
    public List<PatternInsightDto> ActionableInsights { get; set; } = new();
    public Dictionary<string, decimal> PatternStrengthDistribution { get; set; } = new();
    public Dictionary<string, decimal> BusinessImpactAssessment { get; set; } = new();
    public List<PatternImplementationRecommendationDto> ImplementationRecommendations { get; set; } = new();
}

/// <summary>
/// Pattern insight from analysis
/// </summary>
public class PatternInsightDto
{
    public string InsightType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Confidence { get; set; }
    public string Priority { get; set; } = "";
    public List<string> ActionItems { get; set; } = new();
    public Dictionary<string, object> SupportingData { get; set; } = new();
}

/// <summary>
/// Implementation recommendation for patterns
/// </summary>
public class PatternImplementationRecommendationDto
{
    public string RecommendationType { get; set; } = "";
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Priority { get; set; }
    public decimal ExpectedImpact { get; set; }
    public decimal ImplementationEffort { get; set; }
    public List<string> Prerequisites { get; set; } = new();
    public List<string> Steps { get; set; } = new();
    public Dictionary<string, object> Parameters { get; set; } = new();
}