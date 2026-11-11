using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using Stripe;
using Stripe.Checkout;

namespace SailNexus.Services.Users;

/// <summary>
/// S03 (FIND-083): one live subscription per user. The write side of
/// <see cref="SubscriptionCheckoutService"/>'s checkout flow, split out so the rule lives
/// in one place:
/// <list type="bullet">
///   <item>a recorded row is confirmed at Stripe before it can block or win anything
///   (<see cref="GetLiveStatusAtStripeAsync"/>); a row Stripe reports as ended is closed
///   (<see cref="AddStaleRowClosure"/>) rather than trusted;</item>
///   <item>a completed checkout is recorded under a per-user lock
///   (<see cref="RecordCheckoutAsync"/>), ending live admin grants (S02, FIND-096);</item>
///   <item>a completion whose subscription duplicates the user's recorded live one is
///   cancelled at Stripe with proration, recorded and notified
///   (<see cref="ResolveDuplicateCheckoutAsync"/>).</item>
/// </list>
/// </summary>
internal sealed class SubscriptionCheckoutRecorder
{
    private readonly ILogger _logger;
    private readonly SailboatNexusContext _context;
    private readonly IMetricsService _metricsService;
    private readonly ISubscriptionStripeContext _stripe;
    private readonly ITransactionalEmailService _notifications;
    private readonly TimeSpan _pastDueGrace;

    public SubscriptionCheckoutRecorder(
        ILogger logger,
        SailboatNexusContext context,
        IMetricsService metricsService,
        ISubscriptionStripeContext stripe,
        ITransactionalEmailService notifications,
        TimeSpan? pastDueGrace = null)
    {
        _pastDueGrace = pastDueGrace ?? new SubscriptionGraceOptions().PastDueGrace;
        _logger = logger;
        _context = context;
        _metricsService = metricsService;
        _stripe = stripe;
        _notifications = notifications;
    }

    internal sealed record StaleRow(int RowId, string StripeStatus);

    internal sealed record RecordOutcome(bool Recorded, int SupersededGrants);

    /// <summary>
    /// The user's live <c>Source = Stripe</c> row bound to a DIFFERENT Stripe subscription, or
    /// null. A row already bound to <paramref name="stripeSubscriptionId"/> means this is a
    /// redelivered (or already recorded) completion — never a duplicate of itself.
    /// </summary>
    internal async Task<UserSubscription?> FindOtherLiveStripeRowAsync(int userId, string stripeSubscriptionId)
    {
        var alreadyBound = await _context.UserSubscriptions
            .AnyAsync(s => s.StripeSubscriptionId == stripeSubscriptionId && s.Source == SubscriptionSource.Stripe);
        if (alreadyBound)
        {
            return null;
        }

        return await _context.UserSubscriptions
            .Where(s => s.UserId == userId
                        && s.Source == SubscriptionSource.Stripe
                        && s.StripeSubscriptionId != stripeSubscriptionId)
            .LiveSubscriptions()
            .OrderBy(s => s.CreatedAt)
            .ThenBy(s => s.Id)
            .FirstOrDefaultAsync();
    }

    /// <summary>
    /// Asks Stripe whether the recorded row's subscription still exists. A missed
    /// <c>customer.subscription.deleted</c> leaves a row that looks live locally; cancelling
    /// the user's new, paid subscription because of it would leave them with nothing.
    /// <c>resource_missing</c> (or a row with no Stripe id) is "ended"; any other Stripe error
    /// propagates so the webhook is retried rather than guessed at.
    /// </summary>
    internal async Task<(bool IsLive, string Status)> GetLiveStatusAtStripeAsync(UserSubscription recorded)
    {
        if (string.IsNullOrEmpty(recorded.StripeSubscriptionId))
        {
            return (false, SubscriptionStatus.Canceled);
        }

        try
        {
            var atStripe = await _stripe.Subscriptions.GetAsync(recorded.StripeSubscriptionId);
            var status = atStripe.Status ?? SubscriptionStatus.Canceled;
            return (UserSubscriptionQueries.LiveStatuses.Contains(status), status);
        }
        catch (StripeException ex) when (ex.StripeError?.Code == "resource_missing")
        {
            return (false, SubscriptionStatus.Canceled);
        }
    }

