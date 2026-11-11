using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Subscription;
using Stripe;

namespace SailNexus.Services.Users;

/// <summary>
/// S10 (FIND-103): the Stripe side of a downgrade that waits for the end of the paid period.
/// A downgrade puts the subscription on a Stripe Subscription Schedule that switches the price
/// at <c>current_period_end</c>; <see cref="UserSubscription.PendingPlanId"/> and friends record
/// it on the row until the renewal webhook moves the plan. Used by
/// <see cref="SubscriptionLifecycleService"/> (schedule / release) and
/// <see cref="SubscriptionCheckoutService"/> (a schedule that ended early).
/// </summary>
internal sealed class PendingPlanChanges
{
    private readonly ISubscriptionStripeContext _stripe;
    private readonly ILogger _logger;

    public PendingPlanChanges(ISubscriptionStripeContext stripe, ILogger logger)
    {
        _stripe = stripe;
        _logger = logger;
    }

    /// <summary>
    /// S10 (FIND-103): puts <paramref name="subscription"/> on a Subscription Schedule whose
    /// first phase is the current period, unchanged, and whose second phase bills
    /// <paramref name="newPriceId"/> from <c>current_period_end</c> for one period, after which
    /// the schedule releases the subscription to renew on the new price by itself. No proration:
    /// the customer keeps what they paid for until the period ends. Returns the schedule id.
    /// A schedule whose phases could not be set is released again, leaving the subscription as
    /// it was.
    /// </summary>
    public async Task<string> ScheduleDowngradeAsync(Stripe.Subscription subscription, string newPriceId)
    {
        var schedule = await _stripe.SubscriptionSchedules.CreateAsync(new SubscriptionScheduleCreateOptions
        {
            FromSubscription = subscription.Id,
        });

        try
        {
            var currentPhaseStart = schedule.Phases?.FirstOrDefault()?.StartDate ?? subscription.CurrentPeriodStart;
            await _stripe.SubscriptionSchedules.UpdateAsync(schedule.Id, new SubscriptionScheduleUpdateOptions
            {
                EndBehavior = "release",
                ProrationBehavior = "none",
                Phases = new List<SubscriptionSchedulePhaseOptions>
                {
                    new()
                    {
                        Items = subscription.Items.Data
                            .Select(i => new SubscriptionSchedulePhaseItemOptions { Price = i.Price.Id, Quantity = i.Quantity })
                            .ToList(),
                        StartDate = currentPhaseStart,
                        EndDate = subscription.CurrentPeriodEnd,
                        ProrationBehavior = "none",
                    },
                    new()
                    {
                        Items = new List<SubscriptionSchedulePhaseItemOptions>
                        {
                            new() { Price = newPriceId, Quantity = 1 },
                        },
                        Iterations = 1,
                        ProrationBehavior = "none",
                    },
                },
            });
        }
        catch
        {
            try
            {
                await _stripe.SubscriptionSchedules.ReleaseAsync(schedule.Id);
            }
            catch (Exception releaseEx)
            {
                _logger.LogError(releaseEx,
                    "Could not release subscription schedule {ScheduleId} after failing to set its downgrade phases",
                    schedule.Id);
            }
            throw;
        }

        return schedule.Id;
    }

    /// <summary>
    /// S10: releases the schedule carrying a pending downgrade, so the subscription bills on
    /// its own again with its current price and period. The schedule is the one the live
    /// subscription reports when it was already fetched, else the one the row recorded. A
    /// recorded schedule Stripe no longer manages (already released, completed or canceled —
    /// the webhook that says so may still be on its way) is not an error: there is nothing
    /// left to undo.
    /// </summary>
    public async Task ReleasePendingAsync(Stripe.Subscription? live, UserSubscription row)
    {
        var scheduleId = live != null ? live.ScheduleId : row.PendingScheduleId;
        if (string.IsNullOrEmpty(scheduleId))
        {
            return;
        }

        try
        {
            await _stripe.SubscriptionSchedules.ReleaseAsync(scheduleId);
        }
        catch (StripeException ex) when (live == null
            && ex.HttpStatusCode is System.Net.HttpStatusCode.BadRequest or System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogWarning(ex,
                "Subscription schedule {ScheduleId} recorded for subscription {SubscriptionId} is no longer active; nothing to release",
                scheduleId, row.StripeSubscriptionId);
        }

        if (live != null)
        {
            live.ScheduleId = null;
        }
    }

    /// <summary>
    /// S10: <c>subscription_schedule.released</c> / <c>.canceled</c>. When the schedule is the
    /// one carrying a row's pending downgrade (e.g. undone in the Stripe dashboard), the
    /// downgrade will not happen: the pending change is cleared with a
    /// <c>pending_change_canceled</c> history row. Any other schedule is ignored.
    /// </summary>
    public static async Task ClearOnScheduleEndedAsync(
        SailboatNexusContext context, ICacheService cache, ILogger logger, Stripe.SubscriptionSchedule schedule)
    {
        if (string.IsNullOrEmpty(schedule.Id))
        {
            return;
        }

        var dbSubscription = await context.UserSubscriptions
            .FirstOrDefaultAsync(s => s.PendingScheduleId == schedule.Id);
        if (dbSubscription == null)
        {
            // Not a schedule carrying a pending downgrade: one the app already replaced or
            // saw take effect, or one made outside the app.
            return;
        }

        var pendingPlanId = dbSubscription.PendingPlanId;
        await AmbientTransaction.RunAsync(context.Database, async _ =>
        {
            var now = DateTime.UtcNow;
            dbSubscription.ClearPendingChange();
            dbSubscription.UpdatedAt = now;
            context.SubscriptionHistories.Add(new SubscriptionHistory
            {
                UserSubscriptionId = dbSubscription.Id,
                SubscriptionId = dbSubscription.Id,
                UserId = dbSubscription.UserId,
                AspNetUserId = dbSubscription.AspNetUserId,
                EventType = "subscription_schedule_ended",
                Action = "pending_change_canceled",
                Description = $"Subscription schedule {schedule.Id} {schedule.Status}; the pending downgrade to {pendingPlanId} will not happen and the plan stays {dbSubscription.PlanId}.",
                PreviousStatus = dbSubscription.Status,
                NewStatus = dbSubscription.Status,
                PreviousPlanId = dbSubscription.PlanId,
                NewPlanId = dbSubscription.PlanId,
                IsSuccess = true,
                EventDate = now,
                CreatedAt = now,
                Metadata = JsonSerializer.Serialize(new { stripe_subscription_schedule_id = schedule.Id }),
            });
            await context.SaveChangesAsync();
        });

        await cache.RemoveAsync($"user_subscription:{dbSubscription.UserId}");
        logger.LogInformation(
            "Pending downgrade to {PlanId} cleared for subscription {SubscriptionId}: schedule {ScheduleId} is {Status}",
            pendingPlanId, dbSubscription.StripeSubscriptionId, schedule.Id, schedule.Status);
    }
}
