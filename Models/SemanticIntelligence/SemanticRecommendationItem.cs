using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents an individual recommendation item
/// </summary>
public class SemanticRecommendationItem
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the recommendation result this item belongs to
    /// </summary>
    public int SemanticRecommendationResultId { get; set; }
    [ForeignKey(nameof(SemanticRecommendationResultId))]
    public virtual SemanticRecommendationResult? SemanticRecommendationResult { get; set; }

    /// <summary>
    /// Reference to the boat listing (if this recommendation is for a listing)
    /// </summary>
    public int? BoatListingId { get; set; }
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    /// <summary>
    /// Item ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string ItemId { get; set; } = "";

    /// <summary>
    /// Boat data as JSON (if not linked to a specific listing)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? BoatDataJson { get; set; }

    /// <summary>
    /// Similarity score to user preferences (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SimilarityScore { get; set; }

    /// <summary>
    /// Relevance score for this recommendation (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal RelevanceScore { get; set; }

    /// <summary>
    /// Investment score if applicable (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal? InvestmentScore { get; set; }

    /// <summary>
    /// Market analysis specific to this recommendation as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MarketAnalysisJson { get; set; }

    /// <summary>
    /// Reasons why this item was recommended as JSON array
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RecommendationReasonsJson { get; set; }

    /// <summary>
    /// Ranking position in the recommendation list (1-based)
    /// </summary>
    public int RankingPosition { get; set; }

    /// <summary>
    /// Whether this recommendation has been viewed by the user
    /// </summary>
    public bool IsViewed { get; set; } = false;

    /// <summary>
    /// Whether the user clicked on this recommendation
    /// </summary>
    public bool IsClicked { get; set; } = false;

    /// <summary>
    /// Whether the user liked/favorited this recommendation
    /// </summary>
    public bool IsLiked { get; set; } = false;

    /// <summary>
    /// User feedback score for this recommendation (-1 to 1)
    /// </summary>
    [Column(TypeName = "decimal(3,2)")]
    public decimal? UserFeedbackScore { get; set; }

    /// <summary>
    /// When this recommendation was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the user last interacted with this recommendation
    /// </summary>
    public DateTime? LastInteractionAt { get; set; }

    /// <summary>
    /// Additional item metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Confidence score for this recommendation (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Reasons for this recommendation as JSON array
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? Reasons { get; set; }

    /// <summary>
    /// User interaction metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? InteractionMetadata { get; set; }

    /// <summary>
    /// Number of times user has interacted with this item
    /// </summary>
    public int InteractionCount { get; set; } = 0;

    /// <summary>
    /// User feedback metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeedbackMetadata { get; set; }

    /// <summary>
    /// Effectiveness score based on user interactions (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal EffectivenessScore { get; set; } = 0.5m;

    /// <summary>
    /// When feedback for this item was sent to the Python learning service.
    /// Null means feedback has not yet been sent.
    /// </summary>
    public DateTime? FeedbackSentAt { get; set; }

    /// <summary>
    /// When this item was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
