using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Notifications;
using SailNexus.Infrastructure;
using SailNexus.Models.Enums;
using SailNexus.Models.Subscription;
using SailNexus.Monitoring;
using Microsoft.Extensions.Options;
using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// Concrete <see cref="ISubscriptionLifecycleService"/> — preserves the four
/// core CRUD paths from the god-class byte-for-byte: the Stripe-sync-on-read
/// in <see cref="GetUserSubscriptionAsync"/>, the
/// payment-method-attach + customer-update + subscription-create + DB-transaction
/// sequence in <see cref="CreateSubscriptionAsync"/> (including the
/// execution-strategy retry-safe wrapper), the price-id + cancel-at-period-end
/// + metadata diffing in <see cref="UpdateSubscriptionAsync"/>, and the two
/// cancellation modes (immediate vs. period-end) in
/// <see cref="CancelSubscriptionAsync"/>. All Stripe interactions go through
/// the shared <see cref="ISubscriptionStripeContext"/>.
/// </summary>
public sealed class SubscriptionLifecycleService : ISubscriptionLifecycleService
{
    private readonly ILogger<SubscriptionLifecycleService> _logger;
    private readonly IStructuredLoggingService _structuredLogging;
    private readonly SailboatNexusContext _context;
    private readonly ICacheService _cacheService;
    private readonly IMetricsService _metricsService;
    private readonly ISubscriptionStripeContext _stripe;
    private readonly TimeSpan _pastDueGrace;
    private readonly PendingPlanChanges _schedules;

    public SubscriptionLifecycleService(
        ILogger<SubscriptionLifecycleService> logger,
        IStructuredLoggingService structuredLogging,
        SailboatNexusContext context,
        ICacheService cacheService,
        IMetricsService metricsService,
        ISubscriptionStripeContext stripe,
        IOptions<SubscriptionGraceOptions>? graceOptions = null)
    {
        _pastDueGrace = SubscriptionGraceOptions.Resolve(graceOptions);
        _logger = logger;
        _structuredLogging = structuredLogging;
        _context = context;
        _cacheService = cacheService;
        _metricsService = metricsService;
        _stripe = stripe;
        _schedules = new PendingPlanChanges(stripe, logger);
    }

    public async Task<SubscriptionDto?> GetUserSubscriptionAsync(int userId)
    {
        try
        {
            var correlationId = _structuredLogging.GetCurrentCorrelationId();
            _structuredLogging.LogBusinessOperation("GetUserSubscription", "SubscriptionLifecycleService",
                LogLevel.Information, $"Fetching subscription for user {userId}", correlationId: correlationId);

            var dbSubscription = await _context.UserSubscriptions
                .Include(s => s.User)
                .Where(s => s.UserId == userId)
                .ActiveSubscriptions()
                .NewestFirst()
                .FirstOrDefaultAsync();

            if (dbSubscription == null)
            {
                return null;
            }

            // Sync with Stripe. S02: only a Stripe row has a subscription there; a grant is never looked up.
            if (_stripe.IsStripeConfigured && dbSubscription.Source == SubscriptionSource.Stripe && !string.IsNullOrEmpty(dbSubscription.StripeSubscriptionId))
            {
                try
                {
                    var stripeSubscription = await _stripe.Subscriptions.GetAsync(dbSubscription.StripeSubscriptionId);

                    if (stripeSubscription.Status != dbSubscription.Status)
                    {
                        dbSubscription.ApplyStatus(stripeSubscription.Status, DateTime.UtcNow, _pastDueGrace);
                        dbSubscription.CurrentPeriodStart = stripeSubscription.CurrentPeriodStart;
                        dbSubscription.CurrentPeriodEnd = stripeSubscription.CurrentPeriodEnd;
                        dbSubscription.UpdatedAt = DateTime.UtcNow;

                        await _context.SaveChangesAsync();
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to sync subscription {SubscriptionId} with Stripe",
                        dbSubscription.StripeSubscriptionId);
                }
            }

            var dto = new SubscriptionDto
            {
                Id = dbSubscription.StripeSubscriptionId ?? dbSubscription.Id.ToString(),
                PlanId = dbSubscription.PlanId,
                Status = dbSubscription.Status,
                CurrentPeriodStart = dbSubscription.CurrentPeriodStart,
                CurrentPeriodEnd = dbSubscription.CurrentPeriodEnd,
                Amount = dbSubscription.Amount,
                Interval = BillingInterval.Normalize(dbSubscription.Interval) ?? BillingInterval.Month,
                Currency = dbSubscription.Currency,
                IsActive = dbSubscription.IsActive,
                CancelAtPeriodEnd = dbSubscription.CancelAtPeriodEnd,
                TrialStart = dbSubscription.TrialStart,
                TrialEnd = dbSubscription.TrialEnd,
                PendingPlanId = dbSubscription.PendingPlanId,
                PendingInterval = dbSubscription.PendingInterval,
                PendingChangeAt = dbSubscription.PendingChangeAt,
                Source = dbSubscription.Source,
                Metadata = string.IsNullOrEmpty(dbSubscription.Metadata)
                    ? new Dictionary<string, string>()
                    : JsonSerializer.Deserialize<Dictionary<string, string>>(dbSubscription.Metadata)
                        ?? new Dictionary<string, string>()
            };

            await _metricsService.IncrementCounterAsync("user_subscription_retrieved");

            return dto;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("user_subscription_errors");
            _structuredLogging.LogError(ex, "GetUserSubscription", "SubscriptionLifecycleService",
                $"Error fetching subscription for user {userId}");
            throw;
        }
    }

