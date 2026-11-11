using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Returns favorited listings whose price changed within the lookback window,
/// sorted by absolute percent change descending. Split out of the old god
/// <c>IAnalyticsManager</c> (T-0688 Wave C).
/// </summary>
public interface IWatchlistMoversManager
{
    /// <summary>
    /// Returns favorited listings whose price changed within the lookback
    /// window. Sorted by absolute percent change, descending. Powers the
    /// Pulse tab "Watchlist movers" table.
    /// </summary>
    Task<List<WatchlistMoverDto>> GetWatchlistMoversAsync(int userId, int days = 30, CancellationToken cancellationToken = default);
}
