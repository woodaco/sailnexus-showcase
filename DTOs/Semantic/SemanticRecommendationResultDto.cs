using SailNexus.DTOs.Market;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic recommendation results
/// </summary>
public class SemanticRecommendationResultDto
{
    public int Id { get; set; }
    public int? UserId { get; set; }
    public int? ScraperRunId { get; set; }
    public int? ScraperId { get; set; }
    public string AnalysisId { get; set; } = "";
    public string RecommendationType { get; set; } = "";
    public string RecommendationContext { get; set; } = "";
    public decimal ConfidenceScore { get; set; }
    public int TotalRecommendations { get; set; }
    public string? Explanation { get; set; }
    public long ProcessingTimeMs { get; set; }
    public bool Success { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// User preferences that influenced recommendations
    /// </summary>
    public RecommendationPreferencesDto UserPreferences { get; set; } = new();

    /// <summary>
    /// Market context for recommendations
    /// </summary>
    public MarketContext MarketContext { get; set; } = new();

    public PersonalizationFactorsDto PersonalizationFactors { get; set; } = new();

    /// <summary>
    /// Related search suggestions
    /// </summary>
    public List<string> RelatedSearches { get; set; } = new();

    public List<SemanticRecommendationItemDto> RecommendationItems { get; set; } = new();
}

/// <summary>
/// DTO for semantic recommendation items
/// </summary>
public class SemanticRecommendationItemDto
{
    public int Id { get; set; }
    public int? BoatListingId { get; set; }
    public string ItemId { get; set; } = "";
    public decimal SimilarityScore { get; set; }
    public decimal RelevanceScore { get; set; }
    public decimal? InvestmentScore { get; set; }
    public int RankingPosition { get; set; }
    public bool IsViewed { get; set; }
    public bool IsClicked { get; set; }
    public bool IsLiked { get; set; }
    public decimal? UserFeedbackScore { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastInteractionAt { get; set; }

    /// <summary>
    /// Boat data (if not linked to a specific listing)
    /// </summary>
    public RecommendationBoatDataDto BoatData { get; set; } = new();

    /// <summary>
    /// Market analysis specific to this recommendation
    /// </summary>
    public RecommendationMarketAnalysisDto? MarketAnalysis { get; set; }

    /// <summary>
    /// Reasons why this item was recommended
    /// </summary>
    public List<RecommendationReasonDto> RecommendationReasons { get; set; } = new();

    /// <summary>
    /// Related boat listing information (if available)
    /// </summary>
    public BoatListingSummaryDto? BoatListing { get; set; }
}

/// <summary>
/// DTO for recommendation-specific market analysis
/// </summary>
public class RecommendationMarketAnalysisDto
{
    public string MarketPosition { get; set; } = "";
    public decimal? PriceCompetitiveness { get; set; }
    public string? PricingRecommendation { get; set; }
    public decimal? MarketDemand { get; set; }
    public string? SellerMotivation { get; set; }
    public int? DaysOnMarket { get; set; }
    public decimal? PriceHistory { get; set; }
    public List<string> CompetitiveAdvantages { get; set; } = new();
    public List<string> PotentialConcerns { get; set; } = new();
}

/// <summary>
/// DTO for recommendation reasons
/// </summary>
public class RecommendationReasonDto
{
    public string ReasonType { get; set; } = "";
    public string Reason { get; set; } = "";
    public decimal Weight { get; set; }
    public string? Explanation { get; set; }
}

/// <summary>
/// Request DTO for creating semantic recommendations
/// </summary>
public class CreateSemanticRecommendationRequest
{
    public int? ScraperRunId { get; set; }
    public int? ScraperId { get; set; }
    public string RecommendationType { get; set; } = "personalized";
    public string RecommendationContext { get; set; } = "buyer";
    public int MaxRecommendations { get; set; } = 10;
    public RecommendationPreferencesDto UserPreferences { get; set; } = new();
    public CreateRecommendationParametersDto AdditionalParameters { get; set; } = new();
}

/// <summary>
/// Request DTO for updating recommendation feedback
/// </summary>
public class UpdateRecommendationFeedbackRequest
{
    public int RecommendationItemId { get; set; }
    public bool? IsViewed { get; set; }
    public bool? IsClicked { get; set; }
    public bool? IsLiked { get; set; }
    public decimal? UserFeedbackScore { get; set; }
    public string? FeedbackComments { get; set; }
}

/// <summary>
/// Response DTO for recommendation statistics
/// </summary>
public class RecommendationStatisticsDto
{
    public int TotalRecommendations { get; set; }
    public int ViewedRecommendations { get; set; }
    public int ClickedRecommendations { get; set; }
    public int LikedRecommendations { get; set; }
    public decimal ClickThroughRate { get; set; }
    public decimal LikeRate { get; set; }
    public decimal AverageRelevanceScore { get; set; }
    public decimal AverageUserFeedbackScore { get; set; }
    public RecommendationTypeBreakdownDto RecommendationTypeBreakdown { get; set; } = new();
    public List<TopPerformingRecommendationDto> TopPerformingRecommendations { get; set; } = new();
}

/// <summary>
/// DTO for top performing recommendations
/// </summary>
public class TopPerformingRecommendationDto
{
    public int RecommendationItemId { get; set; }
    public string ItemTitle { get; set; } = "";
    public decimal RelevanceScore { get; set; }
    public decimal? UserFeedbackScore { get; set; }
    public int InteractionCount { get; set; }
    public string RecommendationType { get; set; } = "";
}