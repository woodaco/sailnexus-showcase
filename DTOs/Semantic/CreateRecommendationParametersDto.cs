namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for additional parameters when creating recommendations
/// </summary>
public class CreateRecommendationParametersDto
{
    /// <summary>
    /// Include similar boats
    /// </summary>
    public bool IncludeSimilar { get; set; } = true;

    /// <summary>
    /// Include recently reduced boats
    /// </summary>
    public bool IncludeRecentlyReduced { get; set; } = true;

    public bool IncludeNewListings { get; set; } = true;

    /// <summary>
    /// Minimum similarity score threshold
    /// </summary>
    public decimal? MinSimilarityScore { get; set; }

    /// <summary>
    /// Maximum distance in miles
    /// </summary>
    public int? MaxDistanceMiles { get; set; }

    /// <summary>
    /// Sort order (relevance, price_asc, price_desc, newest, oldest)
    /// </summary>
    public string SortOrder { get; set; } = "relevance";

    public bool IncludeInvestmentAnalysis { get; set; } = false;

    public bool IncludeMarketComparison { get; set; } = true;

    public List<string> FocusCategories { get; set; } = new();

    public List<string> ExcludeCategories { get; set; } = new();

    /// <summary>
    /// Custom scoring weights
    /// </summary>
    public ScoringWeightsDto ScoringWeights { get; set; } = new();
}

/// <summary>
/// DTO for custom scoring weights
/// </summary>
public class ScoringWeightsDto
{
    public decimal PriceWeight { get; set; } = 1.0m;
    public decimal LocationWeight { get; set; } = 1.0m;
    public decimal ConditionWeight { get; set; } = 1.0m;
    public decimal AgeWeight { get; set; } = 1.0m;
    public decimal SizeWeight { get; set; } = 1.0m;
    public decimal FeaturesWeight { get; set; } = 1.0m;
}