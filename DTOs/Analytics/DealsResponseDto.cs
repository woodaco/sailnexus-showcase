namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Slim deal projection for the analytics Deals tab. Mirrors the
/// frontend's <c>DealSummary</c> shape (see
/// <c>frontend/src/lib/stores/analytics/types.ts</c>).
/// </summary>
public sealed class DealSummaryDto
{
    public int ListingId { get; set; }
    public string Title { get; set; } = string.Empty;
    public decimal DealScore { get; set; }

    /// <summary>
    /// Percent price drop within the last 30 days (negative number for a drop,
    /// e.g. -8.5 = 8.5% reduction). Null when the listing has no price history
    /// in the window or the prior price was zero.
    /// </summary>
    public decimal? PriceDropPercent { get; set; }
}

/// <summary>
/// Canonical payload returned by <c>GET /api/analytics/deals</c>. Powers the
/// Deals tab "Top opportunities" rail.
/// </summary>
public sealed class DealsResponseDto
{
    public List<DealSummaryDto> Deals { get; set; } = new();

    /// <summary>
    /// Server timestamp when the deals snapshot was assembled (UTC, ISO-8601).
    /// </summary>
    public string LastUpdated { get; set; } = string.Empty;
}
