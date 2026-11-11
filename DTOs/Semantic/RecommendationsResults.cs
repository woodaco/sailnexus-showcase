using System.Text.Json;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Strongly-typed recommendations results from Python service callbacks
/// </summary>
public class RecommendationsResults
{
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Whether the recommendation generation completed successfully
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Overall confidence score for the recommendations
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Total processing time for recommendation generation
    /// </summary>
    public long ProcessingTimeMs { get; set; }

    public RecommendationsData Recommendations { get; set; } = new();

    /// <summary>
    /// Error information if generation failed
    /// </summary>
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// Timestamp when the recommendations were generated
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public class RecommendationsData
{
    /// <summary>
    /// Type of recommendations generated
    /// </summary>
    public string RecommendationType { get; set; } = "";

    /// <summary>
    /// Context for recommendations (buyer, seller, investor)
    /// </summary>
    public string RecommendationContext { get; set; } = "";

    /// <summary>
    /// Overall confidence score for all recommendations
    /// </summary>
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Total number of recommendations generated
    /// </summary>
    public int TotalRecommendations { get; set; }

    /// <summary>
    /// Individual recommendation items
    /// </summary>
    public List<RecommendationItem> Recommendations { get; set; } = new();

    /// <summary>
    /// User preferences that influenced recommendations
    /// </summary>
    public RecommendationUserPreferences UserPreferences { get; set; } = new();

    /// <summary>
    /// Personalization factors used in generation
    /// </summary>
    public PersonalizationFactors PersonalizationFactors { get; set; } = new();

    /// <summary>
    /// Market context snapshot from the Python semantic engine. Accepted as
    /// a loose <see cref="JsonElement"/> because the authoritative schema
    /// lives in <c>SailNexus.DTOs.Market.MarketContext</c> on the .NET side;
    /// we preserve Python's payload verbatim for later deserialization when
    /// hydrating recommendation results.
    /// </summary>
    public JsonElement? MarketContext { get; set; }

    /// <summary>
    /// Explanation of how recommendations were generated
    /// </summary>
    public string Explanation { get; set; } = "";

    /// <summary>
    /// Related search suggestions
    /// </summary>
    public List<string> RelatedSearches { get; set; } = new();

    /// <summary>
    /// Recommendation quality metrics
    /// </summary>
    public RecommendationQuality Quality { get; set; } = new();
}

public class RecommendationItem
{
    /// <summary>
    /// Unique identifier for the recommended item
    /// </summary>
    public string ItemId { get; set; } = "";

    /// <summary>
    /// Boat listing ID if linked to a specific listing
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// Boat data for the recommendation
    /// </summary>
    public RecommendationBoatData BoatData { get; set; } = new();

    /// <summary>
    /// Similarity score to user preferences (0.0 - 1.0)
    /// </summary>
    public decimal SimilarityScore { get; set; }

    /// <summary>
    /// Relevance score for user context (0.0 - 1.0)
    /// </summary>
    public decimal RelevanceScore { get; set; }

    /// <summary>
    /// Investment score if applicable (0.0 - 1.0)
    /// </summary>
    public decimal? InvestmentScore { get; set; }

    /// <summary>
    /// Ranking position in recommendation list
    /// </summary>
    public int RankingPosition { get; set; }

    /// <summary>
    /// Market analysis specific to this recommendation
    /// </summary>
    public RecommendationMarketAnalysis MarketAnalysis { get; set; } = new();

    /// <summary>
    /// Reasons why this item was recommended
    /// </summary>
    public List<RecommendationReason> RecommendationReasons { get; set; } = new();

    /// <summary>
    /// Recommendation quality score
    /// </summary>
    public decimal QualityScore { get; set; }

    /// <summary>
    /// User interaction data if available
    /// </summary>
    public RecommendationInteraction? InteractionData { get; set; }
}

public class RecommendationBoatData
{
    public string Title { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public decimal Price { get; set; }
    public decimal LengthOverall { get; set; }
    public string Location { get; set; } = "";
    public string City { get; set; } = "";
    public string State { get; set; } = "";
    public string Country { get; set; } = "";
    public string BoatType { get; set; } = "";
    public string Condition { get; set; } = "";
    public string FuelType { get; set; } = "";
    public string MainImageUrl { get; set; } = "";
    public string SourceUrl { get; set; } = "";
    public Dictionary<string, string> Features { get; set; } = new();
    public Dictionary<string, string> Specifications { get; set; } = new();
    public List<string> ImageUrls { get; set; } = new();
}

public class RecommendationMarketAnalysis
{
    /// <summary>
    /// Market position assessment
    /// </summary>
    public string MarketPosition { get; set; } = "";

