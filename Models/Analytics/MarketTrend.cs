using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

/// <summary>
/// Market trend data for specific boat makes/models
/// Tracks pricing and inventory trends over time
/// </summary>
public class MarketTrend
{
    public int Id { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Make { get; set; }

    [Required]
    [MaxLength(100)]
    public required string Model { get; set; }

    /// <summary>
    /// Year range for trend (e.g., 2000-2010)
    /// Null means all years
    /// </summary>
    [MaxLength(20)]
    public string? YearRange { get; set; }

    /// <summary>
    /// Length range in feet (e.g., "30-40")
    /// </summary>
    [MaxLength(20)]
    public string? LengthRange { get; set; }

    /// <summary>
    /// Geographic region for trend
    /// </summary>
    [MaxLength(100)]
    public string? Region { get; set; }

    // Market Metrics
    [Column(TypeName = "decimal(12,2)")]
    public decimal AveragePrice { get; set; }

    [Column(TypeName = "decimal(12,2)")]
    public decimal MedianPrice { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal AveragePricePerFoot { get; set; }

    /// <summary>
    /// Minimum price in this trend period
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal MinPrice { get; set; }

    /// <summary>
    /// Maximum price in this trend period
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal MaxPrice { get; set; }

    /// <summary>
    /// Price change from previous period (percentage)
    /// </summary>
    [Column(TypeName = "decimal(6,2)")]
    public decimal PriceChangePercent { get; set; }

    /// <summary>
    /// Price change in absolute dollars
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal PriceChangeAmount { get; set; }

    /// <summary>
    /// Number of active listings
    /// </summary>
    public int ActiveListingCount { get; set; }

    /// <summary>
    /// Number of listings sold in period
    /// </summary>
    public int SoldListingCount { get; set; }

    /// <summary>
    /// Average days on market for sold boats
    /// </summary>
    public int AverageDaysOnMarket { get; set; }

    /// <summary>
    /// Inventory velocity (sold/active ratio)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal InventoryVelocity { get; set; }

    /// <summary>
    /// Price volatility (standard deviation of prices)
    /// </summary>
    [Column(TypeName = "decimal(12,2)")]
    public decimal PriceVolatility { get; set; }

    /// <summary>
    /// Market demand indicator (0-100)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal DemandScore { get; set; }

    /// <summary>
    /// Canonical hash of the segment filters (make/model/length/region bucket)
    /// matching <see cref="Services.Market.MarketSegmentKey"/>. Drives cache
    /// lookups between the live calculator and the aggregation job.
    /// </summary>
    [MaxLength(64)]
    public string? SegmentKey { get; set; }

    /// <summary>
    /// Date this trend analysis was calculated
    /// </summary>
    public DateTime TrendDate { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Period type: "daily", "weekly", "monthly", "quarterly"
    /// </summary>
    [MaxLength(20)]
    public string PeriodType { get; set; } = "monthly";

    /// <summary>
    /// Start date of the period being analyzed
    /// </summary>
    public DateTime PeriodStart { get; set; }

    /// <summary>
    /// End date of the period being analyzed
    /// </summary>
    public DateTime PeriodEnd { get; set; }

    // Computed Properties
    [NotMapped]
    public string MarketSegment => $"{Make} {Model}";

    [NotMapped]
    public string TrendDirection => PriceChangePercent switch
    {
        > 5 => "Strong Up",
        > 1 => "Up",
        > -1 => "Stable",
        > -5 => "Down",
        _ => "Strong Down"
    };

    [NotMapped]
    public string MarketHealth => DemandScore switch
    {
        >= 80 => "Hot Market",
        >= 60 => "Strong Market",
        >= 40 => "Balanced Market",
        >= 20 => "Slow Market",
        _ => "Cold Market"
    };
}
