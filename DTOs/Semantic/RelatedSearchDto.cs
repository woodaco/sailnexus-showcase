using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Related search suggestions for recommendations
/// </summary>
public class RelatedSearchDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The search query suggestion
    /// </summary>
    public string SearchQuery { get; set; } = "";

    /// <summary>
    /// Search type (category, brand, location, price_range, etc.)
    /// </summary>
    public string SearchType { get; set; } = "";

    /// <summary>
    /// Relevance score to the original query (0.0 - 1.0)
    /// </summary>
    public decimal RelevanceScore { get; set; }

    /// <summary>
    /// Expected number of results for this search
    /// </summary>
    public int ExpectedResultCount { get; set; }

    /// <summary>
    /// Confidence in this search suggestion (0.0 - 1.0)
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Why this search is suggested
    /// </summary>
    public string Reason { get; set; } = "";

    /// <summary>
    /// Category this search belongs to
    /// </summary>
    public string Category { get; set; } = "";

    /// <summary>
    /// Priority ranking for displaying suggestions
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Whether this is a trending search
    /// </summary>
    public bool IsTrending { get; set; }

    /// <summary>
    /// Tags associated with this search
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// Additional search parameters as key-value pairs
    /// </summary>
    public Dictionary<string, string> SearchParameters { get; set; } = new();

    /// <summary>
    /// When this search suggestion was generated
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}