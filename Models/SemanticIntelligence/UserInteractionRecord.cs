using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Persisted user interaction record for collaborative filtering.
/// This replaces the in-memory UserInteractionData in Python.
/// </summary>
public class UserInteractionRecord
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The user who performed the interaction
    /// </summary>
    public int UserId { get; set; }
    [ForeignKey(nameof(UserId))]
    public virtual User? User { get; set; }

    /// <summary>
    /// The boat listing involved in the interaction
    /// </summary>
    public int BoatListingId { get; set; }
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    /// <summary>
    /// Type of interaction (click, like, view, dislike, impression, etc.)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string InteractionType { get; set; } = "";

    /// <summary>
    /// Calculated interaction score for collaborative filtering
    /// Positive for likes, negative for dislikes
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal InteractionScore { get; set; }

    /// <summary>
    /// When the interaction occurred
    /// </summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Optional reference to recommendation item if this came from a recommendation
    /// </summary>
    public int? RecommendationItemId { get; set; }
    [ForeignKey(nameof(RecommendationItemId))]
    public virtual SemanticRecommendationItem? RecommendationItem { get; set; }

    /// <summary>
    /// Source of the interaction (e.g., "recommendation_page", "search", "comparison")
    /// </summary>
    [MaxLength(100)]
    public string? Source { get; set; }

    /// <summary>
    /// Session ID for grouping interactions
    /// </summary>
    [MaxLength(100)]
    public string? SessionId { get; set; }

    /// <summary>
    /// Additional metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }
}