    /// <summary>
    /// Price competitiveness score (0.0 - 1.0)
    /// </summary>
    public decimal? PriceCompetitiveness { get; set; }

    /// <summary>
    /// Pricing recommendation for the listing
    /// </summary>
    public string PricingRecommendation { get; set; } = "";

    /// <summary>
    /// Market demand level for this type of boat
    /// </summary>
    public decimal? MarketDemand { get; set; }

    /// <summary>
    /// Assessed seller motivation
    /// </summary>
    public string SellerMotivation { get; set; } = "";

    /// <summary>
    /// Number of days on market
    /// </summary>
    public int? DaysOnMarket { get; set; }

    /// <summary>
    /// Price history analysis
    /// </summary>
    public decimal? PriceHistory { get; set; }

    /// <summary>
    /// Competitive advantages of this listing
    /// </summary>
    public List<string> CompetitiveAdvantages { get; set; } = new();

    /// <summary>
    /// Potential concerns or red flags
    /// </summary>
    public List<string> PotentialConcerns { get; set; } = new();

    /// <summary>
    /// Investment potential assessment
    /// </summary>
    public InvestmentAssessment InvestmentAssessment { get; set; } = new();
}

/// <summary>
/// Investment assessment for recommendation
/// </summary>
public class InvestmentAssessment
{
    public string InvestmentPotential { get; set; } = "";
    public decimal ExpectedAppreciation { get; set; }
    public string TimeHorizon { get; set; } = "";
    public List<string> InvestmentFactors { get; set; } = new();
    public decimal RiskLevel { get; set; }
}

public class RecommendationReason
{
    /// <summary>
    /// Type of reason (preference_match, market_opportunity, etc.)
    /// </summary>
    public string ReasonType { get; set; } = "";

    /// <summary>
    /// Human-readable reason text
    /// </summary>
    public string Reason { get; set; } = "";

    /// <summary>
    /// Weight/importance of this reason (0.0 - 1.0)
    /// </summary>
    public decimal Weight { get; set; }

    /// <summary>
    /// Detailed explanation of the reason
    /// </summary>
    public string Explanation { get; set; } = "";

    /// <summary>
    /// Supporting evidence for the reason
    /// </summary>
    public List<string> SupportingEvidence { get; set; } = new();
}

/// <summary>
/// User interaction data with recommendation
/// </summary>
public class RecommendationInteraction
{
    public bool IsViewed { get; set; }
    public bool IsClicked { get; set; }
    public bool IsLiked { get; set; }
    public bool IsDisliked { get; set; }
    public decimal? UserFeedbackScore { get; set; }
    public DateTime? LastInteractionAt { get; set; }
    public string FeedbackComments { get; set; } = "";
    public Dictionary<string, bool> InteractionFlags { get; set; } = new();
}

/// <summary>
/// Nested user-preference payload carried on Python recommendation callbacks.
/// Distinct from <see cref="SailNexus.Models.Common.UserPreferences"/> (persisted
/// entity) and <see cref="SailNexus.DTOs.Semantic.RecommendationPreferencesDto"/>
/// (request DTO) — this variant mirrors the Python side's nested preference bag.
/// </summary>
public class RecommendationUserPreferences
{
    /// <summary>
    /// Price range preferences
    /// </summary>
    public PricePreferences PricePreferences { get; set; } = new();

    /// <summary>
    /// Boat specifications preferences
    /// </summary>
    public BoatSpecificationPreferences BoatPreferences { get; set; } = new();

    public LocationPreferences LocationPreferences { get; set; } = new();

    /// <summary>
    /// Usage and purpose preferences
    /// </summary>
    public UsagePreferences UsagePreferences { get; set; } = new();

    public FeaturePreferences FeaturePreferences { get; set; } = new();

