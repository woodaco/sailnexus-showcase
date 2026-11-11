namespace SailNexus.Services.Analytics;

/// <summary>
/// Engagement and conversion signal aggregation policy used by
/// <see cref="SailNexus.Jobs.ListingDemandSnapshotJob"/> to compute
/// <c>EngagementScore</c> and <c>ConversionScore</c> rollups for each
/// active listing. Extracted out of the job body (W7-11) so the per-signal
/// weighting is named, testable, and documented in one place.
///
/// <para>
/// Two scores share one source-of-truth signal set: monthly views, favorites,
/// inquiries, showings, and financing requests. <c>EngagementScore</c> mixes
/// the soft signals (views + favorites); <c>ConversionScore</c> mixes the
/// hard signals (inquiries + showings + financing). Both are 0-100, soft-capped.
/// </para>
/// </summary>
public interface IDemandScoringPolicy
{
    /// <summary>
    /// Aggregates the engagement signals (views + favorites) into a 0-100 score.
    /// </summary>
    decimal CalculateEngagementScore(DemandSignals signals);

    /// <summary>
    /// Aggregates the conversion signals (inquiries + showings + financing)
    /// into a 0-100 score.
    /// </summary>
    decimal CalculateConversionScore(DemandSignals signals);
}

/// <summary>
/// Raw demand inputs for a single listing over the rolling 30-day window.
/// Counts are non-negative; missing signals are 0, not null.
/// </summary>
public sealed record DemandSignals(
    int MonthlyViews,
    int MonthlyFavorites,
    int MonthlyInquiries,
    int MonthlyShowings,
    int MonthlyFinancingInquiries);

/// <summary>
/// Default scoring policy. Weights are documented per-component below; tune
/// here, not in callers, so every consumer (snapshot job, ad-hoc analyzers,
/// tests) stays in sync.
/// </summary>
public sealed class DemandScoringPolicy : IDemandScoringPolicy
{
    // --- Engagement weights ---

    /// <summary>
    /// Per-favorite multiplier in the engagement formula. A favorite is a
    /// stronger interest signal than a single view, so it counts as ~3 views.
    /// </summary>
    private const decimal FavoriteWeight = 3m;

    /// <summary>
    /// Divisor that scales the raw activity-point sum into the 0-100 band.
    /// A listing collecting ~200 activity points per month tops out at 100;
    /// anything beyond that is clipped by the soft cap.
    /// </summary>
    private const decimal EngagementSoftCapDivisor = 2m;

    // --- Conversion weights ---

    /// <summary>
    /// Per-inquiry weight. A broker inquiry is the lightest "intent to buy"
    /// signal — the user clicked through to ask a question.
    /// </summary>
    private const decimal InquiryWeight = 4m;

    /// <summary>
    /// Per-showing weight. Showings are heavier than inquiries: the user has
    /// committed time + travel.
    /// </summary>
    private const decimal ShowingWeight = 6m;

    /// <summary>
    /// Per-financing-inquiry weight. Financing requests are weaker than
    /// showings (they're often exploratory) but heavier than inquiries
    /// because they involve credit-pull intent.
    /// </summary>
    private const decimal FinancingWeight = 3m;

    /// <summary>
    /// Multiplier applied after summing the weighted conversion signals.
    /// Calibrated so that ~25 raw activity points per month maps to 100;
    /// the soft cap clips above that.
    /// </summary>
    private const decimal ConversionAmplifier = 4m;

    private const decimal ScoreUpperBound = 100m;

    public decimal CalculateEngagementScore(DemandSignals signals)
    {
        var raw = ((decimal)signals.MonthlyViews + signals.MonthlyFavorites * FavoriteWeight)
                  / EngagementSoftCapDivisor;
        return Math.Min(ScoreUpperBound, raw);
    }

    public decimal CalculateConversionScore(DemandSignals signals)
    {
        var raw = signals.MonthlyInquiries * InquiryWeight
                  + signals.MonthlyShowings * ShowingWeight
                  + signals.MonthlyFinancingInquiries * FinancingWeight;
        return Math.Min(ScoreUpperBound, raw * ConversionAmplifier);
    }
}
