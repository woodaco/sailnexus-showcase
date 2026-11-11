namespace SailNexus.DTOs.Analytics;

/// <summary>
/// Status of a growth forecast result. <see cref="LowSignal"/> means the
/// regression fit was too poor to publish a number (R² &lt; 0.1) — the SPA
/// renders an "insufficient data" badge instead of the projected percent
/// (W7-4).
/// </summary>
public enum GrowthForecastStatus
{
    Ok,
    LowSignal,
}

/// <summary>
/// Represents a growth forecast for market analytics.
/// </summary>
public class GrowthForecastDto
{
    /// <summary>
    /// W7-4: distinguishes "trust this number" from "regression had no signal".
    /// Defaults to Ok for back-compat; set to LowSignal when R² &lt; 0.1.
    /// </summary>
    public GrowthForecastStatus Status { get; set; } = GrowthForecastStatus.Ok;

    /// <summary>
    /// Projected growth percentage over the forecast timeframe.
    /// </summary>
    public decimal ProjectedGrowthPercent { get; set; }

    /// <summary>
    /// Confidence interval as +/- percentage around the projection.
    /// </summary>
    public decimal ConfidenceInterval { get; set; }

    /// <summary>
    /// Overall market trend: "bullish", "bearish", or "stable".
    /// </summary>
    public string Trend { get; set; } = "stable";

    /// <summary>
    /// Timeframe for the forecast (e.g., "12 months", "6 months").
    /// </summary>
    public string Timeframe { get; set; } = "12 months";

    /// <summary>
    /// Monthly breakdown of the forecast projections.
    /// </summary>
    public List<MonthlyForecastPoint> MonthlyProjections { get; set; } = new();

    /// <summary>
    /// Key factors driving the forecast.
    /// </summary>
    public List<string> KeyDrivers { get; set; } = new();

    /// <summary>
    /// Seasonal adjustment factor applied to the forecast (1.0 = no adjustment).
    /// </summary>
    public decimal SeasonalAdjustmentFactor { get; set; } = 1.0m;

    /// <summary>
    /// Timestamp when the forecast was generated.
    /// </summary>
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Description of the methodology used to generate the forecast.
    /// </summary>
    public string? Methodology { get; set; }
}

/// <summary>
/// Represents a single month's data point in a growth forecast.
/// </summary>
public class MonthlyForecastPoint
{
    /// <summary>
    /// Month identifier (e.g., "2024-01", "January 2024").
    /// </summary>
    public string Month { get; set; } = string.Empty;

    /// <summary>
    /// Projected value for this month.
    /// </summary>
    public decimal ProjectedValue { get; set; }

    /// <summary>
    /// Lower bound of the confidence interval.
    /// </summary>
    public decimal LowerBound { get; set; }

    /// <summary>
    /// Upper bound of the confidence interval.
    /// </summary>
    public decimal UpperBound { get; set; }

    /// <summary>
    /// Whether this data point is historical (actual) vs projected.
    /// </summary>
    public bool IsHistorical { get; set; }
}
