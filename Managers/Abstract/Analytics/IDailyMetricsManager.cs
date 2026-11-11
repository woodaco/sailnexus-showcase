using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Returns daily-aggregated metrics series (active count, new listings, price
/// changes, average price) over a configurable window, optionally scoped to a
/// segment. Split out of the old god <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IDailyMetricsManager
{
    Task<List<DailyMetricsDto>> GetDailyMetricsAsync(int days, SegmentFilter? segment, CancellationToken cancellationToken = default);
}
