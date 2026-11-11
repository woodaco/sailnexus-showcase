using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Search;
using SailNexus.Models.Analytics;
using SailNexus.Models.Common;
using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Aggregates data from multiple entities for dashboard functionality.
/// Service-style repository — not a simple per-entity repository.
/// </summary>
public interface IDashboardRepository
{
    // User favorites

    Task<List<UserFavorite>> GetRecentFavoritesAsync(string userId, int count, CancellationToken cancellationToken = default);

    Task<List<UserFavorite>> GetUserFavoritesWithListingsAsync(string userId, CancellationToken cancellationToken = default);

    Task<PagedResult<FavoriteBoatDto>> GetFavoritesAsync(string userId, int page, int pageSize, CancellationToken cancellationToken = default);

    // Saved searches

    Task<List<SavedSearch>> GetSavedSearchesAsync(string userId, int count, CancellationToken cancellationToken = default);

    Task<List<SavedSearchSummaryDto>> GetSavedSearchesDtoAsync(string userId, CancellationToken cancellationToken = default);

    // Saved-search create/update/run/delete live on SavedSearchController and
    // its repository (/api/saved-searches). The duplicate dashboard-scoped CRUD
    // was removed with the dead /api/dashboard/saved-searches endpoints; the
    // dashboard only reads saved searches (GetSavedSearchesDtoAsync above).

    // Dashboard alert surfacing lives on AlertSubscriptionManager +
    // /api/alert-subscriptions. Callers that previously used
    // Get/CreatePriceAlertAsync on this repository should consume the
    // new endpoint directly.

    // User analytics and activity

    Task<List<SearchActivity>> GetSearchActivityAsync(string userId, int count, CancellationToken cancellationToken = default);

    Task<UserAnalytics> GetUserAnalyticsAsync(string userId, CancellationToken cancellationToken = default);

    // Search-filter + display preferences are written via
    // SettingsPreferencesController (/api/dashboard/preferences/settings).
    // The legacy flat UpdatePreferencesAsync was removed with its dead endpoint.

    // Recommendations and market data

    Task<List<BoatListing>> GetBoatListingsForRecommendationsAsync(UserPreferences preferences, string userId, CancellationToken cancellationToken = default);

    /// <summary>General recommendations used for new users without preference history.</summary>
    Task<List<BoatListing>> GetGeneralSailboatRecommendationsAsync(CancellationToken cancellationToken = default);

    Task<List<PriceHistory>> GetRecentPriceChangesAsync(UserPreferences preferences, CancellationToken cancellationToken = default);

    Task<List<BoatListing>> GetBoatListingsForMarketAnalysisAsync(UserPreferences preferences, CancellationToken cancellationToken = default);

    // Admin dashboard stats

    Task<Dictionary<string, object>> GetDashboardStatsAsync(CancellationToken cancellationToken = default);

    Task<List<BoatListing>> GetRecentListingsAsync(int count = 10, CancellationToken cancellationToken = default);

    Task<List<ScraperRun>> GetRecentScraperRunsAsync(int count = 10, CancellationToken cancellationToken = default);

    Task<Dictionary<string, int>> GetListingsBySourceAsync(CancellationToken cancellationToken = default);

    Task<List<PriceHistory>> GetRecentPriceChangesAsync(int count = 10, CancellationToken cancellationToken = default);

    Task<decimal> GetAverageListingPriceAsync(CancellationToken cancellationToken = default);

    Task<int> GetTotalActiveListingsAsync(CancellationToken cancellationToken = default);

    Task<List<object>> GetMarketTrendsAsync(int days = 30, CancellationToken cancellationToken = default);
}
