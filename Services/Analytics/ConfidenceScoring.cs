namespace SailNexus.Services.Analytics;

/// <summary>
/// Centralized confidence-score calculations for analytics insights. Every
/// insight calculator that emits a 0–100 confidence number must go through
/// one of these helpers so the scoring is uniform, tested, and documented.
/// </summary>
/// <remarks>
/// <para>
/// Three factors compose most confidence scores:
/// </para>
/// <list type="bullet">
///   <item><b>Sample factor</b>: monotonically rises with N, saturating at a reference count.
///   Captures "more data = more trust" with diminishing returns.</item>
///   <item><b>Variance factor</b>: penalizes high dispersion. Coefficient of variation
///   (σ²/μ²) is scale-invariant and appropriate for prices across categories.</item>
///   <item><b>Freshness factor</b>: decays with hours since the latest datapoint,
///   saturating at the decay window (default 168h / 1 week).</item>
/// </list>
/// <para>
/// The product is clamped to [0, 100]. All three factors are bounded in [0.5, 1.0]
/// so a single weak signal can't zero the score; the floor is the point where a
/// human reviewer should step in.
/// </para>
/// </remarks>
public static class ConfidenceScoring
{
    /// <summary>Reference sample size at which the sample factor saturates at 1.0.</summary>
    public const int DefaultSaturationSampleSize = 100;

    /// <summary>Default freshness decay window in hours (1 week).</summary>
    public const double DefaultFreshnessDecayHours = 168.0;

    /// <summary>Floor applied to variance and freshness factors so a single weak signal
    /// can't drive composite confidence to zero.</summary>
    private const double FactorFloor = 0.5;

    /// <summary>Reference total-listings count at which inventory-health size factor saturates.</summary>
    private const double InventorySaturationListings = 500.0;

    /// <summary>Baseline ratio of new listings to total listings used as the inventory-health target.</summary>
    private const double InventoryNewListingsBaselineRatio = 0.10;

    /// <summary>Maximum penalty applied to inventory-health confidence when deviation hits the baseline.</summary>
    private const double InventoryDeviationMaxPenalty = 0.30;

    /// <summary>Minimum inventory-health deviation factor — guards against fully zeroing the score.</summary>
    private const double InventoryDeviationMinFactor = 0.30;

    /// <summary>Multiplier converting fractional factors (0..1) to a 0..100 confidence score.</summary>
    private const double PercentScale = 100.0;

    /// <summary>
    /// Composite confidence: sampleFactor × varianceFactor × freshnessFactor × 100,
    /// clamped to [0, 100].
    /// </summary>
    /// <param name="sampleSize">N — number of data points feeding the insight.</param>
    /// <param name="varianceCoefficient">σ²/μ² (unitless). Pass 0 when N&lt;2 or mean is 0.</param>
    /// <param name="ageHours">Hours since the most recent datapoint.</param>
    /// <param name="saturationSampleSize">N at which the sample factor hits 1.0.</param>
    /// <param name="freshnessDecayHours">Age at which freshness factor bottoms out at 0.5.</param>
    public static int Composite(
        int sampleSize,
        double varianceCoefficient,
        double ageHours,
        int saturationSampleSize = DefaultSaturationSampleSize,
        double freshnessDecayHours = DefaultFreshnessDecayHours)
    {
        var sampleFactor = Math.Min(1.0, (double)sampleSize / Math.Max(1, saturationSampleSize));
        var varianceFactor = 1.0 - Math.Min(FactorFloor, Math.Max(0.0, varianceCoefficient));
        var freshnessFactor = 1.0 - Math.Min(FactorFloor, Math.Max(0.0, ageHours) / freshnessDecayHours);
        return (int)Math.Round(Math.Clamp(sampleFactor * varianceFactor * freshnessFactor * PercentScale, 0, PercentScale));
    }

    /// <summary>
    /// Sample-size only confidence: sqrt saturation curve, scaled to 100. Use
    /// when no variance or freshness data is available.
    /// </summary>
    public static int FromSampleSize(int sampleSize, int saturationSampleSize = DefaultSaturationSampleSize)
    {
        if (sampleSize <= 0) return 0;
        var factor = Math.Sqrt(Math.Min(1.0, (double)sampleSize / Math.Max(1, saturationSampleSize)));
        return (int)Math.Round(Math.Clamp(factor * PercentScale, 0, PercentScale));
    }

    /// <summary>
    /// Inventory-health confidence. Total listing count sets a sample factor;
    /// deviation from the 10%/30d new-listing baseline penalizes confidence.
    /// </summary>
    public static int ForInventoryHealth(int totalListings, double newPctOfTotal)
    {
        if (totalListings <= 0) return 0;
        var sizeFactor = Math.Min(1.0, totalListings / InventorySaturationListings);
        var deviationFactor = Math.Max(
            InventoryDeviationMinFactor,
            1.0 - Math.Abs(newPctOfTotal - InventoryNewListingsBaselineRatio) / InventoryNewListingsBaselineRatio * InventoryDeviationMaxPenalty);
        return (int)Math.Round(Math.Clamp(sizeFactor * deviationFactor * PercentScale, 0, PercentScale));
    }

    /// <summary>
    /// Concentration-adjusted confidence. Heavy Herfindahl concentration in
    /// the top-N shares drops confidence because the signal is dominated by
    /// a handful of categories rather than a broad pattern. Clamped to
    /// [<paramref name="floor"/>, 100] so tiny markets still surface a signal.
    /// </summary>
    public static int FromConcentration(double herfindahlIndex, int floor = 30)
    {
        return (int)Math.Round(Math.Clamp(PercentScale - herfindahlIndex * PercentScale, floor, PercentScale));
    }

    /// <summary>
    /// Coefficient of variation σ²/μ². Returns 0 when mean is 0 or the sample
    /// has fewer than 2 points (no dispersion defined).
    /// </summary>
    public static double CoefficientOfVariation(IReadOnlyList<double> values)
    {
        if (values.Count < 2) return 0;
        var mean = 0.0;
        for (int i = 0; i < values.Count; i++) mean += values[i];
        mean /= values.Count;
        if (mean == 0) return 0;
        var variance = 0.0;
        for (int i = 0; i < values.Count; i++)
        {
            var d = values[i] - mean;
            variance += d * d;
        }
        variance /= values.Count;
        return variance / (mean * mean);
    }
}

/// <summary>
/// Qualitative impact tier for an insight. Ordered by severity —
/// higher values mean the insight demands more user attention.
/// </summary>
public enum InsightImpact
{
    Low = 0,
    Medium = 1,
    High = 2,
    Critical = 3
}

/// <summary>
/// Canonical insight categories. Strings on the wire stay stable (<see cref="ToWire"/>)
/// so existing frontend consumers continue to work.
/// </summary>
public enum InsightCategory
{
    Pricing,
    Inventory,
    Demand,
    Trend,
    Opportunity,
    Semantic,
    General
}

public static class InsightEnumExtensions
{
    public static string ToWire(this InsightImpact impact) => impact switch
    {
        InsightImpact.Low => "Low",
        InsightImpact.Medium => "Medium",
        InsightImpact.High => "High",
        InsightImpact.Critical => "Critical",
        _ => "Medium"
    };

    public static string ToWire(this InsightCategory category) => category switch
    {
        InsightCategory.Pricing => "pricing",
        InsightCategory.Inventory => "inventory",
        InsightCategory.Demand => "demand",
        InsightCategory.Trend => "trend",
        InsightCategory.Opportunity => "opportunity",
        InsightCategory.Semantic => "semantic",
        InsightCategory.General => "general",
        _ => "general"
    };
}
