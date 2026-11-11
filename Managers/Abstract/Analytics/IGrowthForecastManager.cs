using SailNexus.Data;
using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Produces linear-regression growth forecasts (12-24 month horizon) over
/// optionally-segmented price history. Split out of the old god
/// <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IGrowthForecastManager
{
    Task<GrowthForecastDto> GetGrowthForecastAsync(string timeframe, SegmentFilter? segment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parallel-safe overload accepting a caller-owned <see cref="SailboatNexusContext"/>.
    /// </summary>
    Task<GrowthForecastDto> GetGrowthForecastAsync(
        string timeframe,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken);
}