    /// <summary>
    /// Closes a row that looks live locally but whose subscription Stripe reports as ended
    /// (or does not know): terminal status, <c>EndedAt</c>, and a
    /// <c>stale_subscription_closed</c> history entry. Adds to the context; the caller saves.
    /// </summary>
    internal void AddStaleRowClosure(
        UserSubscription row, string stripeStatus, string aspNetUserId, DateTime now,
        string when, string? replacedBy, string? checkoutSessionId)
    {
        var previousStatus = row.Status;
        row.ApplyStatus(
            UserSubscriptionQueries.LiveStatuses.Contains(stripeStatus)
                ? SubscriptionStatus.Canceled
                : stripeStatus,
            now, _pastDueGrace);
        row.CanceledAt ??= now;
        row.EndedAt = now;
        row.UpdatedAt = now;
        _context.SubscriptionHistories.Add(new SubscriptionHistory
        {
            UserSubscription = row,
            SubscriptionId = row.Id,
            UserId = row.UserId,
            AspNetUserId = aspNetUserId,
            EventType = "stale_subscription_closed",
            Action = "ended",
            PreviousStatus = previousStatus,
            NewStatus = row.Status,
            PreviousPlanId = row.PlanId,
            NewPlanId = row.PlanId,
            Description = $"Stripe reports subscription {row.StripeSubscriptionId} as {stripeStatus}; "
                          + $"the local row was closed {when}.",
            EventDate = now,
            CreatedAt = now,
            Metadata = JsonSerializer.Serialize(new
            {
                stripe_subscription_id = row.StripeSubscriptionId,
                stripe_status = stripeStatus,
                replaced_by_stripe_subscription_id = replacedBy,
                checkout_session_id = checkoutSessionId,
            }),
        });
        _logger.LogWarning(
            "Closed stale subscription row {RowId} for user {UserId}: Stripe reports {StripeSubscriptionId} as {StripeStatus}",
            row.Id, row.UserId, row.StripeSubscriptionId, stripeStatus);
    }

