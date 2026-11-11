namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for recommendation type breakdown statistics
/// </summary>
public class RecommendationTypeBreakdownDto
{
    /// <summary>
    /// Personalized recommendations count
    /// </summary>
    public int Personalized { get; set; }

    /// <summary>
    /// Similar boats recommendations count
    /// </summary>
    public int SimilarBoats { get; set; }

    /// <summary>
    /// Investment opportunity recommendations count
    /// </summary>
    public int InvestmentOpportunities { get; set; }

    /// <summary>
    /// Recently reduced recommendations count
    /// </summary>
    public int RecentlyReduced { get; set; }

    /// <summary>
    /// New listings recommendations count
    /// </summary>
    public int NewListings { get; set; }

    /// <summary>
    /// Trending recommendations count
    /// </summary>
    public int Trending { get; set; }

    /// <summary>
    /// Location-based recommendations count
    /// </summary>
    public int LocationBased { get; set; }

    /// <summary>
    /// Price-based recommendations count
    /// </summary>
    public int PriceBased { get; set; }

    /// <summary>
    /// Feature-based recommendations count
    /// </summary>
    public int FeatureBased { get; set; }

    /// <summary>
    /// Other/miscellaneous recommendations count
    /// </summary>
    public int Other { get; set; }
}