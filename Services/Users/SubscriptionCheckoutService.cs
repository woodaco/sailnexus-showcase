using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using SailNexus.Services.Notifications;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace SailNexus.Services.Users;

/// <summary>
/// Concrete <see cref="ISubscriptionCheckoutService"/> — preserves the
/// god-class checkout-session creation (with plan validation, customer
/// resolution via the shared Stripe context, price lookup, trial-period
/// wiring, and the success/cancel-url + metadata shape) plus the four
/// typed Stripe.NET webhook handlers
/// (checkout-completed → upsert UserSubscription + history entry;
/// subscription-updated → propagate status + period + price;
/// subscription-deleted → mark canceled; payment-failed → log + metric).
/// All Stripe interactions go through the shared <see cref="ISubscriptionStripeContext"/>.
/// S03 (FIND-083): one live subscription per user — checkout creation refuses a user with a
/// live Stripe subscription (<see cref="SubscriptionExistsException"/>), and completions are
/// recorded (or resolved as duplicates) by <see cref="SubscriptionCheckoutRecorder"/>.
/// </summary>
public sealed class SubscriptionCheckoutService : ISubscriptionCheckoutService
{
    private readonly ILogger<SubscriptionCheckoutService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cacheService;
    private readonly IMetricsService _metricsService;
    private readonly ISubscriptionStripeContext _stripe;
    private readonly SubscriptionCheckoutRecorder _recorder;
    private readonly TimeSpan _pastDueGrace;