    /// <summary>
    /// Investment and financial preferences
    /// </summary>
    public InvestmentPreferences InvestmentPreferences { get; set; } = new();
}

/// <summary>
/// Price range preferences
/// </summary>
public class PricePreferences
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public string PricingStrategy { get; set; } = "";
    public string BudgetFlexibility { get; set; } = "";
    public bool ConsiderFinancing { get; set; }
}

public class BoatSpecificationPreferences
{
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public List<string> PreferredMakes { get; set; } = new();
    public List<string> PreferredModels { get; set; } = new();
    public List<string> PreferredTypes { get; set; } = new();
    public List<string> PreferredConditions { get; set; } = new();
    public List<string> PreferredFuelTypes { get; set; } = new();
}

public class LocationPreferences
{
    public List<string> PreferredStates { get; set; } = new();
    public List<string> PreferredCities { get; set; } = new();
    public List<string> PreferredRegions { get; set; } = new();
    public decimal? MaxDistanceFromLocation { get; set; }
    public string PreferredWaterType { get; set; } = "";
    public bool WillingToTravel { get; set; }
}

public class UsagePreferences
{
    public string PrimaryUse { get; set; } = "";
    public List<string> SecondaryUses { get; set; } = new();
    public string ExperienceLevel { get; set; } = "";
    public int? ExpectedUsageDaysPerYear { get; set; }
    public string PreferredWaterType { get; set; } = "";
}

public class FeaturePreferences
{
    public List<string> RequiredFeatures { get; set; } = new();
    public List<string> PreferredFeatures { get; set; } = new();
    public List<string> UnwantedFeatures { get; set; } = new();
    public Dictionary<string, decimal> FeatureImportanceWeights { get; set; } = new();
}

public class InvestmentPreferences
{
    public string InvestmentGoal { get; set; } = "";
    public string TimeHorizon { get; set; } = "";
    public string RiskTolerance { get; set; } = "";
    public bool ConsiderAppreciation { get; set; }
    public bool ConsiderRentalIncome { get; set; }
    public decimal? ExpectedReturn { get; set; }
}

/// <summary>
/// Personalization factors used in recommendations
/// </summary>
public class PersonalizationFactors
{
    /// <summary>
    /// User search history analysis
    /// </summary>
    public List<string> SearchHistory { get; set; } = new();

    /// <summary>
    /// User viewing patterns
    /// </summary>
    public List<string> ViewingPatterns { get; set; } = new();

    /// <summary>
    /// User behavior analysis
    /// </summary>
    public UserBehaviorAnalysis BehaviorAnalysis { get; set; } = new();

    /// <summary>
    /// Preference weights derived from user behavior
    /// </summary>
    public Dictionary<string, decimal> PreferenceWeights { get; set; } = new();

    /// <summary>
    /// User profile classification
    /// </summary>
    public string UserProfile { get; set; } = "";

    /// <summary>
    /// Similarity to other users
    /// </summary>
    public List<SimilarUser> SimilarUsers { get; set; } = new();
}

public class UserBehaviorAnalysis
{
    public string BehaviorPattern { get; set; } = "";
    public string DecisionStyle { get; set; } = "";
    public string Pricesensitivity { get; set; } = "";
    public string TimeInMarket { get; set; } = "";
    public List<string> BehaviorTraits { get; set; } = new();
}

/// <summary>
/// Similar user for collaborative filtering
/// </summary>
public class SimilarUser
{
    public string UserId { get; set; } = "";
    public decimal SimilarityScore { get; set; }
    public List<string> SharedPreferences { get; set; } = new();
    public List<string> RecentActions { get; set; } = new();
}

/// <summary>
/// Recommendation quality metrics
/// </summary>
public class RecommendationQuality
{
    /// <summary>
    /// Overall quality score (0.0 - 1.0)
    /// </summary>
    public decimal OverallQuality { get; set; }

    /// <summary>
    /// Diversity score of recommendations
    /// </summary>
    public decimal DiversityScore { get; set; }

    /// <summary>
    /// Relevance score to user preferences
    /// </summary>
    public decimal RelevanceScore { get; set; }

    /// <summary>
    /// Novelty score (how surprising/new the recommendations are)
    /// </summary>
    public decimal NoveltyScore { get; set; }

    /// <summary>
    /// Coverage score (how well they cover the user's interests)
    /// </summary>
    public decimal CoverageScore { get; set; }

    /// <summary>
    /// Quality assessment breakdown
    /// </summary>
    public QualityBreakdown QualityBreakdown { get; set; } = new();
}

/// <summary>
/// Quality assessment breakdown
/// </summary>
public class QualityBreakdown
{
    public decimal PreferenceMatchScore { get; set; }
    public decimal MarketOpportunityScore { get; set; }
    public decimal DataQualityScore { get; set; }
    public decimal FreshnessScore { get; set; }
    public decimal PriceAccuracyScore { get; set; }
    public List<string> QualityFactors { get; set; } = new();
}