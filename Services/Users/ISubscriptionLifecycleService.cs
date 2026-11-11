using SailNexus.DTOs.Notifications;

namespace SailNexus.Services.Users;

/// <summary>
/// Core subscription CRUD path — read the user's current subscription,
/// create a new one, update an existing one (plan / cancel-at-period-end /
/// metadata), and cancel one (immediately or scheduled). Replaces the
/// corresponding slice of the old <c>ISubscriptionService</c> god-interface
/// (formerly served by <c>SubscriptionManagementService.Subscriptions.cs</c>).
///
/// The DTO-shaped <c>SubscribeUserAsync</c> / <c>CancelSubscriptionAsync(req)</c>
/// / <c>UpdateSubscriptionAsync(req)</c> wrappers live on
/// <see cref="IBillingAndUsageService"/> — they translate between the
/// controller's request DTOs and these primitive operations.
/// </summary>
public interface ISubscriptionLifecycleService
{
    Task<SubscriptionDto?> GetUserSubscriptionAsync(int userId);
    Task<SubscriptionDto> CreateSubscriptionAsync(int userId, CreateSubscriptionRequest request);
    Task<SubscriptionDto> UpdateSubscriptionAsync(int userId, UpdateSubscriptionRequest request);
    Task<bool> CancelSubscriptionAsync(int userId, bool immediately = false, string? reason = null);

    /// <summary>
    /// S08 (FIND-101): the user's Stripe subscription whose renewal payment is owed
    /// (<c>past_due</c> or <c>unpaid</c>), inside or past its grace window, or null when
    /// nothing is owed. What the status endpoint's <c>pastDue</c>/<c>graceEndsAt</c> and
    /// the SPA's "update your card" banner are built from.
    /// </summary>
    Task<PastDueSubscriptionState?> GetPastDueStateAsync(int userId);
}

/// <summary>
/// S08 (FIND-101): a subscription whose payment failed. <see cref="PlanId"/> is the paid
/// plan at stake; the user keeps it while <see cref="GraceEndsAt"/> is in the future and
/// the status is <c>past_due</c>; after that they read as Free until the card is fixed and
/// Stripe collects the invoice.
/// </summary>
public sealed record PastDueSubscriptionState(string PlanId, string Status, DateTime? GraceEndsAt)
{
    /// <summary>True while the user still has the plan (the same rule as ActiveSubscriptions).</summary>
    public bool InGraceAt(DateTime nowUtc) =>
        Status == Models.Subscription.SubscriptionStatus.PastDue && GraceEndsAt is { } end && end > nowUtc;
}