    public SubscriptionCheckoutService(
        ILogger<SubscriptionCheckoutService> logger,
        IStructuredLoggingService structuredLogging,
        SailboatNexusContext context,
        ICacheService cacheService,
        IMetricsService metricsService,
        ISubscriptionStripeContext stripe,
        ITransactionalEmailService notifications,
        IOptions<SubscriptionGraceOptions>? graceOptions = null)
    {
        _logger = logger;
        _structuredLogging = structuredLogging;
        _context = context;
        _cacheService = cacheService;
        _metricsService = metricsService;
        _stripe = stripe;
        _pastDueGrace = SubscriptionGraceOptions.Resolve(graceOptions);
        _recorder = new SubscriptionCheckoutRecorder(logger, context, metricsService, stripe, notifications, _pastDueGrace);
    }

    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        int userId, string planId, string successUrl, string cancelUrl, string? interval = null)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("CreateCheckoutSession", "SubscriptionCheckoutService",
                LogLevel.Information,
                $"Creating checkout session for user {userId} with plan {planId}",
                correlationId: correlationId);

            // S06 (FIND-104): only a public paid plan can be bought. Unknown ids, Free and
            // internal fixture plans are refused (400 PLAN_NOT_PURCHASABLE) before any Stripe call.
            var plan = SubscriptionPlanCatalog.RequirePurchasable(planId);

            // S05 (FIND-082): the interval the user picked is the interval they are billed on.
            var billingInterval = BillingInterval.Normalize(interval)
                ?? throw new ArgumentException($"Invalid billing interval: {interval}");
            if (plan.PriceFor(billingInterval) == null)
            {
                throw new ArgumentException($"Plan {planId} is not sold per {billingInterval}");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                throw new ArgumentException($"User not found: {userId}");
            }

            // S03 (FIND-083): one live subscription per user. A second Checkout for a user
            // already billed through Stripe creates a second subscription that bills beside
            // the first, so it is refused before any session or customer is created; the UI
            // routes the user to plan change (PUT /api/subscription/update) instead. Admin
            // grants do not count: a paid checkout supersedes them (S02, FIND-096).
            // The live row is confirmed at Stripe first: a row left live by a missed
            // customer.subscription.deleted is closed, not allowed to lock the user out.
            var liveRows = await _context.UserSubscriptions
                .Where(s => s.UserId == userId && s.Source == SubscriptionSource.Stripe)
                .LiveSubscriptions()
                .NewestFirst()
                .ToListAsync();
            var closedStale = false;
            foreach (var live in liveRows)
            {
                var atStripe = await _recorder.GetLiveStatusAtStripeAsync(live);
                if (atStripe.IsLive)
                {
                    if (closedStale)
                    {
                        await _context.SaveChangesAsync();
                    }
                    throw new SubscriptionExistsException(userId, live.PlanId, live.Status, planId);
                }

                _recorder.AddStaleRowClosure(live, atStripe.Status, user.AspNetUserId, DateTime.UtcNow,
                    $"before checkout for plan {planId}", replacedBy: null, checkoutSessionId: null);
                closedStale = true;
            }
            if (closedStale)
            {
                await _context.SaveChangesAsync();
                await _cacheService.RemoveAsync($"user_subscription:{userId}");
                await _metricsService.IncrementCounterAsync("checkout_closed_stale_row");
            }

            var stripeCustomer = await _stripe.GetOrCreateStripeCustomerAsync(user);

            var stripePriceId = await _stripe.GetStripePriceIdAsync(planId, billingInterval);
            if (string.IsNullOrEmpty(stripePriceId))
            {
                throw new InvalidOperationException(
                    $"Stripe price not found for plan: {planId} ({billingInterval})");
            }

            var options = new SessionCreateOptions
            {
                Customer = stripeCustomer.Id,
                PaymentMethodTypes = new List<string> { "card" },
                Mode = "subscription",
                LineItems = new List<SessionLineItemOptions>
                {
                    new()
                    {
                        Price = stripePriceId,
                        Quantity = 1,
                    },
                },
                SuccessUrl = successUrl + "?session_id={CHECKOUT_SESSION_ID}",
                CancelUrl = cancelUrl,
                Metadata = new Dictionary<string, string>
                {
                    ["user_id"] = userId.ToString(),
                    ["plan_id"] = planId,
                    ["interval"] = billingInterval
                },
                SubscriptionData = new SessionSubscriptionDataOptions
                {
                    Metadata = new Dictionary<string, string>
                    {
                        ["user_id"] = userId.ToString(),
                        ["plan_id"] = planId,
                        ["interval"] = billingInterval
                    }
                }
            };

            if (plan.TrialPeriodDays > 0)
            {
                options.SubscriptionData.TrialPeriodDays = plan.TrialPeriodDays;
            }

            var session = await _stripe.CheckoutSessions.CreateAsync(options);

            await _metricsService.IncrementCounterAsync("checkout_sessions_created",
                new Dictionary<string, string> { ["plan"] = planId, ["interval"] = billingInterval });

            _structuredLogging.LogBusinessOperation("CreateCheckoutSession", "SubscriptionCheckoutService",
                LogLevel.Information,
                $"Successfully created checkout session {session.Id} for user {userId}",
                correlationId: correlationId);

            return new CheckoutSessionResult
            {
                SessionId = session.Id,
                Url = session.Url
            };
        }
        catch (SubscriptionExistsException ex)
        {
            await _metricsService.IncrementCounterAsync("checkout_refused_subscription_exists",
                new Dictionary<string, string> { ["plan"] = planId });
            _logger.LogInformation(
                "Checkout refused for user {UserId}: live {CurrentPlanId} subscription ({CurrentStatus}) exists; requested {PlanId}",
                userId, ex.CurrentPlanId, ex.CurrentStatus, planId);
            throw;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("checkout_session_errors");
            _structuredLogging.LogError(ex, "CreateCheckoutSession", "SubscriptionCheckoutService",
                $"Error creating checkout session for user {userId}", correlationId: correlationId);
            throw;
        }
    }

    public async Task HandleCheckoutSessionCompletedAsync(Session session)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            if (!session.Metadata.TryGetValue("user_id", out var userIdStr) || !int.TryParse(userIdStr, out var userId))
            {
                _logger.LogError("Checkout session {SessionId} missing user_id metadata", session.Id);
                return;
            }

            if (!session.Metadata.TryGetValue("plan_id", out var planId))
            {
                _logger.LogError("Checkout session {SessionId} missing plan_id metadata", session.Id);
                return;
            }

            _structuredLogging.LogBusinessOperation("HandleCheckoutSessionCompleted", "SubscriptionCheckoutService",
                LogLevel.Information,
                $"Processing completed checkout for user {userId}, plan {planId}",
                correlationId: correlationId);

            var stripeSubscription = await _stripe.Subscriptions.GetAsync(session.SubscriptionId);

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                _logger.LogError("User {UserId} not found for checkout session {SessionId}", userId, session.Id);
                return;
            }

            var plan = SubscriptionPlanCatalog.PredefinedPlans.GetValueOrDefault(planId);
            if (plan == null)
            {
                _logger.LogError("Plan {PlanId} not found for checkout session {SessionId}", planId, session.Id);
                return;
            }

            // S03 (FIND-083): one live subscription per user. The checkout guard refuses a
            // second session, but two sessions opened before either completed (two tabs, a
            // retried redirect) still both complete. When this completion's subscription is
            // not the user's recorded live one, the recorded (older) one is kept and this
            // newer one is cancelled at Stripe — unless Stripe says the recorded one has in
            // fact ended, in which case that row is stale and is closed instead.
            // Two passes at most: the second only runs when a concurrent completion recorded
            // a live row between the pre-check and the locked write.
            for (var pass = 0; ; pass++)
            {
                var recorded = await _recorder.FindOtherLiveStripeRowAsync(userId, stripeSubscription.Id);
                SubscriptionCheckoutRecorder.StaleRow? stale = null;
                if (recorded != null)
                {
                    var recordedAtStripe = await _recorder.GetLiveStatusAtStripeAsync(recorded);
                    if (recordedAtStripe.IsLive)
                    {
                        await _recorder.ResolveDuplicateCheckoutAsync(session, user, plan, stripeSubscription, recorded);
                        return;
                    }
                    stale = new SubscriptionCheckoutRecorder.StaleRow(recorded.Id, recordedAtStripe.Status);
                }

                var outcome = await _recorder.RecordCheckoutAsync(session, user, plan, stripeSubscription, stale);
                if (outcome.Recorded)
                {
                    await _cacheService.RemoveAsync($"user_subscription:{userId}");
                    await CountAfterCommitAsync("checkout_completed",
                        new Dictionary<string, string> { ["plan"] = planId });
                    if (outcome.SupersededGrants > 0)
                    {
                        await CountAfterCommitAsync("admin_grant_superseded_by_checkout");
                    }
                    if (stale != null)
                    {
                        await CountAfterCommitAsync("checkout_completed_closed_stale_row");
                    }

                    _logger.LogInformation(
                        "Checkout completed for user {UserId}, plan {PlanId}, subscription {SubscriptionId}",
                        userId, planId, stripeSubscription.Id);
                    return;
                }

                if (pass >= 1)
                {
                    throw new InvalidOperationException(
                        $"Checkout {session.Id}: user {userId}'s live subscription kept changing while the completion was recorded");
                }
            }
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("checkout_completion_errors");
            _structuredLogging.LogError(ex, "HandleCheckoutSessionCompleted", "SubscriptionCheckoutService",
                $"Error processing checkout session {session.Id}", correlationId: correlationId);
            throw;
        }
    }

    public Task HandleSubscriptionCreatedAsync(Stripe.Subscription subscription) =>
        // W1-3: subscription.created carries the same payload shape as
        // subscription.updated; one persistence path handles both.
        HandleSubscriptionUpdatedAsync(subscription);

    public async Task HandleSubscriptionUpdatedAsync(Stripe.Subscription subscription)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("HandleSubscriptionUpdated", "SubscriptionCheckoutService",
                LogLevel.Information, $"Processing subscription update: {subscription.Id}",
                correlationId: correlationId);

            var dbSubscription = await _context.UserSubscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subscription.Id);

            if (dbSubscription == null)
            {
                _logger.LogWarning("No database record found for subscription {SubscriptionId}", subscription.Id);
                return;
            }

            // W1-6: admin-granted plans carry synthetic Stripe IDs that should
            // never be mutated by a real Stripe webhook (the only way this
            // codepath gets here is a hash collision; safer to skip than to
            // corrupt the admin grant).
            if (dbSubscription.Source != SubscriptionSource.Stripe)
            {
                _logger.LogWarning(
                    "Skipping subscription update for non-Stripe row (id={DbId}, source={Source})",
                    dbSubscription.Id, dbSubscription.Source);
                return;
            }

            var previousStatus = dbSubscription.Status;
            var previousPlanId = dbSubscription.PlanId;
            var price = subscription.Items?.Data?.FirstOrDefault()?.Price;
            var resolvedPlanId = await ResolvePlanIdForPriceAsync(dbSubscription, price);
            var supersededGrants = 0;

            await AmbientTransaction.RunAsync(_context.Database, async _ =>
            {
                var now = DateTime.UtcNow;
                supersededGrants = 0;
                // S08 (FIND-101): a past_due update opens the grace window (first failure only).
                dbSubscription.ApplyStatus(subscription.Status, now, _pastDueGrace);
                dbSubscription.CurrentPeriodStart = subscription.CurrentPeriodStart;
                dbSubscription.CurrentPeriodEnd = subscription.CurrentPeriodEnd;
                dbSubscription.CancelAtPeriodEnd = subscription.CancelAtPeriodEnd;
                dbSubscription.UpdatedAt = now;

                // Only a price that resolved to a catalog plan is recorded: the row's price then
                // always belongs to its plan (which the no-lookup short-circuit relies on), and
                // an unknown price is re-resolved — and reported again — on every event until
                // it maps to a plan.
                if (price != null && resolvedPlanId != null)
                {
                    dbSubscription.StripePriceId = price.Id;
                    if (price.UnitAmount is { } unitAmount)
                    {
                        // S05 (FIND-082): the amount follows the price actually billed — an
                        // annual price is the yearly amount, not the plan's monthly one.
                        dbSubscription.AmountCents = unitAmount;
                        dbSubscription.Amount = unitAmount / 100m;
                    }
                    if (price.Recurring?.Interval is { Length: > 0 } interval)
                    {
                        dbSubscription.Interval = interval;
                    }
                }

                // S04 (FIND-106): the plan follows the price. A plan change made in the
                // Customer Portal or the Stripe dashboard arrives only as this event.
                if (resolvedPlanId != null && resolvedPlanId != previousPlanId)
                {
                    var plan = SubscriptionPlanCatalog.PredefinedPlans[resolvedPlanId];
                    dbSubscription.PlanId = resolvedPlanId;
                    if (price?.UnitAmount == null)
                    {
                        dbSubscription.Amount = plan.PriceFor(
                            BillingInterval.Normalize(dbSubscription.Interval) ?? BillingInterval.Month) ?? plan.Price;
                    }
                    dbSubscription.Currency = plan.Currency.ToUpperInvariant();
                }

                // S10 (FIND-103): the scheduled downgrade took effect — the schedule switched
                // the price at the period end — so nothing is pending any more.
                if (dbSubscription.PendingPlanId != null
                    && dbSubscription.PlanId == dbSubscription.PendingPlanId
                    && BillingInterval.Normalize(dbSubscription.Interval) == BillingInterval.Normalize(dbSubscription.PendingInterval))
                {
                    dbSubscription.ClearPendingChange();
                }

                var planChanged = dbSubscription.PlanId != previousPlanId;
                if (planChanged || dbSubscription.Status != previousStatus)
                {
                    _context.SubscriptionHistories.Add(new Models.Subscription.SubscriptionHistory
                    {
                        UserSubscriptionId = dbSubscription.Id,
                        SubscriptionId = dbSubscription.Id,
                        UserId = dbSubscription.UserId,
                        AspNetUserId = dbSubscription.AspNetUserId,
                        EventType = "subscription_updated",
                        Action = planChanged ? "plan_changed" : "status_change",
                        Description = planChanged
                            ? $"Stripe subscription {subscription.Id} moved from plan {previousPlanId} to {dbSubscription.PlanId} (price {price?.Id})."
                            : $"Stripe subscription {subscription.Id} status {previousStatus} -> {dbSubscription.Status}.",
                        PreviousStatus = previousStatus,
                        NewStatus = dbSubscription.Status,
                        PreviousPlanId = previousPlanId,
                        NewPlanId = dbSubscription.PlanId,
                        AmountCents = price?.UnitAmount,
                        Currency = price?.Currency?.ToUpperInvariant(),
                        IsSuccess = true,
                        EventDate = now,
                        CreatedAt = now,
                        Metadata = JsonSerializer.Serialize(new
                        {
                            stripe_subscription_id = subscription.Id,
                            stripe_price_id = price?.Id,
                        }),
                    });
                }

                // S02: an entitled paid row ends any grant still live beside it (a late renewal),
                // as checkout does, so every reader resolves to the paid row.
                supersededGrants = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(_context, dbSubscription,
                    "customer.subscription.updated", new { stripe_subscription_id = subscription.Id }, now);

                await _context.SaveChangesAsync();
            });

            if (supersededGrants > 0)
            {
                await CountAfterCommitAsync("admin_grant_superseded_by_renewal");
            }

            if (dbSubscription.PlanId != previousPlanId)
            {
                await CountAfterCommitAsync("subscription_plan_synced_from_webhook",
                    new Dictionary<string, string> { ["plan"] = dbSubscription.PlanId });
            }

            await _cacheService.RemoveAsync($"user_subscription:{dbSubscription.UserId}");

            _logger.LogInformation(
                "Subscription {SubscriptionId} updated: {PreviousStatus} -> {NewStatus}",
                subscription.Id, previousStatus, subscription.Status);
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_update_webhook_errors");
            _structuredLogging.LogError(ex, "HandleSubscriptionUpdated", "SubscriptionCheckoutService",
                $"Error processing subscription update: {subscription.Id}", correlationId: correlationId);
            throw;
        }
    }

    /// <summary>
    /// S04 (FIND-106): maps the subscription's price to a catalog plan. The price the row
    /// already carries keeps the row's plan (no lookup): the handler records a price only once it
    /// resolved to a plan, so the row's price is known to belong to it. Otherwise the <c>plan_id</c> metadata
    /// the app stamps on its prices and products is read from the event payload, falling back
    /// to Stripe. Only ids in <see cref="SubscriptionPlanCatalog.PredefinedPlans"/> count; an
    /// unknown price is logged as an error, counted, and leaves the plan unchanged (null).
    /// </summary>
    private async Task<string?> ResolvePlanIdForPriceAsync(UserSubscription row, Price? price)
    {
        if (price == null || string.IsNullOrEmpty(price.Id))
        {
            return null;
        }

        if (price.Id == row.StripePriceId && SubscriptionPlanCatalog.PredefinedPlans.ContainsKey(row.PlanId))
        {
            return row.PlanId;
        }

        var planId = SubscriptionPlanCatalog.PlanIdFromMetadata(price.Metadata)
                     ?? SubscriptionPlanCatalog.PlanIdFromMetadata(price.Product?.Metadata)
                     ?? await _stripe.ResolvePlanIdForPriceAsync(price.Id, price.ProductId);
        if (planId == null)
        {
            _logger.LogError(
                "Stripe subscription {SubscriptionId} moved to price {PriceId}, which maps to no catalog plan; PlanId stays {PlanId}",
                row.StripeSubscriptionId, price.Id, row.PlanId);
            await CountAfterCommitAsync("subscription_update_unknown_price",
                new Dictionary<string, string> { ["price"] = price.Id });
        }

        return planId;
    }

    /// <summary>
    /// S04 (FIND-106): a webhook handler's success counter counts committed work only. Inside
    /// the webhook's transaction it is queued and recorded after the commit (dropped if the event
    /// rolls back or is retried); outside any transaction it is recorded now.
    /// </summary>
    private Task CountAfterCommitAsync(string name, Dictionary<string, string>? tags = null) =>
        AmbientTransaction.AfterCommitAsync(_context.Database,
            () => _metricsService.IncrementCounterAsync(name, tags));

    public async Task HandleSubscriptionDeletedAsync(Stripe.Subscription subscription)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("HandleSubscriptionDeleted", "SubscriptionCheckoutService",
                LogLevel.Information, $"Processing subscription deletion: {subscription.Id}",
                correlationId: correlationId);

            var dbSubscription = await _context.UserSubscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == subscription.Id);

            if (dbSubscription == null)
            {
                _logger.LogWarning("No database record found for deleted subscription {SubscriptionId}",
                    subscription.Id);
                return;
            }

            // W1-6: skip admin-granted rows — admin revocation is the only path.
            if (dbSubscription.Source != SubscriptionSource.Stripe)
            {
                _logger.LogWarning(
                    "Skipping subscription deletion for non-Stripe row (id={DbId}, source={Source})",
                    dbSubscription.Id, dbSubscription.Source);
                return;
            }

            await AmbientTransaction.RunAsync(_context.Database, async _ =>
            {
                dbSubscription.ApplyStatus(SubscriptionStatus.Canceled, DateTime.UtcNow, _pastDueGrace);
                dbSubscription.CanceledAt = DateTime.UtcNow;
                dbSubscription.EndedAt = DateTime.UtcNow;
                // S10: an ended subscription changes plan no more.
                dbSubscription.ClearPendingChange();
                dbSubscription.UpdatedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            });

            await _cacheService.RemoveAsync($"user_subscription:{dbSubscription.UserId}");

            _logger.LogInformation(
                "Subscription {SubscriptionId} canceled for user {UserId}",
                subscription.Id, dbSubscription.UserId);
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_deletion_webhook_errors");
            _structuredLogging.LogError(ex, "HandleSubscriptionDeleted", "SubscriptionCheckoutService",
                $"Error processing subscription deletion: {subscription.Id}", correlationId: correlationId);
            throw;
        }
    }

    public Task HandleSubscriptionScheduleEndedAsync(Stripe.SubscriptionSchedule schedule) =>
        PendingPlanChanges.ClearOnScheduleEndedAsync(_context, _cacheService, _logger, schedule);

    public async Task HandlePaymentFailedAsync(Stripe.Invoice invoice)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("HandlePaymentFailed", "SubscriptionCheckoutService",
                LogLevel.Warning, $"Processing failed payment for invoice: {invoice.Id}",
                correlationId: correlationId);

            if (string.IsNullOrEmpty(invoice.SubscriptionId))
            {
                _logger.LogWarning("Invoice {InvoiceId} has no subscription ID", invoice.Id);
                return;
            }

            var dbSubscription = await _context.UserSubscriptions
                .FirstOrDefaultAsync(s => s.StripeSubscriptionId == invoice.SubscriptionId);

            if (dbSubscription == null)
            {
                _logger.LogWarning(
                    "No database record for failed-payment invoice {InvoiceId} subscription {SubscriptionId}",
                    invoice.Id, invoice.SubscriptionId);
                await CountAfterCommitAsync("subscription_payments_failed");
                return;
            }

            // W1-6: admin-granted plans have no real billing.
            if (dbSubscription.Source != SubscriptionSource.Stripe)
            {
                _logger.LogWarning(
                    "Skipping payment-failed for non-Stripe row (id={DbId}, source={Source})",
                    dbSubscription.Id, dbSubscription.Source);
                await CountAfterCommitAsync("subscription_payments_failed");
                return;
            }

            // W1-4: actually do something. Flip to past_due, record history,
            // emit a metric the dunning dashboard can surface.
            // S08 (FIND-101): the first failure opens the grace window; the user keeps
            // the plan until PastDueGraceEndsAt while Stripe retries the card. A later
            // retry failing does not move the deadline.
            var previousStatus = dbSubscription.Status;
            await AmbientTransaction.RunAsync(_context.Database, async _ =>
            {
                var now = DateTime.UtcNow;
                dbSubscription.ApplyStatus(SubscriptionStatus.PastDue, now, _pastDueGrace);
                dbSubscription.UpdatedAt = now;

                _context.SubscriptionHistories.Add(new Models.Subscription.SubscriptionHistory
                {
                    UserSubscriptionId = dbSubscription.Id,
                    SubscriptionId = dbSubscription.Id,
                    UserId = dbSubscription.UserId,
                    AspNetUserId = dbSubscription.AspNetUserId,
                    EventType = "payment_failed",
                    Action = "status_change",
                    Description = $"Payment failed for invoice {invoice.Id}; status flipped to past_due, plan kept until {dbSubscription.PastDueGraceEndsAt:o}.",
                    PreviousStatus = previousStatus,
                    NewStatus = SubscriptionStatus.PastDue,
                    PreviousPlanId = dbSubscription.PlanId,
                    NewPlanId = dbSubscription.PlanId,
                    AmountCents = invoice.AmountDue,
                    Currency = invoice.Currency?.ToUpperInvariant(),
                    IsSuccess = false,
                    ErrorDetails = invoice.Status,
                });

                await _context.SaveChangesAsync();
            });

            await _cacheService.RemoveAsync($"user_subscription:{dbSubscription.UserId}");

            _logger.LogWarning(
                "Payment failed for subscription {SubscriptionId}, user {UserId}, invoice {InvoiceId}: {Previous} -> past_due",
                invoice.SubscriptionId, dbSubscription.UserId, invoice.Id, previousStatus);

            await CountAfterCommitAsync("subscription_payments_failed");
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("payment_failed_webhook_errors");
            _structuredLogging.LogError(ex, "HandlePaymentFailed", "SubscriptionCheckoutService",
                $"Error processing failed payment for invoice: {invoice.Id}", correlationId: correlationId);
            throw;
        }
    }

    /// <summary>
    /// W1-3: <c>invoice.payment_succeeded</c> previously lived in the dead
    /// <c>StripeWebhookHandler.ProcessWebhookAsync</c> path. Touches
    /// <see cref="UserSubscription.LastPaymentAt"/> and resets status if
    /// the row had been flipped to past_due by a prior failure.
    /// </summary>
    public async Task HandlePaymentSucceededAsync(Stripe.Invoice invoice)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();

        if (string.IsNullOrEmpty(invoice.SubscriptionId))
        {
            return;
        }

        var dbSubscription = await _context.UserSubscriptions
            .FirstOrDefaultAsync(s => s.StripeSubscriptionId == invoice.SubscriptionId);

        if (dbSubscription == null || dbSubscription.Source != SubscriptionSource.Stripe)
        {
            return;
        }

        var supersededGrants = 0;
        await AmbientTransaction.RunAsync(_context.Database, async _ =>
        {
            var now = DateTime.UtcNow;
            supersededGrants = 0;
            dbSubscription.LastPaymentAt = now;
            // S08 (FIND-101): a paid invoice recovers a past_due or unpaid subscription and
            // closes its grace window.
            if (dbSubscription.Status is SubscriptionStatus.PastDue or SubscriptionStatus.Unpaid)
            {
                dbSubscription.ApplyStatus(SubscriptionStatus.Active, now, _pastDueGrace);
            }
            dbSubscription.UpdatedAt = now;
            // S02: as in subscription.updated, an entitled paid row ends a grant left beside it.
            supersededGrants = await AdminGrantSupersession.EndLiveGrantsIfEntitledAsync(_context, dbSubscription,
                "invoice.payment_succeeded", new { stripe_subscription_id = invoice.SubscriptionId, stripe_invoice_id = invoice.Id }, now);
            await _context.SaveChangesAsync();
        });

        await _cacheService.RemoveAsync($"user_subscription:{dbSubscription.UserId}");
        await CountAfterCommitAsync("subscription_payments_succeeded");
        if (supersededGrants > 0)
        {
            await CountAfterCommitAsync("admin_grant_superseded_by_renewal");
        }
    }

    /// <summary>
    /// W1-3: log + metric only for now. Notification delivery wires in via
    /// Wave 5 (notifications loop closure).
    /// </summary>
    public Task HandleTrialWillEndAsync(Stripe.Subscription subscription)
    {
        _logger.LogInformation(
            "Trial ending soon for subscription {SubscriptionId} (trial_end={TrialEnd})",
            subscription.Id, subscription.TrialEnd);
        return CountAfterCommitAsync("subscription_trial_will_end");
    }

    /// <summary>
    /// W1-3: <c>customer.deleted</c> nukes the customer in Stripe — every
    /// local subscription tied to that customer is now orphaned and must
    /// be flipped to canceled (only Source=stripe rows; admin grants stay).
    /// </summary>
    public async Task HandleCustomerDeletedAsync(Stripe.Customer customer)
    {
        if (string.IsNullOrEmpty(customer.Id)) return;

        var rows = await _context.UserSubscriptions
            .Where(s => s.StripeCustomerId == customer.Id
                     && s.Source == SubscriptionSource.Stripe
                     && s.Status != SubscriptionStatus.Canceled)
            .ToListAsync();

        if (rows.Count == 0) return;

        foreach (var sub in rows)
        {
            var previousStatus = sub.Status;
            sub.ApplyStatus(SubscriptionStatus.Canceled, DateTime.UtcNow, _pastDueGrace);
            sub.CanceledAt = DateTime.UtcNow;
            sub.EndedAt = DateTime.UtcNow;
            sub.UpdatedAt = DateTime.UtcNow;

            _context.SubscriptionHistories.Add(new Models.Subscription.SubscriptionHistory
            {
                UserSubscriptionId = sub.Id,
                SubscriptionId = sub.Id,
                UserId = sub.UserId,
                AspNetUserId = sub.AspNetUserId,
                EventType = "customer_deleted",
                Action = "status_change",
                Description = $"Stripe customer {customer.Id} deleted; all subs canceled.",
                PreviousStatus = previousStatus,
                NewStatus = SubscriptionStatus.Canceled,
                PreviousPlanId = sub.PlanId,
                NewPlanId = sub.PlanId,
                IsSuccess = true,
            });
        }

        await _context.SaveChangesAsync();
        foreach (var sub in rows)
        {
            await _cacheService.RemoveAsync($"user_subscription:{sub.UserId}");
        }

        _logger.LogWarning(
            "Stripe customer {CustomerId} deleted; canceled {Count} local subscriptions",
            customer.Id, rows.Count);
    }
}
