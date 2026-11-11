using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Stores semantic recommendation results from the recommendation engine
/// </summary>
public class SemanticRecommendationResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the user this recommendation was generated for (for personalized recommendations)
    /// </summary>
    public int? UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public virtual SailNexus.Models.User? User { get; set; }

    /// <summary>
    /// Reference to the scraper run that generated these recommendations (optional for user-specific recommendations)
    /// </summary>
    public int? ScraperRunId { get; set; }
    [ForeignKey(nameof(ScraperRunId))]
    public virtual ScraperRun? ScraperRun { get; set; }

    /// <summary>
    /// ID of the scraper configuration that was used (optional for user-specific recommendations)
    /// </summary>
    public int? ScraperId { get; set; }
    [ForeignKey(nameof(ScraperId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>
    /// Analysis ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Type of recommendations generated
    /// </summary>
    public RecommendationType RecommendationType { get; set; }

    /// <summary>
    /// Context for the recommendations (buyer, seller, investor)
    /// </summary>
    [MaxLength(50)]
    public string RecommendationContext { get; set; } = "";

    /// <summary>
    /// Overall confidence score of recommendations (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Total number of recommendations generated
    /// </summary>
    public int TotalRecommendations { get; set; }

    /// <summary>
    /// Explanation of how recommendations were generated
    /// </summary>
    [Column(TypeName = "text")]
    public string? Explanation { get; set; }

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Whether the recommendation generation was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// Error message if recommendation failed
    /// </summary>
    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// When the recommendations were created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Snapshot of PersonalizationFactorsDto at generation time (JSON,
    /// provided by the Python semantic engine callback). Represents the
    /// model's own view of the user at the moment recommendations were
    /// computed — preserved for explainability even as live user state
    /// drifts.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? PersonalizationFactorsSnapshot { get; set; }

    /// <summary>
    /// Snapshot of the MarketContext at generation time (JSON). Anchors
    /// each recommendation result to the market conditions that produced
    /// it so we can show "this was generated when segment X was hot" even
    /// later.
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MarketContextSnapshot { get; set; }

    public virtual ICollection<SemanticRecommendationItem> RecommendationItems { get; set; } = new List<SemanticRecommendationItem>();
}

/// <summary>
/// Types of semantic recommendations
/// </summary>
public enum RecommendationType
{
    Personalized = 0,
    Similar = 1,
    Trending = 2,
    BestValue = 3,
    Investment = 4,
    Seasonal = 5,
    MarketBased = 6
}