    /// <summary>
    /// Writes the completed checkout: resolve (or create) the <c>Source = Stripe</c> row bound
    /// to this subscription, end any live admin grant (FIND-096) and close a stale recorded row,
    /// all in one transaction under a per-user lock. Returns <c>Recorded = false</c> (nothing
    /// written) when another live Stripe row appeared since the pre-check — the caller then
    /// resolves this completion as a duplicate.
    /// </summary>
    internal async Task<RecordOutcome> RecordCheckoutAsync(
        Session session, Models.User user, SubscriptionPlanConfiguration plan, Stripe.Subscription stripeSubscription, StaleRow? stale)
    {
        var userId = user.Id;
        var planId = plan.Id;
        var price = stripeSubscription.Items.Data[0].Price;
        var interval = price.Recurring?.Interval ?? "month";
        // S05 (FIND-082): the recorded amount is the billed price's — yearly on an annual price.
        var amountCents = price.UnitAmount
            ?? plan.UnitAmountFor(BillingInterval.Normalize(interval) ?? BillingInterval.Month)
            ?? (long)Math.Round(plan.Price * 100m);
        var amount = amountCents / 100m;
        var currency = plan.Currency.ToUpperInvariant();

        // S04 (FIND-106): joins the webhook's per-event transaction when there is one, so the
        // recorded checkout commits with the ProcessedStripeEvents marker.
        return await AmbientTransaction.RunAsync(_context.Database, async transaction =>
        {
            await AcquireUserSubscriptionLockAsync(userId);
            var now = DateTime.UtcNow;
            var supersededGrants = 0;

            // S02 (FIND-095/096): the row bound to this Stripe subscription — Stripe rows
            // only; an admin grant is never adopted, whatever its synthetic id.
            var subscription = await _context.UserSubscriptions
                .Where(s => s.StripeSubscriptionId == stripeSubscription.Id
                            && s.Source == SubscriptionSource.Stripe)
                .NewestFirst()
                .FirstOrDefaultAsync();

            if (subscription == null)
            {
                // S03: re-checked under the lock. Any other live Stripe row (except the stale
                // one this pass closes) means a concurrent completion won the race.
                var staleId = stale?.RowId;
                var concurrent = await _context.UserSubscriptions
                    .Where(s => s.UserId == userId
                                && s.Source == SubscriptionSource.Stripe
                                && (staleId == null || s.Id != staleId))
                    .LiveSubscriptions()
                    .AnyAsync();
                if (concurrent)
                {
                    await transaction.RollbackAsync();
                    return new RecordOutcome(false, 0);
                }
            }

            if (stale != null)
            {
                var staleRow = await _context.UserSubscriptions.SingleAsync(s => s.Id == stale.RowId);
                if (staleRow.EndedAt == null)
                {
                    AddStaleRowClosure(staleRow, stale.StripeStatus, user.AspNetUserId, now,
                        $"before recording checkout {session.Id}", stripeSubscription.Id, session.Id);
                }
            }

            var previousStatus = subscription?.Status;
            var previousPlanId = subscription?.PlanId;

            // FIND-096: a live admin grant is ENDED (with a history entry), never
            // overwritten. Adopting it kept Source = admin_grant, so every later
            // Stripe webhook for the paid subscription (renewal, cancel, payment
            // failure) skipped the row as "not a Stripe row".
            supersededGrants += await AdminGrantSupersession.EndLiveGrantsAsync(
                _context, userId, user.AspNetUserId, planId,
                $"a paid Stripe checkout for plan {plan.Name}",
                new
                {
                    stripe_subscription_id = stripeSubscription.Id,
                    checkout_session_id = session.Id,
                },
                now);

            if (subscription == null)
            {
                subscription = new UserSubscription
                {
                    UserId = userId,
                    AspNetUserId = user.AspNetUserId,
                    StripeSubscriptionId = stripeSubscription.Id,
                    StripeCustomerId = stripeSubscription.CustomerId,
                    StripePriceId = price.Id,
                    PlanId = planId,
                    Status = stripeSubscription.Status,
                    Source = SubscriptionSource.Stripe,
                    CreatedAt = now,
                };
                _context.UserSubscriptions.Add(subscription);
            }

            subscription.StripeSubscriptionId = stripeSubscription.Id;
            subscription.StripeCustomerId = stripeSubscription.CustomerId;
            subscription.StripePriceId = price.Id;
            subscription.PlanId = planId;
            subscription.ApplyStatus(stripeSubscription.Status, now, _pastDueGrace);
            subscription.CurrentPeriodStart = stripeSubscription.CurrentPeriodStart;
            subscription.CurrentPeriodEnd = stripeSubscription.CurrentPeriodEnd;
            subscription.CancelAtPeriodEnd = stripeSubscription.CancelAtPeriodEnd;
            subscription.TrialStart = stripeSubscription.TrialStart;
            subscription.TrialEnd = stripeSubscription.TrialEnd;
            subscription.Amount = amount;
            subscription.AmountCents = amountCents;
            subscription.Currency = currency;
            subscription.Interval = interval;
            subscription.UpdatedAt = now;

            // First save assigns the new row's key so the history row can carry it
            // (SubscriptionHistories.UserSubscriptionId is a required FK).
            await _context.SaveChangesAsync();

            _context.SubscriptionHistories.Add(new SubscriptionHistory
            {
                UserSubscription = subscription,
                SubscriptionId = subscription.Id,
                UserId = userId,
                AspNetUserId = user.AspNetUserId,
                Action = "checkout_completed",
                EventType = "checkout_completed",
                PreviousStatus = previousStatus,
                NewStatus = stripeSubscription.Status,
                PreviousPlanId = previousPlanId,
                NewPlanId = planId,
                Amount = amount,
                AmountCents = amountCents,
                Currency = currency,
                Description = $"Subscription created via Stripe Checkout for plan: {plan.Name}",
                EventDate = now,
                CreatedAt = now,
                Metadata = JsonSerializer.Serialize(new
                {
                    stripe_subscription_id = stripeSubscription.Id,
                    checkout_session_id = session.Id,
                    closed_stale_row_id = stale?.RowId,
                    superseded_admin_grants = supersededGrants,
                })
            });

            await _context.SaveChangesAsync();
            return new RecordOutcome(true, supersededGrants);
        });
    }

