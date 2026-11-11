using System.Text.Json.Serialization;
using SailNexus.DTOs.Semantic;

namespace SailNexus.Services.Semantic;

/// <summary>
/// Collaborative filtering statistics from Python service.
/// </summary>
public class CollaborativeFilteringStats
{
    public int TotalUsers { get; set; }
    public int TotalItems { get; set; }
    public int TotalInteractions { get; set; }
    public int ActiveUsers { get; set; }
    public int UsersWithRejections { get; set; }
    public bool MatrixAvailable { get; set; }
    public DateTime? MatrixLastBuilt { get; set; }
    public DateTime? LastSync { get; set; }
    public int SyncCount { get; set; }
    public int[]? MatrixShape { get; set; }
    public int? MatrixNonZeroElements { get; set; }
}

/// <summary>
/// Request DTO for Python semantic recommendations.
/// </summary>
public class PythonSemanticRecommendationsRequest
{
    public string RecommendationType { get; set; } = "personalized";
    public string Context { get; set; } = "buyer";
    public int MaxRecommendations { get; set; } = 10;
    public RecommendationPreferencesDto? Preferences { get; set; }
    public List<int>? RecentlyViewedBoatIds { get; set; }
    public List<int>? FavoritedBoatIds { get; set; }
}

/// <summary>
/// Response DTO for Python semantic recommendations.
/// </summary>
public class PythonSemanticRecommendationsResponse
{
    public bool Success { get; set; }
    public decimal ConfidenceScore { get; set; }
    public List<PythonRecommendationItem> Recommendations { get; set; } = new();
    public string? Explanation { get; set; }
    public PythonMarketContext? MarketContext { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Individual recommendation item from Python service.
/// </summary>
public class PythonRecommendationItem
{
    public int BoatId { get; set; }
    public decimal SimilarityScore { get; set; }
    public decimal RelevanceScore { get; set; }
    public decimal? InvestmentScore { get; set; }
    public List<string> RecommendationReasons { get; set; } = new();
    public Dictionary<string, object>? BoatData { get; set; }
}

/// <summary>
/// Market context from Python semantic analysis.
/// </summary>
public class PythonMarketContext
{
    public string MarketCondition { get; set; } = "";
    public string PricingTrend { get; set; } = "";
    public decimal DemandLevel { get; set; }
    public decimal SupplyLevel { get; set; }
    public string SeasonalFactors { get; set; } = "";
}

/// <summary>
/// Python semantic search filters.
/// </summary>
public class PythonSemanticSearchFilters
{
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public int? MinYear { get; set; }
    public int? MaxYear { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public List<string>? Makes { get; set; }
    public List<string>? BoatTypes { get; set; }
    public List<string>? States { get; set; }
    public string? Condition { get; set; }
}

/// <summary>
/// Python semantic search response.
///
/// Note: <c>Query</c> is <c>[JsonIgnore]</c>d because the Python endpoint
/// returns <c>query</c> as a nested object <c>{text, mode, context}</c> (see
/// <c>scraper_service/semantic/semantic_search_recommendation_engine.py</c>
/// response shape), which cannot deserialize into <c>string</c>. The
/// client (<see cref="SemanticSearchClient.SemanticSearchAsync"/>)
/// populates this field from the input query after deserialization so
/// downstream callers still see the echoed query text.
/// </summary>
public class PythonSemanticSearchResponse
{
    public bool Success { get; set; }

    [JsonIgnore]
    public string Query { get; set; } = "";

    public List<PythonSearchResultItem> Results { get; set; } = new();
    public int TotalResults { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Individual search result from Python service.
/// </summary>
public class PythonSearchResultItem
{
    public int BoatId { get; set; }
    public decimal SimilarityScore { get; set; }
    public string Title { get; set; } = "";
    public decimal Price { get; set; }
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; }
    public string Location { get; set; } = "";
    public string? ImageUrl { get; set; }
}

/// <summary>
/// Investment analysis from Python semantic engine.
/// </summary>
public class PythonInvestmentAnalysis
{
    public bool Success { get; set; }
    public int BoatId { get; set; }
    public decimal InvestmentScore { get; set; }
    public decimal RiskLevel { get; set; }
    public decimal ExpectedAppreciation { get; set; }
    public string TimeHorizon { get; set; } = "";
    public string MarketPosition { get; set; } = "";
    public List<string> InvestmentFactors { get; set; } = new();
    public List<string> Risks { get; set; } = new();
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Query item for batch similarity search.
/// </summary>
public class PythonBatchSimilarQuery
{
    public string QueryText { get; set; } = "";
    public Dictionary<string, object>? Filters { get; set; }
    public int Limit { get; set; } = 5;
}

/// <summary>
/// Result of a single batch similarity query.
/// </summary>
public class PythonBatchSimilarResult
{
    public string QueryText { get; set; } = "";
    public bool Success { get; set; }
    public List<PythonSearchResultItem> Results { get; set; } = new();
    public int Count { get; set; }
    public string? Error { get; set; }
}

/// <summary>
/// Response for semantic similarity between two boats.
/// </summary>
public class PythonSemanticSimilarityResponse
{
    public bool Success { get; set; }
    public int BoatId1 { get; set; }
    public int BoatId2 { get; set; }
    public decimal SimilarityScore { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Embedding health check response.
/// </summary>
public class PythonEmbeddingHealthResponse
{
    public bool Success { get; set; }
    public bool Healthy { get; set; }
    public string Status { get; set; } = "";
    public string Mode { get; set; } = "";
    public string EmbeddingModel { get; set; } = "";
    public int EmbeddingDimension { get; set; }
    public bool CollectionExists { get; set; }
    public bool CollectionDimensionMatch { get; set; }
    public int CollectionPointCount { get; set; }
    public int ExpectedDimension { get; set; }
    public int ActualDimension { get; set; }
    public Dictionary<string, object>? Collections { get; set; }
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Response from vector collection reindexing.
/// </summary>
public class PythonReindexResponse
{
    public bool Success { get; set; }
    public string Action { get; set; } = "";
    public string Message { get; set; } = "";
    public int PointsLost { get; set; }
    public int NewDimension { get; set; }
    public string? Model { get; set; }
    public string? ErrorMessage { get; set; }
}
