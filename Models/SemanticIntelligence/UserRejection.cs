using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Tracks user rejections of recommendations for adaptive learning.
/// Persisted to database to maintain learning data across service restarts.
/// </summary>
public class UserRejection
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The user who rejected the recommendation
    /// </summary>
    public int UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    /// <summary>
    /// The rejected boat listing
    /// </summary>
    public int BoatListingId { get; set; }
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    /// <summary>
    /// Optional reference to the recommendation item that was rejected
    /// </summary>
    public int? RecommendationItemId { get; set; }
    [ForeignKey(nameof(RecommendationItemId))]
    public virtual SemanticRecommendationItem? RecommendationItem { get; set; }

    /// <summary>
    /// Reason for rejection (optional user feedback)
    /// </summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>
    /// Category of rejection for pattern analysis
    /// (e.g., "price", "location", "style", "size", "other")
    /// </summary>
    [MaxLength(50)]
    public string? RejectionCategory { get; set; }

    /// <summary>
    /// When the rejection occurred
    /// </summary>
    public DateTime RejectedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether this rejection has been processed by the learning system
    /// </summary>
    public bool IsProcessed { get; set; } = false;

    /// <summary>
    /// When the rejection was processed by the learning system
    /// </summary>
    public DateTime? ProcessedAt { get; set; }

    /// <summary>
    /// Source of the rejection (e.g., "recommendation_page", "comparison", "detail_view")
    /// </summary>
    [MaxLength(100)]
    public string? Source { get; set; }

    /// <summary>
    /// Additional metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }
}
