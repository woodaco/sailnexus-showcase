namespace SailNexus.DTOs.Boats;

/// <summary>
/// Attribution metadata for a computed score (deal score, price score,
/// liquidity score, etc.). Tells the consumer how confident the score is,
/// which inputs were available, and as-of when the underlying data was
/// observed. Frontend renders this as a tooltip alongside the score number.
/// </summary>
public class ScoreBasis
{
    /// <summary>
    /// Number of underlying observations (e.g. comparable listings, segment
    /// active listing count, price history entries). Used by the frontend to
    /// render confidence badges.
    /// </summary>
    public int SampleSize { get; set; }

    /// <summary>
    /// Canonical <see cref="Services.Market.MarketSegmentKey"/> hash for
    /// the segment used. Null when no segment row was available.
    /// </summary>
    public string? SegmentKey { get; set; }

    /// <summary>
    /// UTC timestamp of the most recent input feeding this score (segment
    /// trend date, latest price history record, etc.). Defaults to
    /// <see cref="DateTime.UtcNow"/> when computed live.
    /// </summary>
    public DateTime AsOfUtc { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Inputs that actually contributed to the score (e.g. "segment",
    /// "priceHistory", "blueWaterRating", "equipment", "comparables").
    /// Lets the UI explain the score in concrete terms.
    /// </summary>
    public List<string> AvailableInputs { get; set; } = new();

    /// <summary>
    /// "Ok" when the score is meaningful, "InsufficientData" when the
    /// computation was forced to skip because we lacked the inputs to
    /// produce a real number. When status is "InsufficientData" the
    /// associated nullable score should be null and the UI should render
    /// a placeholder rather than a misleading value.
    /// </summary>
    public string Status { get; set; } = "Ok";

    /// <summary>
    /// Human-readable reason for an InsufficientData status (e.g.
    /// "no_segment", "insufficient_comparables").
    /// </summary>
    public string? StatusReason { get; set; }
}
