using SailNexus.DTOs.Users;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Back-end manager serving the admin user-management deep-dive tabs
/// (activity timeline, saved boats, price alerts) plus the sortable
/// paginated user list. All reads are scoped to <c>ApplicationUser.Id</c>
/// (AspNet user id, string) which is resolved to the internal
/// <see cref="SailNexus.Models.User.Id"/> (int) before joining against
/// the main <c>SailboatNexusContext</c> child tables.
/// </summary>
public interface IAdminUserManager
{
    /// <summary>
    /// Returns a unioned timeline of views, favorites, broker inquiries,
    /// showing requests, financing inquiries, and alert firings for the
    /// user, ordered by timestamp descending. <c>page</c> is 1-based.
    /// </summary>
    Task<AdminUserActivityResponseDto> GetActivityAsync(string aspNetUserId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the user's favorite <c>BoatListing</c> rows with make/model/
    /// year/price/thumbnail/status denormalized for the Saved Boats tab.
    /// </summary>
    Task<AdminUserFavoritesResponseDto> GetFavoritesAsync(string aspNetUserId, int page, int pageSize, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the user's <c>AlertSubscription</c> rows (soft-deleted rows
    /// excluded) with a computed <c>Status</c> label and best-effort
    /// human-readable criteria summary.
    /// </summary>
    Task<List<AdminUserAlertDto>> GetAlertsAsync(string aspNetUserId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Paginated, sortable, filterable user list for the admin grid. Sort
    /// keys: <c>name</c>, <c>email</c>, <c>createdAt</c>, <c>lastLogin</c>.
    /// </summary>
    Task<PaginatedUsersDto> GetPaginatedUsersAsync(
        int page,
        int pageSize,
        string sort,
        string order,
        string? role,
        bool? active,
        bool? hasAlerts,
        string? search, CancellationToken cancellationToken = default);
}
