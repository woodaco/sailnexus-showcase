using SailNexus.Data;
using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Generates computed market insights (price trend, inventory health,
/// manufacturer concentration) and surfaces Python semantic-engine insights.
/// Split out of the old god <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IMarketInsightsManager
{
    Task<List<MarketInsightDto>> GetMarketInsightsAsync(int limit, SegmentFilter? segment, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parallel-safe overload accepting a caller-owned <see cref="SailboatNexusContext"/>.
    /// </summary>
    Task<List<MarketInsightDto>> GetMarketInsightsAsync(
        int limit,
        SegmentFilter? segment,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken);
}
