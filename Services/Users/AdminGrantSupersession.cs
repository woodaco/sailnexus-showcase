using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Subscription;

namespace SailNexus.Services.Users;

/// <summary>
/// S02 (FIND-096): a paid Stripe subscription supersedes a complimentary plan. Every live
/// <c>Source = admin_grant</c> row of the user is ENDED (status canceled, <c>EndedAt</c>) with
/// an <c>admin_grant_superseded</c> history entry — never overwritten, never left beside the
/// paid row. Two paths call it: checkout-completed (a new paid subscription), and the Stripe
/// renewal path (<c>customer.subscription.updated</c> / <c>invoice.payment_succeeded</c>) when
/// it makes an existing Stripe row entitled again (S02 follow-up: a grant left beside a live
/// Stripe row whose renewal webhook was late). The rows are only staged; the caller saves.
/// </summary>
internal static class AdminGrantSupersession
{
    public const string HistoryEventType = "admin_grant_superseded";

    /// <summary>
    /// The renewal path: when <paramref name="paidRow"/> (a Stripe row) entitles its user at
    /// <paramref name="now"/>, ends the user's live grants; otherwise changes nothing (a Stripe
    /// row that is past due beyond its grace or unpaid entitles nobody, so a grant stays).
    /// </summary>
    public static Task<int> EndLiveGrantsIfEntitledAsync(
        SailboatNexusContext context, UserSubscription paidRow, string stripeEvent, object metadata, DateTime now) =>
        UserSubscriptionQueries.IsEntitled(paidRow.Status, paidRow.CurrentPeriodEnd, paidRow.PastDueGraceEndsAt, now)
            ? EndLiveGrantsAsync(context, paidRow.UserId, paidRow.AspNetUserId, paidRow.PlanId,
                $"the paid Stripe subscription {paidRow.StripeSubscriptionId} ({stripeEvent})", metadata, now)
            : Task.FromResult(0);

    /// <returns>How many grants were ended.</returns>
    public static async Task<int> EndLiveGrantsAsync(
        SailboatNexusContext context,
        int userId,
        string? aspNetUserId,
        string newPlanId,
        string reason,
        object metadata,
        DateTime now)
    {
        var liveGrants = await context.UserSubscriptions
            .Where(s => s.UserId == userId && s.Source == SubscriptionSource.AdminGrant)
            .LiveSubscriptions()
            .ToListAsync();

        foreach (var grant in liveGrants)
        {
            var grantStatus = grant.Status;
            grant.Status = SubscriptionStatus.Canceled;
            grant.CanceledAt = now;
            grant.EndedAt = now;
            grant.CancelAtPeriodEnd = false;
            grant.UpdatedAt = now;
            context.SubscriptionHistories.Add(new SubscriptionHistory
            {
                UserSubscription = grant,
                SubscriptionId = grant.Id,
                UserId = userId,
                AspNetUserId = aspNetUserId ?? grant.AspNetUserId,
                EventType = HistoryEventType,
                Action = "ended",
                PreviousStatus = grantStatus,
                NewStatus = SubscriptionStatus.Canceled,
                PreviousPlanId = grant.PlanId,
                NewPlanId = newPlanId,
                Description = $"Admin-granted {grant.PlanId} plan ended: superseded by {reason}.",
                EventDate = now,
                CreatedAt = now,
                Metadata = JsonSerializer.Serialize(metadata),
            });
        }

        return liveGrants.Count;
    }
}
