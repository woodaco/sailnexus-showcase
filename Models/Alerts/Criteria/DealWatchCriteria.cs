using System.Collections.Generic;

namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.DealWatch"/> (Pro tier).
/// Fires on <c>DealScoreChanged</c> (rising-edge across the threshold) or on
/// <c>ListingCreated</c> where the initial AI enrichment already produced a
/// qualifying score. Replaces legacy type 10 (GreatDeal).
/// </summary>
public sealed class DealWatchCriteria
{
    /// <summary>
    /// Minimum deal score (0–100) — the matcher treats this as the lower
    /// edge. Scores crossing it from below trigger Notable severity.
    /// Scores ≥ 90 + crossing trigger Urgent severity.
    /// </summary>
    public decimal MinDealScore { get; set; }

    /// <summary>
    /// Optional condition score floor (0–100). Useful to filter out
    /// high-deal-but-poor-condition listings.
    /// </summary>
    public decimal? MinConditionScore { get; set; }

    /// <summary>
    /// Market position filter. Acceptable values: <c>"undervalued"</c>,
    /// <c>"fair"</c>, <c>"any"</c>. Null = <c>"any"</c>.
    /// </summary>
    public string? MarketPosition { get; set; }

    // ===== Optional scope narrowing =====
    // Deal hunters can scope DealWatch to a subset of the market rather than
    // being pinged on every boat type. All fields AND together.

    public List<string>? BoatTypes { get; set; }
    public decimal? MinPrice { get; set; }
    public decimal? MaxPrice { get; set; }
    public decimal? MinLength { get; set; }
    public decimal? MaxLength { get; set; }
    public List<string>? Locations { get; set; }
}
