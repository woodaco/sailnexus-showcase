using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents a specific market segment identified by the market intelligence analyzer
/// </summary>
public class MarketSegmentResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the market intelligence result this segment belongs to
    /// </summary>
    public int MarketIntelligenceResultId { get; set; }
    [ForeignKey(nameof(MarketIntelligenceResultId))]
    public virtual MarketIntelligenceResult? MarketIntelligenceResult { get; set; }

    /// <summary>
    /// Segment name or identifier
    /// </summary>
    [MaxLength(200)]
    public string SegmentName { get; set; } = "";

    /// <summary>
    /// Segment type (e.g., by_price, by_size, by_type)
    /// </summary>
    [MaxLength(50)]
    public string SegmentType { get; set; } = "";

    /// <summary>
    /// Description of this market segment
    /// </summary>
    [MaxLength(1000)]
    public string? Description { get; set; }

    /// <summary>
    /// Market size for this segment
    /// </summary>
    public int MarketSize { get; set; }

    /// <summary>
    /// Market share percentage (0.0 - 100.0)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal MarketSharePercentage { get; set; }

    /// <summary>
    /// Average price in this segment
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? AveragePrice { get; set; }

    /// <summary>
    /// Price range - minimum
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? PriceRangeMin { get; set; }

    /// <summary>
    /// Price range - maximum
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal? PriceRangeMax { get; set; }

    /// <summary>
    /// Growth rate as a percentage (-100.0 to 100.0+)
    /// </summary>
    [Column(TypeName = "decimal(6,2)")]
    public decimal? GrowthRate { get; set; }

    /// <summary>
    /// Demand level (Low, Medium, High)
    /// </summary>
    [MaxLength(20)]
    public string? DemandLevel { get; set; }

    /// <summary>
    /// Supply level (Low, Medium, High)
    /// </summary>
    [MaxLength(20)]
    public string? SupplyLevel { get; set; }

    /// <summary>
    /// Competitive intensity (Low, Medium, High)
    /// </summary>
    [MaxLength(20)]
    public string? CompetitiveIntensity { get; set; }

    /// <summary>
    /// Segment score (0.0 - 1.0) representing segment quality/attractiveness
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal SegmentScore { get; set; }

    /// <summary>
    /// Key characteristics of this segment as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? CharacteristicsJson { get; set; }

    /// <summary>
    /// Opportunities in this segment as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? OpportunitiesJson { get; set; }

    /// <summary>
    /// Risks in this segment as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RisksJson { get; set; }

    /// <summary>
    /// Recommendations for this segment as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? RecommendationsJson { get; set; }

    /// <summary>
    /// When this segment analysis was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this segment analysis was performed
    /// </summary>
    public DateTime AnalysisDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Segment metrics as JSON (performance indicators, stats, etc.)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetricsJson { get; set; }

    /// <summary>
    /// Additional segment metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }
}
