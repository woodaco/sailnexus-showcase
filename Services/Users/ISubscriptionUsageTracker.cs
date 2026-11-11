namespace SailNexus.Services.Users;

/// <summary>
/// Shared per-user usage-metrics cache (favorites / alerts / saved-searches
/// counts for the current subscription period). Replaces the cross-partial
/// <c>_usageCache</c> + <c>TrackUsageMetrics</c> timer the old
/// SubscriptionManagementService god-class kept on itself.
///
/// Singleton — the cache must outlive any one request and is shared by the
/// per-request <see cref="IBillingAndUsageService"/> (read-through on miss)
/// and the background <c>SubscriptionUsageTrackerHostedService</c>
/// (periodic refresh of every active subscriber).
/// </summary>
public interface ISubscriptionUsageTracker
{
    /// <summary>
    /// Returns the cached entry for the given AspNet user id, or
    /// <c>null</c> on miss.
    /// </summary>
    UserUsageMetrics? TryGet(string aspNetUserId);

    /// <summary>
    /// Inserts or replaces the cached entry for the given AspNet user id.
    /// Invoked both by request-scoped read-through and by the background
    /// refresh loop.
    /// </summary>
    void Set(string aspNetUserId, UserUsageMetrics metrics);

    /// <summary>
    /// Drops the cached entry for one user so the next read re-counts from
    /// the database. Called by <see cref="SubscriptionUsageInvalidationInterceptor"/>
    /// after any save that changes that user's favorites, alerts or saved
    /// searches.
    /// </summary>
    void Invalidate(string aspNetUserId);

    /// <summary>
    /// Drops every cached entry. Used when the underlying rows are replaced
    /// wholesale outside the change tracker (E2E database resets).
    /// </summary>
    void Clear();
}
