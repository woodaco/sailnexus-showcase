using SailNexus.DTOs.Alerts;
using SailNexus.Models.Alerts;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// User-facing CRUD for <see cref="AlertSubscription"/>. Enforces Pro-tier
/// gates for DealWatch / SimilarBoatWatch / MarketWatch kinds, validates the
/// per-Kind criteria JSON shape, and writes an audit row for every state
/// transition.
/// </summary>
public interface IAlertSubscriptionManager
{
    /// <summary>
    /// Lists all non-deleted subscriptions for the given app user id, optionally
    /// filtered by Kind.
    /// </summary>
    Task<List<AlertSubscriptionDto>> ListAsync(int userId, AlertSubscriptionKind? kindFilter, CancellationToken cancellationToken);

    Task<AlertSubscriptionDto?> GetAsync(int userId, int subscriptionId, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a new subscription. Throws <see cref="InvalidOperationException"/>
    /// with message "pro_gate" when the kind requires Pro tier and the user
    /// lacks it. Throws <see cref="InvalidOperationException"/> with message
    /// "duplicate" on a filtered-unique-index collision (same criteria hash).
    /// </summary>
    Task<AlertSubscriptionDto> CreateAsync(int userId, CreateAlertSubscriptionRequest request, string? aspNetUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Applies partial updates. Returns null if the subscription doesn't exist
    /// or belongs to a different user.
    /// </summary>
    Task<AlertSubscriptionDto?> UpdateAsync(int userId, int subscriptionId, UpdateAlertSubscriptionRequest request, string? aspNetUserId, CancellationToken cancellationToken);

    /// <summary>
    /// Soft-deletes a subscription (sets <c>DeletedAt</c>). The filtered
    /// unique index allows the user to re-create an equivalent subscription
    /// later without collision.
    /// </summary>
    Task<bool> DeleteAsync(int userId, int subscriptionId, string? aspNetUserId, CancellationToken cancellationToken);

    Task<AlertSubscriptionDto?> PauseAsync(int userId, int subscriptionId, DateTime? until, CancellationToken cancellationToken);
    Task<AlertSubscriptionDto?> ResumeAsync(int userId, int subscriptionId, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the user's alert-subscription counts grouped into the three
    /// UI buckets surfaced on the alerts page header:
    /// <list type="bullet">
    ///  <item>WatchedBoats = BoatWatch + DreamBoatWatch</item>
    ///  <item>SavedSearches = SavedSearchWatch</item>
    ///  <item>SmartDiscoveries = DealWatch + SimilarBoatWatch + MarketWatch</item>
    /// </list>
    /// Soft-deleted rows are excluded by the global query filter.
    /// </summary>
    Task<AlertCountsByGroup> GetCountsByGroupAsync(int userId, CancellationToken cancellationToken);
}

/// <summary>
/// UI-facing bucketed counts of a user's alert subscriptions.
/// </summary>
public sealed record AlertCountsByGroup(
    int WatchedBoats,
    int SavedSearches,
    int SmartDiscoveries);