    public async Task<PastDueSubscriptionState?> GetPastDueStateAsync(int userId)
    {
        var row = await _context.UserSubscriptions
            .AsNoTracking()
            .Where(s => s.UserId == userId)
            .PaymentOwedSubscriptions()
            .NewestFirst()
            .Select(s => new { s.PlanId, s.Status, s.PastDueGraceEndsAt })
            .FirstOrDefaultAsync();

        return row == null ? null : new PastDueSubscriptionState(row.PlanId, row.Status, row.PastDueGraceEndsAt);
    }

    public async Task<SubscriptionDto> CreateSubscriptionAsync(int userId, CreateSubscriptionRequest request)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("CreateSubscription", "SubscriptionLifecycleService",
                LogLevel.Information, $"Creating subscription for user {userId} with plan {request.PlanId}",
                correlationId: correlationId);

            // S06 (FIND-104): the direct-subscribe path sells exactly what checkout sells.
            var plan = SubscriptionPlanCatalog.RequirePurchasable(request.PlanId);

            // S05 (FIND-082): subscribe on the price for the interval the user picked.
            var billingInterval = BillingInterval.Normalize(request.Interval)
                ?? throw new ArgumentException($"Invalid billing interval: {request.Interval}");
            var planAmount = plan.PriceFor(billingInterval)
                ?? throw new ArgumentException($"Plan {request.PlanId} is not sold per {billingInterval}");

            var existingSubscription = await GetUserSubscriptionAsync(userId);
            if (existingSubscription?.IsActive == true)
            {
                throw new InvalidOperationException("User already has an active subscription");
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null)
            {
                throw new ArgumentException($"User not found: {userId}");
            }

            var stripeCustomer = await _stripe.GetOrCreateStripeCustomerAsync(user);

            if (!string.IsNullOrEmpty(request.PaymentMethodId))
            {
                await _stripe.PaymentMethods.AttachAsync(request.PaymentMethodId, new PaymentMethodAttachOptions
                {
                    Customer = stripeCustomer.Id
                });

                await _stripe.Customers.UpdateAsync(stripeCustomer.Id, new CustomerUpdateOptions
                {
                    InvoiceSettings = new CustomerInvoiceSettingsOptions
                    {
                        DefaultPaymentMethod = request.PaymentMethodId
                    }
                });
            }

