using SailNexus.DTOs.Analytics;

namespace SailNexus.Managers.Abstract.Analytics;

/// <summary>
/// Returns the four user-scoped KPI tiles rendered in the persistent header
/// above the analytics tabs (Watchlist value / Best Deal / Alerts this week /
/// Market Direction). Split out of the old god <c>IAnalyticsManager</c>
/// (T-0688 Wave C).
/// </summary>
public interface IUserKpisManager
{
    /// <summary>
    /// Returns the four user-scoped KPI tiles. Single round trip; never throws —
    /// missing components return null/zero so the band always renders.
    /// </summary>
    Task<UserKpisDto> GetUserKpisAsync(int userId, CancellationToken cancellationToken = default);
}
