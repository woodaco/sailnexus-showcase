using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents a semantic cluster discovered by the clustering engine
/// </summary>
public class SemanticCluster
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the semantic analysis that created this cluster
    /// </summary>
    public int SemanticAnalysisResultId { get; set; }
    [ForeignKey(nameof(SemanticAnalysisResultId))]
    public virtual SemanticAnalysisResult? SemanticAnalysisResult { get; set; }

    /// <summary>
    /// Cluster ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string ClusterId { get; set; } = "";

    /// <summary>
    /// Human-readable label for the cluster
    /// </summary>
    [MaxLength(200)]
    public string Label { get; set; } = "";

    /// <summary>
    /// Description of what this cluster represents
    /// </summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// Number of items in this cluster
    /// </summary>
    public int Size { get; set; }

    /// <summary>
    /// Coherence score of the cluster (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal CoherenceScore { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? CentroidFeaturesJson { get; set; }

    /// <summary>
    /// Representative items from the cluster as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RepresentativeItemsJson { get; set; }

    /// <summary>
    /// Key themes or topics in this cluster
    /// </summary>
    [MaxLength(500)]
    public string? KeyThemes { get; set; }

    /// <summary>
    /// Market category this cluster represents (if applicable)
    /// </summary>
    [MaxLength(100)]
    public string? MarketCategory { get; set; }

    /// <summary>
    /// Average price range for items in this cluster (if applicable)
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? AveragePriceFrom { get; set; }

    [Column(TypeName = "decimal(12,2)")]
    public decimal? AveragePriceTo { get; set; }

    /// <summary>
    /// When this cluster was discovered
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Additional cluster metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Silhouette score for this cluster (-1.0 to 1.0). Previously buried in
    /// MetadataJson; promoted to a column so the Market Map can sort/filter
    /// without parsing JSON.
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal? SilhouetteScore { get; set; }

    /// <summary>
    /// Which algorithm produced this cluster: "kmeans", "dbscan", "hierarchical",
    /// "semantic_hybrid", "market_based". Was buried in MetadataJson; promoted
    /// so admin queries can group by algorithm without JSON parsing.
    /// </summary>
    [MaxLength(50)]
    public string AlgorithmUsed { get; set; } = "";

    /// <summary>
    /// 10th percentile asking price for items in this cluster. Cached so the
    /// Market Map can render the price-distribution histogram and compute
    /// per-listing price residuals without re-aggregating on every request.
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? CentroidPriceP10 { get; set; }

    /// <summary>50th percentile (median) asking price for items in this cluster.</summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? CentroidPriceP50 { get; set; }

    /// <summary>90th percentile asking price for items in this cluster.</summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? CentroidPriceP90 { get; set; }

    /// <summary>
    /// Monotonically increasing version bumped on each completed re-clustering
    /// run. Lets the active-analysis pointer flip atomically.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// Stable, human-meaningful key for this cluster that survives reclusters
    /// when membership overlap (Jaccard ≥ 0.4) ties a new cluster to a prior
    /// one. Unique within an analysis result. Used by all admin URLs and
    /// recommendation cluster-membership lookups.
    /// </summary>
    [MaxLength(80)]
    public string ClusterKey { get; set; } = "";

    /// <summary>
    /// ClusterKey of the cluster in the previous active analysis whose member
    /// set overlapped most with this one (Jaccard ≥ 0.4). Null for newly-born
    /// clusters. Used to render lineage and evolution views.
    /// </summary>
    [MaxLength(80)]
    public string? ParentClusterKey { get; set; }

    /// <summary>
    /// Id of the analysis run in which this ClusterKey first appeared.
    /// Equals SemanticAnalysisResultId for born-in-this-run clusters,
    /// earlier for inherited keys.
    /// </summary>
    public int? LineageOriginAnalysisId { get; set; }

    /// <summary>
    /// Flag set by an admin when this cluster is essentially noise. Excluded
    /// from quality aggregates and de-emphasized in the UI.
    /// </summary>
    public bool IsOutlier { get; set; } = false;

    /// <summary>
    /// Related cluster items
    /// </summary>
    public virtual ICollection<SemanticClusterItem> Items { get; set; } = new List<SemanticClusterItem>();
}
