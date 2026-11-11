using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Stores computed boat-to-boat similarity scores for collaborative filtering.
/// Combines interaction-based similarity (users who viewed X also viewed Y) with
/// content-based similarity (similar specs, features). Used for item-based recommendations.
/// </summary>
public class BoatSimilarityScore
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// First boat in the similarity pair (always the lower ID for consistency)
    /// </summary>
    public int BoatListingId1 { get; set; }
    [ForeignKey(nameof(BoatListingId1))]
    public virtual BoatListing? BoatListing1 { get; set; }

    /// <summary>
    /// Second boat in the similarity pair (always the higher ID for consistency)
    /// </summary>
    public int BoatListingId2 { get; set; }
    [ForeignKey(nameof(BoatListingId2))]
    public virtual BoatListing? BoatListing2 { get; set; }

    /// <summary>
    /// Interaction-based similarity: how often users view/like both boats (0.0 to 1.0)
    /// Based on co-occurrence in user interaction patterns.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal InteractionSimilarity { get; set; }

    /// <summary>
    /// Content-based similarity: how similar the boat specs/features are (0.0 to 1.0)
    /// Based on make, model, year, length, price range, etc.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ContentSimilarity { get; set; }

    /// <summary>
    /// Combined similarity score (weighted combination of interaction and content)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal CombinedSimilarity { get; set; }

    /// <summary>
    /// Number of users who have interacted with both boats
    /// Higher values indicate more reliable interaction similarity
    /// </summary>
    public int CoViewCount { get; set; }

    /// <summary>
    /// When this similarity score was computed
    /// </summary>
    public DateTime LastCalculated { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Whether this record is still considered valid (boats may be delisted)
    /// </summary>
    public bool IsActive { get; set; } = true;
}