            var stripePriceId = await _stripe.GetStripePriceIdAsync(plan.Id, billingInterval);
            if (string.IsNullOrEmpty(stripePriceId))
            {
                throw new InvalidOperationException($"Stripe price not found for plan: {plan.Id} ({billingInterval})");
            }

            var subscriptionCreateOptions = new SubscriptionCreateOptions
            {
                Customer = stripeCustomer.Id,
                Items = new List<SubscriptionItemOptions>
                {
                    new() { Price = stripePriceId }
                },
                PaymentBehavior = "default_incomplete",
                PaymentSettings = new SubscriptionPaymentSettingsOptions
                {
                    SaveDefaultPaymentMethod = "on_subscription"
                },
                Expand = new List<string> { "latest_invoice.payment_intent", "pending_setup_intent" },
                Metadata = new Dictionary<string, string>
                {
                    ["user_id"] = user.AspNetUserId,
                    ["plan_id"] = request.PlanId,
                    ["created_via"] = "api"
                }
            };

            if (plan.TrialPeriodDays > 0)
            {
                subscriptionCreateOptions.TrialPeriodDays = plan.TrialPeriodDays;
            }

            if (request.Metadata?.Any() == true)
            {
                foreach (var item in request.Metadata)
                {
                    subscriptionCreateOptions.Metadata[item.Key] = item.Value;
                }
            }

            // Stripe create — external API call, no transaction retry.
            var stripeSubscription = await _stripe.Subscriptions.CreateAsync(subscriptionCreateOptions);

            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var dbSubscription = new UserSubscription
                    {
                        UserId = userId,
                        AspNetUserId = user.AspNetUserId,
                        StripeSubscriptionId = stripeSubscription.Id,
                        StripeCustomerId = stripeCustomer.Id,
                        StripePriceId = stripeSubscription.Items.First().Price.Id,
                        PlanId = request.PlanId,
                        Status = stripeSubscription.Status,
                        Amount = planAmount,
                        AmountCents = plan.UnitAmountFor(billingInterval)!.Value,
                        Interval = billingInterval,
                        Currency = plan.Currency,
                        CurrentPeriodStart = stripeSubscription.CurrentPeriodStart,
                        CurrentPeriodEnd = stripeSubscription.CurrentPeriodEnd,
                        TrialStart = stripeSubscription.TrialStart,
                        TrialEnd = stripeSubscription.TrialEnd,
                        CancelAtPeriodEnd = stripeSubscription.CancelAtPeriodEnd,
                        CreatedAt = DateTime.UtcNow,
                        UpdatedAt = DateTime.UtcNow,
                        Metadata = request.Metadata?.Any() == true
                            ? JsonSerializer.Serialize(request.Metadata)
                            : null
                    };

                    _context.UserSubscriptions.Add(dbSubscription);

                    var historyEntry = new SubscriptionHistory
                    {
                        SubscriptionId = dbSubscription.Id,
                        UserId = userId,
                        AspNetUserId = user.AspNetUserId,
                        Action = "created",
                        EventType = "created",
                        PreviousStatus = null,
                        NewStatus = stripeSubscription.Status,
                        Amount = planAmount,
                        Currency = plan.Currency,
                        Description = $"Subscription created for plan: {plan.Name}",
                        CreatedAt = DateTime.UtcNow,
                        Metadata = JsonSerializer.Serialize(new
                        {
                            stripe_subscription_id = stripeSubscription.Id,
                            plan_id = request.PlanId
                        })
                    };

                    _context.SubscriptionHistories.Add(historyEntry);

                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            await _metricsService.IncrementCounterAsync("subscriptions_created",
                new Dictionary<string, string> { ["plan"] = request.PlanId });
            await _metricsService.RecordGaugeAsync("subscription_value", (double)planAmount);

