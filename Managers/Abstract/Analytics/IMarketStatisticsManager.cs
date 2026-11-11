using SailNexus.Data;
using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Computes whole-market aggregate statistics: averages, medians, distributions
/// (price/length/year/location), top makes. Split out of the old god
/// <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IMarketStatisticsManager
{
    Task<MarketAnalysisResult> GetMarketStatisticsAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Parallel-safe overload accepting a caller-owned <see cref="SailboatNexusContext"/>.
    /// </summary>
    Task<MarketAnalysisResult> GetMarketStatisticsAsync(
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken);
}
