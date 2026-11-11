using SailNexus.Data;
using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Ranks manufacturers/makes by volume, price trend, and market share over a
/// configurable lookback window. Split out of the old god
/// <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface ITopPerformersManager
{
    Task<List<TopPerformerDto>> GetTopPerformersAsync(int limit, int daysBack, SegmentFilter? segment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parallel-safe overload accepting a caller-owned <see cref="SailboatNexusContext"/>.
    /// </summary>
    Task<List<TopPerformerDto>> GetTopPerformersAsync(
        int limit,
        int daysBack,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken);
}
