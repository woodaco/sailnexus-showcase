using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Search;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Aggregates dashboard data for user-facing views.
///
/// Alert CRUD lives on <c>AlertSubscriptionManager</c> and is exposed via
/// <c>/api/alert-subscriptions</c>. The dashboard page reads alert counts
/// from <c>GetAnalyticsAsync</c> and a recent-activity surface from the
/// inbox endpoint — it does not CRUD alerts directly.
/// </summary>
public interface IDashboardManager
{
    /// <summary>
    /// Gets dashboard data for a user (replacement for DashboardService).
    /// </summary>
    Task<DashboardDto> GetDashboardDataAsync(string userId, CancellationToken cancellationToken = default);

    Task<UserDashboard> GetDashboardAsync(string userId, CancellationToken cancellationToken = default);
    Task<List<RecommendationDto>> GetPersonalizedRecommendationsAsync(string userId, CancellationToken cancellationToken = default);
    Task<PagedResult<FavoriteBoatDto>> GetFavoritesAsync(string userId, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<UserAnalytics> GetAnalyticsAsync(string userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records that a user viewed a boat listing. Updates the existing view record
    /// if the user has already viewed this listing, otherwise creates a new one.
    /// </summary>
    Task RecordBoatViewAsync(string aspNetUserId, int boatListingId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the user's most recently viewed boat listings for the dashboard.
    /// Returns unique listings only (latest view per listing).
    /// </summary>
    Task<List<RecentlyViewedBoatDto>> GetRecentViewsAsync(string aspNetUserId, int limit = 5, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the user's activity timeline aggregated from views, favorites, saved searches, and alerts.
    /// Returns items sorted by timestamp descending.
    /// </summary>
    Task<DashboardActivityResponse> GetActivityTimelineAsync(string aspNetUserId, int limit = 10, CancellationToken cancellationToken = default);
}
