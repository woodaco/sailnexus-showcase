using System.Text.Json.Serialization;

namespace SailNexus.Models.Alerts.Criteria;

/// <summary>
/// Criteria shape for <see cref="AlertSubscriptionKind.MarketWatch"/> (Pro tier).
/// Receives <c>MarketSegmentAggregated</c> events produced by the
/// <c>MarketTrendAggregationJob</c> and fires when the configured price /
/// inventory thresholds are crossed for the subscriber's chosen segment and
/// rolling window.
/// </summary>
public sealed class MarketWatchCriteria
{
    /// <summary>
    /// Targets a market segment by canonical <c>SegmentKey</c> (computed by
    /// <c>MarketSegmentKey.Compute</c>). Cluster-based targeting is not
    /// supported in this round — the aggregation job emits segment-keyed
    /// events only.
    /// </summary>
    public MarketTarget Target { get; set; } = null!;

    /// <summary>
    /// Fire when the segment's median price moves by this percentage
    /// (either direction) over the <see cref="AggregationWindow"/>.
    /// </summary>
    public decimal PriceMovementThresholdPct { get; set; }

    /// <summary>
    /// Fire when the segment's active-listing inventory changes by this
    /// percentage over the window. Detects supply shocks.
    /// </summary>
    public decimal InventoryMovementThresholdPct { get; set; }

    /// <summary>
    /// Aggregation lookback window. Accepts <c>"30d"</c> or <c>"90d"</c> —
    /// matches the two windows the <c>MarketTrendAggregationJob</c> produces.
    /// </summary>
    public string AggregationWindow { get; set; } = "30d";
}

/// <summary>
/// Discriminated union for a MarketWatch target. Currently only segment-keyed
/// targets are supported; cluster targeting will be re-introduced when a
/// matching per-cluster aggregation pipeline exists.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "$type")]
[JsonDerivedType(typeof(SegmentMarketTarget), "segment")]
public abstract class MarketTarget
{
}

/// <summary>
/// Keyed market segment — e.g. <c>"Beneteau|Oceanis 45|40-45|2015-2020|Europe"</c>.
/// Produced by <c>MarketTrendAggregationJob</c> via
/// <c>MarketSegmentKey.Compute</c> and matched against subscriber segment keys.
/// </summary>
public sealed class SegmentMarketTarget : MarketTarget
{
    public string SegmentKey { get; set; } = "";
}