    /// <summary>
    /// S03: the user already has a live subscription at Stripe, so the one this checkout
    /// created is a duplicate. It is cancelled at Stripe with proration (the unused time is
    /// credited and invoiced now), the kept row gets a <c>duplicate_subscription_canceled</c>
    /// history entry and the user an in-app notice. Idempotent: a redelivery finds the
    /// subscription already cancelled and the history entry already written, and does nothing.
    /// </summary>
    internal async Task ResolveDuplicateCheckoutAsync(
        Session session, Models.User user, SubscriptionPlanConfiguration plan, Stripe.Subscription duplicate, UserSubscription kept)
    {
        var alreadyEnded = duplicate.Status is SubscriptionStatus.Canceled or SubscriptionStatus.IncompleteExpired;
        if (!alreadyEnded)
        {
            await _stripe.Subscriptions.CancelAsync(duplicate.Id, new SubscriptionCancelOptions
            {
                Prorate = true,
                InvoiceNow = true,
                CancellationDetails = new SubscriptionCancellationDetailsOptions
                {
                    Comment = $"Duplicate of live subscription {kept.StripeSubscriptionId} (checkout {session.Id}).",
                },
            });
        }

        var duplicateMarker = JsonSerializer.Serialize(duplicate.Id);
        var alreadyRecorded = await _context.SubscriptionHistories
            .AnyAsync(h => h.SubscriptionId == kept.Id
                           && h.EventType == "duplicate_subscription_canceled"
                           && h.Metadata != null
                           && h.Metadata.Contains(duplicateMarker));
        if (alreadyRecorded)
        {
            _logger.LogInformation(
                "Duplicate subscription {DuplicateId} for user {UserId} already resolved; redelivery ignored",
                duplicate.Id, user.Id);
            return;
        }

        var now = DateTime.UtcNow;
        var price = duplicate.Items?.Data?.FirstOrDefault()?.Price;
        _context.SubscriptionHistories.Add(new SubscriptionHistory
        {
            UserSubscriptionId = kept.Id,
            SubscriptionId = kept.Id,
            UserId = user.Id,
            AspNetUserId = user.AspNetUserId,
            EventType = "duplicate_subscription_canceled",
            Action = "duplicate_canceled",
            PreviousStatus = kept.Status,
            NewStatus = kept.Status,
            PreviousPlanId = kept.PlanId,
            NewPlanId = kept.PlanId,
            AmountCents = price?.UnitAmount,
            Currency = price?.Currency?.ToUpperInvariant(),
            Description = $"Checkout {session.Id} created a second subscription ({plan.Name}) while "
                          + $"{kept.PlanId} subscription {kept.StripeSubscriptionId} was live; the new one was "
                          + "cancelled at Stripe with proration and the existing one kept.",
            EventDate = now,
            CreatedAt = now,
            Metadata = JsonSerializer.Serialize(new
            {
                duplicate_stripe_subscription_id = duplicate.Id,
                duplicate_plan_id = plan.Id,
                kept_stripe_subscription_id = kept.StripeSubscriptionId,
                checkout_session_id = session.Id,
                prorated = true,
            }),
        });
        await _context.SaveChangesAsync();

        // Counted once the webhook's transaction commits (S04): a rolled-back event is not counted.
        await AmbientTransaction.AfterCommitAsync(_context.Database,
            () => _metricsService.IncrementCounterAsync("checkout_duplicate_subscription_canceled",
                new Dictionary<string, string> { ["plan"] = plan.Id }));
        _logger.LogWarning(
            "Checkout {SessionId} for user {UserId} created duplicate subscription {DuplicateId}; cancelled it and kept {KeptId}",
            session.Id, user.Id, duplicate.Id, kept.StripeSubscriptionId);

        var keptPlanName = SubscriptionPlanCatalog.PredefinedPlans.GetValueOrDefault(kept.PlanId)?.Name ?? kept.PlanId;
        await _notifications.SendInAppSystemNotificationAsync(
            user.Id,
            "Duplicate subscription cancelled",
            $"You already have the {keptPlanName} plan, so the new {plan.Name} subscription from your latest checkout "
            + "was cancelled and its unused time credited back to your account. To switch plans, use Change Plan on the Billing page.",
            actionUrl: "/app/billing",
            severity: "notable");
    }

    /// <summary>
    /// Serialises checkout completions for one user across backend instances: two
    /// completions for the same user cannot both see "no live row" and both insert one.
    /// SQL Server only (a transaction-owned application lock); other providers run the
    /// tests single-threaded.
    /// </summary>
    private async Task AcquireUserSubscriptionLockAsync(int userId)
    {
        if (!_context.Database.IsSqlServer())
        {
            return;
        }

        var resource = $"user_subscription:{userId}";
        await _context.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @result int;
EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 30000;
IF @result < 0 THROW 51003, 'Could not acquire the user subscription lock', 1;");
    }
}
