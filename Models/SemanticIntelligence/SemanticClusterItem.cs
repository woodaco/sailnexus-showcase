using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents an individual item within a semantic cluster
/// </summary>
public class SemanticClusterItem
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the semantic cluster this item belongs to
    /// </summary>
    public int SemanticClusterId { get; set; }
    [ForeignKey(nameof(SemanticClusterId))]
    public virtual SemanticCluster? SemanticCluster { get; set; }

    /// <summary>
    /// Reference to the boat listing (if this item represents a listing)
    /// </summary>
    public int? BoatListingId { get; set; }
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    /// <summary>
    /// External ID of the item from the original data source
    /// </summary>
    [MaxLength(200)]
    public string? ExternalItemId { get; set; }

    /// <summary>
    /// Title or name of the clustered item
    /// </summary>
    [MaxLength(300)]
    public string ItemTitle { get; set; } = "";

    /// <summary>
    /// URL of the original item (if applicable)
    /// </summary>
    [MaxLength(500)]
    public string? ItemUrl { get; set; }

    /// <summary>
    /// Similarity score to cluster centroid (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SimilarityScore { get; set; }

    /// <summary>
    /// Distance from cluster centroid
    /// </summary>
    [Column(TypeName = "decimal(10,6)")]
    public decimal? DistanceFromCentroid { get; set; }

    /// <summary>
    /// Whether this item is a representative item for the cluster
    /// </summary>
    public bool IsRepresentative { get; set; } = false;

    /// <summary>
    /// Raw content or features of the item as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ItemContentJson { get; set; }

    /// <summary>
    /// Cluster weight for this item (default 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ClusterWeight { get; set; } = 1.0m;

    /// <summary>
    /// Type of the item in the cluster
    /// </summary>
    [MaxLength(50)]
    public string ItemType { get; set; } = "";

    /// <summary>
    /// Feature vector for this item as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeatureVector { get; set; }

    /// <summary>
    /// Feature vector for this item as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeatureVectorJson { get; set; }

    /// <summary>
    /// When this item was added to the cluster
    /// </summary>
    public DateTime AddedDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this item was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Additional item metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Content hash for deduplication and similarity detection
    /// </summary>
    [MaxLength(64)]
    public string? ContentHash { get; set; }

    /// <summary>
    /// Extracted data from the item as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedData { get; set; }

    /// <summary>
    /// When this item was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Quality score for this cluster item (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal QualityScore { get; set; } = 0.5m;

    /// <summary>
    /// Flags this row as the primary cluster assignment for the linked
    /// BoatListing — i.e. the row consumed by /api/marketmap/boats/{id}/segment.
    /// Maintained atomically when the active analysis pointer flips: exactly
    /// one IsPrimary=true row per BoatListingId. Boats can transiently appear
    /// in multiple analyses; this flag is the canonical pointer.
    /// </summary>
    public bool IsPrimary { get; set; } = false;

    /// <summary>
    /// Price residual relative to cluster centroid (centroid_median - listing_price).
    /// Positive = underpriced (potential deal). Cached on write so the
    /// "best deals" list is an indexed sort, not a per-request computation.
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? PriceResidual { get; set; }

    /// <summary>
    /// Admin-marked outlier flag. Excluded from cluster coherence and
    /// centroid recomputation; rendered with an outlier badge in the
    /// members table.
    /// </summary>
    public bool IsOutlier { get; set; } = false;
}
