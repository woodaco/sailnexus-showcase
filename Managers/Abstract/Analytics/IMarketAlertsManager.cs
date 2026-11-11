using SailNexus.Data;
using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Detects significant price changes, inventory surges, and long-listed boats
/// to surface user-facing market alerts. Split out of the old god
/// <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IMarketAlertsManager
{
    Task<List<MarketAlertDto>> GetMarketAlertsAsync(int limit = 10, CancellationToken cancellationToken = default);

    /// <summary>
    /// Parallel-safe overload accepting a caller-owned <see cref="SailboatNexusContext"/>
    /// so the analytics-summary fan-out can give each task its own DbContext
    /// (DbContext is not thread-safe).
    /// </summary>
    Task<List<MarketAlertDto>> GetMarketAlertsAsync(
        int limit,
        SailboatNexusContext dbContext,
        CancellationToken cancellationToken);
}
