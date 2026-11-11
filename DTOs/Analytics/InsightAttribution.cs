namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Provenance / statistical attribution for a <see cref="MarketInsightDto"/>.
/// Every rendered confidence number must be backed by one of these so the UI
/// can show sample size, time window, and computed-at timestamp.
/// </summary>
public class InsightAttribution
{
    /// <summary>
    /// Number of underlying data points used in the computation
    /// (listings, price-history rows, manufacturers, etc.).
    /// </summary>
    public int SampleSize { get; set; }

    /// <summary>
    /// Start of the analysis window (UTC). Null for snapshot-style insights
    /// that aren't bounded to a specific time range.
    /// </summary>
    public DateTime? WindowStart { get; set; }

    /// <summary>
    /// End of the analysis window (UTC). Null for snapshot-style insights.
    /// </summary>
    public DateTime? WindowEnd { get; set; }

    /// <summary>
    /// Coefficient of variation (sigma^2 / mean^2) for the price-trend insight,
    /// or the Herfindahl concentration index for the manufacturers insight.
    /// Higher values lower the confidence score.
    /// </summary>
    public double? VarianceCoeff { get; set; }

    /// <summary>
    /// When the metric was computed (UTC). Distinct from <see cref="MarketInsightDto.GeneratedAt"/>
    /// which may reflect cache/persistence timing.
    /// </summary>
    public DateTime ComputedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Human-readable label of the source of the underlying data
    /// (e.g. "BoatListings + PriceHistories", "MarketIntelligenceResult").
    /// </summary>
    public string Source { get; set; } = string.Empty;
}