            _structuredLogging.LogBusinessOperation("CreateSubscription", "SubscriptionLifecycleService",
                LogLevel.Information,
                $"Successfully created subscription {stripeSubscription.Id} for user {userId}",
                correlationId: correlationId);

            await _cacheService.RemoveAsync($"user_subscription:{userId}");
            await _cacheService.RemoveAsync("subscription_plans");

            return new SubscriptionDto
            {
                Id = stripeSubscription.Id,
                PlanId = request.PlanId,
                Status = stripeSubscription.Status,
                CurrentPeriodStart = stripeSubscription.CurrentPeriodStart,
                CurrentPeriodEnd = stripeSubscription.CurrentPeriodEnd,
                Amount = planAmount,
                Interval = billingInterval,
                Currency = plan.Currency,
                IsActive = stripeSubscription.Status == SubscriptionStatus.Active
                    || stripeSubscription.Status == SubscriptionStatus.Trialing,
                CancelAtPeriodEnd = stripeSubscription.CancelAtPeriodEnd,
                TrialStart = stripeSubscription.TrialStart,
                TrialEnd = stripeSubscription.TrialEnd,
                Metadata = request.Metadata ?? new Dictionary<string, string>(),
                ClientSecret = stripeSubscription.LatestInvoice?.PaymentIntent?.ClientSecret
                    ?? stripeSubscription.PendingSetupIntent?.ClientSecret
            };
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_creation_errors");
            _structuredLogging.LogError(ex, "CreateSubscription", "SubscriptionLifecycleService",
                $"Error creating subscription for user {userId}", correlationId: correlationId);
            throw;
        }
    }

    /// <summary>
    /// Changes the user's live subscription: plan / interval, cancel-at-period-end, metadata.
    ///
    /// S10 (FIND-103): a plan change is an upgrade or a downgrade
    /// (<see cref="SubscriptionPlanCatalog.IsDowngrade"/>). An upgrade applies now: the price
    /// is swapped with <c>proration_behavior=always_invoice</c>, so the difference is invoiced
    /// at once. A downgrade waits for the end of the period the customer already paid for: a
    /// Stripe Subscription Schedule switches the price at <c>current_period_end</c>, the row
    /// keeps its plan and records <see cref="UserSubscription.PendingPlanId"/> /
    /// <see cref="UserSubscription.PendingChangeAt"/>, and the webhook at the period end moves
    /// the plan. Choosing the current plan again, upgrading, or scheduling cancellation
    /// replaces a pending downgrade (its schedule is released).
    /// </summary>
    public async Task<SubscriptionDto> UpdateSubscriptionAsync(int userId, UpdateSubscriptionRequest request)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("UpdateSubscription", "SubscriptionLifecycleService",
                LogLevel.Information, $"Updating subscription for user {userId}", correlationId: correlationId);

            var currentSubscription = await GetUserSubscriptionAsync(userId);
            if (currentSubscription == null || !currentSubscription.IsActive)
            {
                throw new InvalidOperationException("No active subscription found for user");
            }

            var dbSubscription = await LoadStripeBackedRowAsync(userId);

            Stripe.Subscription? stripeSubscription = null;
            async Task<Stripe.Subscription> LoadStripeSubscriptionAsync() =>
                stripeSubscription ??= await _stripe.Subscriptions.GetAsync(dbSubscription.StripeSubscriptionId);

            var updateOptions = new SubscriptionUpdateOptions();
            var updatesSubscription = false;
            ScheduledDowngrade? downgrade = null;
            var replacesPendingChange = false;
            var keepsCurrentPlan = false;
            var previousPlanId = dbSubscription.PlanId;
            var previousPendingPlanId = dbSubscription.PendingPlanId;

            // S05 (FIND-082): a plan change keeps the subscription's interval (an annual
            // subscriber moving to Pro is billed Pro annually) unless the request moves it.
            var currentInterval = BillingInterval.Normalize(dbSubscription.Interval) ?? BillingInterval.Month;
            var targetInterval = request.Interval == null
                ? currentInterval
                : BillingInterval.Normalize(request.Interval)
                  ?? throw new ArgumentException($"Invalid billing interval: {request.Interval}");
            var targetPlanId = string.IsNullOrEmpty(request.PlanId) ? currentSubscription.PlanId : request.PlanId;

            if (targetPlanId != currentSubscription.PlanId || targetInterval != currentInterval)
            {
                // S06 (FIND-104): a plan change moves to a public catalog plan — a purchasable
                // one, or Free (the downgrade target). Internal fixture plans are not in the catalog.
                if (!SubscriptionPlanCatalog.PredefinedPlans.TryGetValue(targetPlanId, out var newPlan)
                    || !(newPlan.Purchasable || targetPlanId == SubscriptionPlanCatalog.FreePlanId))
                {
                    throw new PlanNotPurchasableException(targetPlanId, $"Invalid plan ID: {targetPlanId}");
                }

                // S05 review: the kept interval is only a default. A plan not sold on it
                // (an annual subscriber downgrading to Free, which is monthly-only) moves to the
                // plan's own interval; only an explicit interval the plan lacks is refused.
                if (request.Interval == null && newPlan.PriceFor(targetInterval) == null)
                {
                    targetInterval = newPlan.Intervals.Contains(BillingInterval.Month)
                        ? BillingInterval.Month
                        : newPlan.Intervals.First();
                }

                var newAmount = newPlan.PriceFor(targetInterval)
                    ?? throw new ArgumentException($"Plan {targetPlanId} is not sold per {targetInterval}");

                // S10: a plan change and a cancellation are separate decisions; a subscription
                // already ending at the period end is reactivated before it changes plan.
                if (request.CancelAtPeriodEnd == true)
                {
                    throw new ArgumentException("A plan change and a cancellation cannot be requested together");
                }

                var isDowngrade = SubscriptionPlanCatalog.IsDowngrade(
                    currentSubscription.PlanId, currentInterval, targetPlanId, targetInterval);
                if (isDowngrade && request.CancelAtPeriodEnd.HasValue)
                {
                    throw new ArgumentException("A downgrade and a cancellation change cannot be requested together");
                }
                if (isDowngrade && dbSubscription.CancelAtPeriodEnd)
                {
                    throw new ArgumentException(
                        "This subscription ends at the end of the billing period. Reactivate it before changing plan.");
                }

                var stripePriceId = await _stripe.GetStripePriceIdAsync(targetPlanId, targetInterval);
                if (string.IsNullOrEmpty(stripePriceId))
                {
                    throw new InvalidOperationException(
                        $"Stripe price not found for plan: {targetPlanId} ({targetInterval})");
                }

                if (isDowngrade)
                {
                    // A downgrade on top of a pending one replaces it (its schedule is released below).
                    downgrade = new ScheduledDowngrade(targetPlanId, targetInterval, stripePriceId);
                }
                else
                {
                    updateOptions.Items = new List<SubscriptionItemOptions>
                    {
                        new()
                        {
                            Id = (await LoadStripeSubscriptionAsync()).Items.Data[0].Id,
                            Price = stripePriceId
                        }
                    };
                    // S10 (FIND-103): an upgrade is billed now — the prorated difference is
                    // invoiced immediately rather than waiting for the next renewal.
                    updateOptions.ProrationBehavior = "always_invoice";
                    updatesSubscription = true;
                    replacesPendingChange = true;

                    dbSubscription.PlanId = targetPlanId;
                    dbSubscription.StripePriceId = stripePriceId;
                    dbSubscription.Interval = targetInterval;
                    dbSubscription.Amount = newAmount;
                    dbSubscription.AmountCents = newPlan.UnitAmountFor(targetInterval)!.Value;
                }
            }
            else if (!string.IsNullOrEmpty(request.PlanId) && dbSubscription.PendingPlanId != null)
            {
                // S10: choosing the plan the user already has, while a downgrade is pending,
                // keeps it — the pending downgrade is undone.
                replacesPendingChange = true;
                keepsCurrentPlan = true;
            }

            if (request.CancelAtPeriodEnd.HasValue)
            {
                updateOptions.CancelAtPeriodEnd = request.CancelAtPeriodEnd.Value;
                dbSubscription.CancelAtPeriodEnd = request.CancelAtPeriodEnd.Value;
                updatesSubscription = true;
                // S10: Stripe refuses cancel_at_period_end on a schedule-managed subscription,
                // and a cancellation supersedes a pending downgrade anyway.
                if (request.CancelAtPeriodEnd.Value)
                {
                    replacesPendingChange = true;
                }
            }

            if (request.Metadata?.Any() == true)
            {
                updateOptions.Metadata = new Dictionary<string, string>(
                    currentSubscription.Metadata ?? new Dictionary<string, string>());
                foreach (var item in request.Metadata)
                {
                    updateOptions.Metadata[item.Key] = item.Value;
                }
                dbSubscription.Metadata = JsonSerializer.Serialize(updateOptions.Metadata);
                updatesSubscription = true;
            }

            if (!updatesSubscription && downgrade == null && !replacesPendingChange)
            {
                return currentSubscription;
            }

            // Stripe calls — external API, no transaction retry. A pending downgrade's
            // schedule is released first: the subscription then bills on its own again.
            if (replacesPendingChange)
            {
                await _schedules.ReleasePendingAsync(stripeSubscription, dbSubscription);
            }

            string? scheduleId = null;
            if (downgrade != null)
            {
                var live = await LoadStripeSubscriptionAsync();
                // The schedule of a pending downgrade being replaced — or one the row does not
                // know about, left by a change made outside the app — is released first: one
                // schedule at a time manages a subscription.
                if (!string.IsNullOrEmpty(live.ScheduleId))
                {
                    await _stripe.SubscriptionSchedules.ReleaseAsync(live.ScheduleId);
                    live.ScheduleId = null;
                }
                scheduleId = await _schedules.ScheduleDowngradeAsync(live, downgrade.StripePriceId);
            }

            var resultSubscription = updatesSubscription
                ? await _stripe.Subscriptions.UpdateAsync(dbSubscription.StripeSubscriptionId, updateOptions)
                : await LoadStripeSubscriptionAsync();

            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    var now = DateTime.UtcNow;
                    dbSubscription.ApplyStatus(resultSubscription.Status, now, _pastDueGrace);
                    dbSubscription.CurrentPeriodStart = resultSubscription.CurrentPeriodStart;
                    dbSubscription.CurrentPeriodEnd = resultSubscription.CurrentPeriodEnd;
                    dbSubscription.UpdatedAt = now;

                    if (replacesPendingChange || downgrade != null)
                    {
                        dbSubscription.ClearPendingChange();
                    }

                    if (downgrade != null)
                    {
                        dbSubscription.PendingPlanId = downgrade.PlanId;
                        dbSubscription.PendingInterval = downgrade.Interval;
                        dbSubscription.PendingChangeAt = resultSubscription.CurrentPeriodEnd;
                        dbSubscription.PendingScheduleId = scheduleId;
                    }

                    var (action, description) = downgrade != null
                        ? ("downgrade_scheduled",
                            $"Downgrade from {previousPlanId} to {downgrade.PlanId} ({downgrade.Interval}) scheduled for {resultSubscription.CurrentPeriodEnd:yyyy-MM-dd} (end of the paid period).")
                        : keepsCurrentPlan
                            ? ("pending_change_canceled",
                                $"Pending downgrade to {previousPendingPlanId} canceled; the subscription stays on {previousPlanId}.")
                            : ("updated", $"Subscription updated. Plan: {dbSubscription.PlanId}");

                    var historyEntry = new SubscriptionHistory
                    {
                        SubscriptionId = dbSubscription.Id,
                        UserId = userId,
                        AspNetUserId = dbSubscription.AspNetUserId,
                        Action = action,
                        EventType = action,
                        PreviousStatus = currentSubscription.Status,
                        NewStatus = resultSubscription.Status,
                        PreviousPlanId = previousPlanId,
                        NewPlanId = downgrade?.PlanId ?? dbSubscription.PlanId,
                        Amount = dbSubscription.Amount,
                        Currency = dbSubscription.Currency,
                        Description = description,
                        CreatedAt = now,
                        Metadata = JsonSerializer.Serialize(
                            request.Metadata ?? new Dictionary<string, string>())
                    };

                    _context.SubscriptionHistories.Add(historyEntry);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            await _cacheService.RemoveAsync($"user_subscription:{userId}");

            if (downgrade != null)
            {
                await _metricsService.IncrementCounterAsync("subscription_downgrades_scheduled",
                    new Dictionary<string, string> { ["plan"] = downgrade.PlanId });
            }
            else
            {
                await _metricsService.IncrementCounterAsync("subscriptions_updated",
                    new Dictionary<string, string> { ["plan"] = dbSubscription.PlanId });
            }

            return await GetUserSubscriptionAsync(userId)
                ?? throw new InvalidOperationException("Failed to retrieve updated subscription");
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_update_errors");
            _structuredLogging.LogError(ex, "UpdateSubscription", "SubscriptionLifecycleService",
                $"Error updating subscription for user {userId}", correlationId: correlationId);
            throw;
        }
    }

    private sealed record ScheduledDowngrade(string PlanId, string Interval, string StripePriceId);

    /// <summary>The entitled row a Stripe action (change plan, cancel) acts on. S12 (FIND-105): a
    /// complimentary grant has no Stripe subscription behind it — refused before any Stripe call.</summary>
    private async Task<UserSubscription> LoadStripeBackedRowAsync(int userId)
    {
        var row = await _context.UserSubscriptions.Where(s => s.UserId == userId)
            .ActiveSubscriptions().NewestFirst().FirstAsync();
        return row.Source != SubscriptionSource.Stripe ? throw new ComplimentaryPlanException()
            : !string.IsNullOrEmpty(row.StripeSubscriptionId) ? row
            : throw new InvalidOperationException($"Subscription row {row.Id} has no Stripe subscription id");
    }

    public async Task<bool> CancelSubscriptionAsync(int userId, bool immediately = false, string? reason = null)
    {
        _stripe.EnsureConfigured();
        await _stripe.EnsureInitializedAsync();
        var correlationId = _structuredLogging.GetCurrentCorrelationId();

        try
        {
            _structuredLogging.LogBusinessOperation("CancelSubscription", "SubscriptionLifecycleService",
                LogLevel.Information, $"Canceling subscription for user {userId} (immediately: {immediately})",
                correlationId: correlationId);

            var subscription = await GetUserSubscriptionAsync(userId);
            if (subscription == null || !subscription.IsActive)
            {
                throw new InvalidOperationException("No active subscription found for user");
            }

            var dbSubscription = await LoadStripeBackedRowAsync(userId);

            // W13-3: propagate the user-supplied cancellation reason onto the
            // Stripe subscription metadata. Stripe stores it on the resource
            // for downstream churn analytics and CS workflows. Trimmed/clamped
            // to Stripe's 500-char metadata-value cap; missing reason leaves
            // the field unset rather than writing "User requested".
            var stripeMetadata = !string.IsNullOrWhiteSpace(reason)
                ? new Dictionary<string, string>
                {
                    ["cancellation_reason"] = reason.Trim().Length > 500
                        ? reason.Trim().Substring(0, 500)
                        : reason.Trim(),
                    ["cancellation_initiated_at"] = DateTime.UtcNow.ToString("o"),
                }
                : null;

            // Stripe call — external API, no transaction retry.
            if (immediately)
            {
                if (stripeMetadata != null)
                {
                    await _stripe.Subscriptions.UpdateAsync(dbSubscription.StripeSubscriptionId, new SubscriptionUpdateOptions
                    {
                        Metadata = stripeMetadata
                    });
                }
                await _stripe.Subscriptions.CancelAsync(dbSubscription.StripeSubscriptionId);
            }
            else
            {
                // S10: a pending downgrade's schedule is released first — Stripe does not set
                // cancel_at_period_end on a schedule-managed subscription, and the
                // cancellation supersedes the downgrade.
                await _schedules.ReleasePendingAsync(null, dbSubscription);
                var updateOptions = new SubscriptionUpdateOptions
                {
                    CancelAtPeriodEnd = true
                };
                if (stripeMetadata != null)
                {
                    updateOptions.Metadata = stripeMetadata;
                }
                await _stripe.Subscriptions.UpdateAsync(dbSubscription.StripeSubscriptionId, updateOptions);
            }

            var strategy = _context.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    if (immediately)
                    {
                        dbSubscription.ApplyStatus(SubscriptionStatus.Canceled, DateTime.UtcNow, _pastDueGrace);
                        dbSubscription.CancelAtPeriodEnd = false;
                        dbSubscription.CanceledAt = DateTime.UtcNow;
                    }
                    else
                    {
                        dbSubscription.CancelAtPeriodEnd = true;
                    }

                    dbSubscription.UpdatedAt = DateTime.UtcNow;
                    // S10: a cancelled subscription changes plan no more.
                    dbSubscription.ClearPendingChange();

                    // W13-3: append the user-supplied reason onto the
                    // history description so churn / CS dashboards can pull
                    // it from the persisted record (Description is 500 chars
                    // — the base text + " — " + trimmed reason has to fit).
                    var baseDescription = immediately
                        ? "Subscription canceled immediately"
                        : "Subscription scheduled for cancellation at period end";
                    string description = baseDescription;
                    if (!string.IsNullOrWhiteSpace(reason))
                    {
                        var trimmedReason = reason.Trim();
                        var separator = " — Reason: ";
                        var budget = 500 - baseDescription.Length - separator.Length;
                        if (budget > 0)
                        {
                            var clipped = trimmedReason.Length > budget
                                ? trimmedReason.Substring(0, budget)
                                : trimmedReason;
                            description = baseDescription + separator + clipped;
                        }
                    }

                    var historyEntry = new SubscriptionHistory
                    {
                        SubscriptionId = dbSubscription.Id,
                        UserId = userId,
                        AspNetUserId = dbSubscription.AspNetUserId,
                        Action = immediately ? "canceled_immediately" : "scheduled_cancellation",
                        EventType = immediately ? "canceled_immediately" : "scheduled_cancellation",
                        PreviousStatus = subscription.Status,
                        NewStatus = immediately ? "canceled" : subscription.Status,
                        Amount = subscription.Amount,
                        Currency = subscription.Currency,
                        Description = description,
                        CreatedAt = DateTime.UtcNow
                    };

                    _context.SubscriptionHistories.Add(historyEntry);
                    await _context.SaveChangesAsync();
                    await transaction.CommitAsync();
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });

            await _cacheService.RemoveAsync($"user_subscription:{userId}");

            await _metricsService.IncrementCounterAsync("subscriptions_canceled", new Dictionary<string, string>
            {
                ["immediately"] = immediately.ToString(),
                ["plan"] = subscription.PlanId
            });

            _structuredLogging.LogBusinessOperation("CancelSubscription", "SubscriptionLifecycleService",
                LogLevel.Information, $"Successfully canceled subscription for user {userId}",
                correlationId: correlationId);

            return true;
        }
        catch (Exception ex)
        {
            await _metricsService.IncrementCounterAsync("subscription_cancellation_errors");
            _structuredLogging.LogError(ex, "CancelSubscription", "SubscriptionLifecycleService",
                $"Error canceling subscription for user {userId}", correlationId: correlationId);
            throw;
        }
    }
}
