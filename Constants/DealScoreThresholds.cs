namespace SailNexus.Constants;

/// <summary>
/// Canonical deal-score buckets shared by the backend deal-analysis pipeline
/// and the frontend filters/badges. Higher scores = better deals.
/// Keep this list ordered ascending by <see cref="DealScoreThreshold.Value"/>;
/// the API exposes it as-is to the SPA.
/// </summary>
public static class DealScoreThresholds
{
    /// <summary>"Great Deal" minimum score — used by SearchFilterService and BoatCard badge.</summary>
    public const decimal GreatDealMin = 70m;

    /// <summary>"Good Deal" / "Good Value" minimum score.</summary>
    public const decimal GoodDealMin = 60m;

    /// <summary>"Any Deal" minimum score — also drives the BoatCard "Good Value" badge.</summary>
    public const decimal AnyDealMin = 50m;

    /// <summary>"Excellent Deal" minimum score.</summary>
    public const decimal ExcellentDealMin = 80m;

    /// <summary>"Amazing Deal" minimum score.</summary>
    public const decimal AmazingDealMin = 90m;

    /// <summary>
    /// Ordered bucket list (ascending by score) exposed to the SPA. Each entry
    /// drives both a filter dropdown choice and an optional badge color.
    /// </summary>
    public static readonly IReadOnlyList<DealScoreThreshold> Buckets =
    [
        new(0,  "Any score",            null,       null),
        new(50, "50+ (Any Deal)",       "Good Value", "green"),
        new(60, "60+ (Good Deal)",      "Good Deal",  "emerald"),
        new(70, "70+ (Great Deal)",     "Great Deal", "amber"),
        new(80, "80+ (Excellent Deal)", "Excellent",  "orange"),
        new(90, "90+ (Amazing Deal)",   "Amazing",    "rose"),
    ];
}

/// <summary>Single deal-score bucket as exposed to API consumers.</summary>
public sealed record DealScoreThreshold(int Value, string Label, string? BadgeLabel, string? Color);
