using System.Linq.Expressions;

namespace SailNexus.Models.Subscription;

/// <summary>
/// S02 (FIND-095): the ONE definition of "which subscription rows count",
/// expressed over persisted columns only so every EF provider can translate it.
///
/// <para><see cref="UserSubscription.IsActive"/> is a computed C# property with no
/// column behind it; putting it inside a LINQ query makes EF throw "could not be
/// translated" (on SQL Server and on the in-memory provider alike). That is how a
/// paid <c>checkout.session.completed</c> used to fail before recording anything.
/// Every reader that selects the entitled row goes through
/// <see cref="ActiveSubscriptions(IQueryable{UserSubscription}, DateTime)"/>, and the
/// computed property delegates to <see cref="IsEntitled"/>, so the in-memory and the
/// SQL answers cannot drift apart.</para>
/// </summary>
public static class UserSubscriptionQueries
{
    /// <summary>Statuses that entitle the user to the row's plan (while the period runs).</summary>
    public static IReadOnlyList<string> EntitledStatuses { get; } = new[]
    {
        SubscriptionStatus.Active,
        SubscriptionStatus.Trialing,
    };

    /// <summary>
    /// Statuses of a subscription that still exists (Stripe may still bill it or
    /// recover it) — entitled or not. <c>canceled</c> and <c>incomplete_expired</c>
    /// are terminal; <c>incomplete</c> never became a subscription the user paid for.
    /// </summary>
    public static IReadOnlyList<string> LiveStatuses { get; } = new[]
    {
        SubscriptionStatus.Active,
        SubscriptionStatus.Trialing,
        SubscriptionStatus.PastDue,
        SubscriptionStatus.Unpaid,
    };

    /// <summary>
    /// Rows that currently entitle their user at <paramref name="nowUtc"/>: an entitled
    /// status and a billing period that has not ended, or (S08, FIND-101) a
    /// <c>past_due</c> row whose grace window (<see cref="UserSubscription.PastDueGraceEndsAt"/>)
    /// has not ended — a failed renewal does not drop a paying user to Free while Stripe
    /// retries the card. Translatable.
    /// </summary>
    public static IQueryable<UserSubscription> ActiveSubscriptions(
        this IQueryable<UserSubscription> query, DateTime nowUtc) =>
        query.Where(ActivePredicate(nowUtc));

    /// <inheritdoc cref="ActiveSubscriptions(IQueryable{UserSubscription}, DateTime)"/>
    public static IQueryable<UserSubscription> ActiveSubscriptions(this IQueryable<UserSubscription> query) =>
        query.ActiveSubscriptions(DateTime.UtcNow);

    /// <summary>
    /// Rows for a subscription that has not ended: a live status and no
    /// <see cref="UserSubscription.EndedAt"/>. Translatable.
    /// </summary>
    public static IQueryable<UserSubscription> LiveSubscriptions(this IQueryable<UserSubscription> query) =>
        query.Where(s => (s.Status == SubscriptionStatus.Active
                          || s.Status == SubscriptionStatus.Trialing
                          || s.Status == SubscriptionStatus.PastDue
                          || s.Status == SubscriptionStatus.Unpaid)
                         && s.EndedAt == null);

    /// <summary>
    /// Rows backed by a real Stripe customer — <c>Source = Stripe</c> with a customer id —
    /// newest first. Every reader that talks to Stripe about "the user's customer"
    /// (billing history, invoice ownership, customer reuse at checkout) starts here:
    /// an ended admin grant keeps its synthetic <c>admin_…</c> customer id and an
    /// older Id than the paid row, so an unfiltered, unordered first-row pick hands
    /// Stripe a customer that does not exist. Translatable.
    /// </summary>
    public static IQueryable<UserSubscription> StripeCustomerRows(this IQueryable<UserSubscription> query) =>
        query.Where(s => s.Source == SubscriptionSource.Stripe
                         && s.StripeCustomerId != null
                         && s.StripeCustomerId != "")
            .NewestFirst();

    /// <summary>
    /// Newest row first: by <see cref="UserSubscription.CreatedAt"/>, ties broken by
    /// <see cref="UserSubscription.Id"/>. Every "the user's current row" pick uses it, so two
    /// readers of the same rows always resolve to the same one. Translatable.
    /// </summary>
    public static IOrderedQueryable<UserSubscription> NewestFirst(this IQueryable<UserSubscription> query) =>
        query.OrderByDescending(s => s.CreatedAt).ThenByDescending(s => s.Id);

    /// <summary>The same rule as <see cref="ActiveSubscriptions(IQueryable{UserSubscription}, DateTime)"/>, in memory.</summary>
    public static bool IsEntitled(string? status, DateTime currentPeriodEnd, DateTime? pastDueGraceEndsAt, DateTime nowUtc) =>
        ((status == SubscriptionStatus.Active || status == SubscriptionStatus.Trialing)
         && currentPeriodEnd > nowUtc)
        || (status == SubscriptionStatus.PastDue
            && pastDueGraceEndsAt != null && pastDueGraceEndsAt > nowUtc);

    /// <summary>
    /// S08 (FIND-101): rows whose payment is owed — <c>past_due</c> (Stripe is retrying)
    /// or <c>unpaid</c> (retries exhausted, subscription kept) — that have not ended, on a
    /// real Stripe subscription. Inside or past the grace window alike: this is what the
    /// SPA's "update your card" banner reads. Translatable.
    /// </summary>
    public static IQueryable<UserSubscription> PaymentOwedSubscriptions(this IQueryable<UserSubscription> query) =>
        query.Where(s => (s.Status == SubscriptionStatus.PastDue || s.Status == SubscriptionStatus.Unpaid)
                         && s.EndedAt == null
                         && s.Source == SubscriptionSource.Stripe);

    /// <summary>The same rule as <see cref="LiveSubscriptions"/>, in memory.</summary>
    public static bool IsLive(string? status, DateTime? endedAt) =>
        endedAt == null && status is not null && LiveStatuses.Contains(status);

    // Constant comparisons (not EntitledStatuses.Contains) make SQL Server emit
    // "[Status] IN (N'active', N'trialing')" with no per-query parameter list.
    private static Expression<Func<UserSubscription, bool>> ActivePredicate(DateTime nowUtc) =>
        s => ((s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
              && s.CurrentPeriodEnd > nowUtc)
             || (s.Status == SubscriptionStatus.PastDue
                 && s.PastDueGraceEndsAt != null && s.PastDueGraceEndsAt > nowUtc);
}
