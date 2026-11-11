using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Bound to <c>[FromQuery]</c> on GET /api/marketmap/segments. All fields are
/// optional and applied conjunctively. <see cref="Page"/> is 1-based.
/// </summary>
public sealed class SegmentSearchQuery
{
    /// <summary>Free-text match against cluster Label + KeyThemes.</summary>
    [MaxLength(120)]
    public string? SearchTerm { get; set; }

    /// <summary>Filter by computed market category (e.g. "Coastal Cruiser").</summary>
    [MaxLength(100)]
    public string? MarketCategory { get; set; }

    /// <summary>Minimum cluster coherence (0.0 - 1.0).</summary>
    [Range(0.0, 1.0)]
    public decimal? MinCoherence { get; set; }

    /// <summary>Minimum number of boats in the cluster.</summary>
    [Range(0, int.MaxValue)]
    public int? MinSize { get; set; }

    /// <summary>Filter clusters whose median centroid price is at least this.</summary>
    [Range(0.0, 100_000_000.0)]
    public decimal? MinCentroidPrice { get; set; }

    /// <summary>Filter clusters whose median centroid price is at most this.</summary>
    [Range(0.0, 100_000_000.0)]
    public decimal? MaxCentroidPrice { get; set; }

    /// <summary>
    /// W7-8: only return clusters with at least this many outliers (items whose
    /// PriceResidual &gt; 0 — i.e. listings priced below the cluster centroid).
    /// Useful for surfacing segments rich in underpriced opportunities.
    /// </summary>
    [Range(0, int.MaxValue)]
    public int? OutlierCountMin { get; set; }

    /// <summary>
    /// W7-8: when true, only return clusters that have at least one item
    /// flagged <c>IsRepresentative</c>. Excludes degenerate clusters that
    /// the labeler couldn't summarize.
    /// </summary>
    public bool IsRepresentativeOnly { get; set; }

    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;

    [Range(1, 200)]
    public int PageSize { get; set; } = 50;
}
