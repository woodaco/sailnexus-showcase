using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Representative items from a semantic cluster
/// </summary>
public class ClusterRepresentativeItemDto
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Cluster identifier this item represents
    /// </summary>
    public string ClusterId { get; set; } = "";

    /// <summary>
    /// Original item identifier
    /// </summary>
    public string ItemId { get; set; } = "";

    /// <summary>
    /// Type of item (listing, product, document, etc.)
    /// </summary>
    public string ItemType { get; set; } = "";

    /// <summary>
    /// Title or name of the item
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Description of the item
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// URL or reference to the original item
    /// </summary>
    public string? ItemUrl { get; set; }

    /// <summary>
    /// Representativeness score (0.0 - 1.0)
    /// </summary>
    public decimal RepresentativenessScore { get; set; }

    /// <summary>
    /// Distance from cluster centroid
    /// </summary>
    public decimal DistanceFromCentroid { get; set; }

    /// <summary>
    /// Similarity to other items in cluster (average)
    /// </summary>
    public decimal IntraClusterSimilarity { get; set; }

    /// <summary>
    /// Uniqueness score within the cluster
    /// </summary>
    public decimal UniquenessScore { get; set; }

    /// <summary>
    /// Quality score of the item
    /// </summary>
    public decimal QualityScore { get; set; }

    /// <summary>
    /// Popularity or engagement score
    /// </summary>
    public decimal PopularityScore { get; set; }

    /// <summary>
    /// Relevance score to cluster theme
    /// </summary>
    public decimal RelevanceScore { get; set; }

    /// <summary>
    /// Why this item was selected as representative
    /// </summary>
    public string SelectionReason { get; set; } = "";

    /// <summary>
    /// Key features that make this item representative
    /// </summary>
    public List<string> KeyRepresentativeFeatures { get; set; } = new();

    /// <summary>
    /// Categories this item belongs to
    /// </summary>
    public List<string> Categories { get; set; } = new();

    /// <summary>
    /// Tags associated with this item
    /// </summary>
    public List<string> Tags { get; set; } = new();

    /// <summary>
    /// Item attributes as key-value pairs
    /// </summary>
    public Dictionary<string, string> ItemAttributes { get; set; } = new();

    /// <summary>
    /// Numerical features of the item
    /// </summary>
    public Dictionary<string, decimal> NumericalFeatures { get; set; } = new();

    /// <summary>
    /// Text features of the item
    /// </summary>
    public Dictionary<string, string> TextFeatures { get; set; } = new();

    /// <summary>
    /// Metadata about the item
    /// </summary>
    public Dictionary<string, object> ItemMetadata { get; set; } = new();

    /// <summary>
    /// Relationships to other representative items
    /// </summary>
    public List<string> RelatedItems { get; set; } = new();

    /// <summary>
    /// Ranking within the cluster (1 = most representative)
    /// </summary>
    public int Ranking { get; set; }

    /// <summary>
    /// Whether this is the primary representative item
    /// </summary>
    public bool IsPrimary { get; set; }

    /// <summary>
    /// Confidence in the representativeness
    /// </summary>
    public decimal Confidence { get; set; }

    /// <summary>
    /// Source of the item
    /// </summary>
    public string? Source { get; set; }

    /// <summary>
    /// When the item was originally created
    /// </summary>
    public DateTime? ItemCreatedAt { get; set; }

    /// <summary>
    /// When the item was last updated
    /// </summary>
    public DateTime? ItemUpdatedAt { get; set; }

    /// <summary>
    /// When this item was selected as representative
    /// </summary>
    public DateTime SelectedAt { get; set; } = DateTime.UtcNow;
}