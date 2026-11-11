using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

/// <summary>
/// Stores comparable boat analysis for market pricing
/// Links similar boats to help with pricing analysis
/// </summary>
public class MarketComparable
{
    /// <summary>
    /// The boat listing being analyzed
    /// </summary>
    public int BoatListingId { get; set; }

    /// <summary>
    /// The comparable boat listing
    /// </summary>
    public int ComparableListingId { get; set; }

    /// <summary>
    /// Algorithmic similarity score (0-100)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal SimilarityScore { get; set; }

    /// <summary>
    /// JSON object describing comparison factors
    /// e.g., {"length_match": 95, "year_match": 80, "make_model_match": 100}
    /// </summary>
    [Column(TypeName = "ntext")]
    public string? ComparisonFactors { get; set; }

    /// <summary>
    /// Price difference: negative means comparable is cheaper
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal PriceDifference { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? PricePerFootDifference { get; set; }

    /// <summary>
    /// When this comparison was calculated
    /// </summary>
    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Algorithm version used for comparison
    /// </summary>
    [MaxLength(20)]
    public string? AlgorithmVersion { get; set; } = "1.0";

    /// <summary>
    /// Whether this comparable is still valid (both listings active)
    /// </summary>
    public bool IsValid { get; set; } = true;

    // Navigation Properties
    public virtual BoatListing BoatListing { get; set; } = null!;
    public virtual BoatListing ComparableListing { get; set; } = null!;
}
