using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Subscription;

namespace SailNexus.Jobs;

/// <summary>
/// W1-5: closes the "active-forever" gap on lapsed paid plans. The Stripe
/// webhook flips <see cref="UserSubscription.Status"/> to <c>canceled</c>
/// on <c>customer.subscription.deleted</c>, but a hung delivery or a
/// payment-method-removed-then-no-event flow leaves rows with
/// <c>Status='active' &amp;&amp; CurrentPeriodEnd &lt; UtcNow</c>. Those users
/// keep being counted in admin stats and (more importantly) keep being
/// returned by lifecycle reads as if Pro.
///
/// This job sweeps any subscription whose period ended over an hour ago
/// — the one-hour grace gives Stripe time to actually renew before we
/// step in. Every flip writes a <see cref="SubscriptionHistory"/> row
/// tagged <c>reconcile_lapsed</c> so the admin audit trail shows what
/// happened.
///
/// Runs hourly on the <c>maintenance</c> queue alongside its alert
/// counterpart, <see cref="ProSubscriptionDeactivationJob"/>.
/// </summary>
public class SubscriptionLapseReconcileJob
{
    /// <summary>Grace window before we treat an expired sub as lapsed.</summary>
    private static readonly TimeSpan GracePeriod = TimeSpan.FromHours(1);

    private const string EventTypeReconcileLapsed = "reconcile_lapsed";
    private const string ActionLapse = "lapse";
    private const string Description = "Period ended without a renewal webhook — reconciler flipped to canceled.";

    private readonly SailboatNexusContext _context;
    private readonly ILogger<SubscriptionLapseReconcileJob> _logger;

    public SubscriptionLapseReconcileJob(
        SailboatNexusContext context,
        ILogger<SubscriptionLapseReconcileJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("maintenance")]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var cutoff = DateTime.UtcNow - GracePeriod;

        // W1-6: only lapse real Stripe subs. Admin-granted plans have
        // no billing event source — they're revoked via the admin UI only.
        var lapsed = await _context.UserSubscriptions
            .Where(s =>
                (s.Status == SubscriptionStatus.Active || s.Status == SubscriptionStatus.Trialing)
                && s.Source == SubscriptionSource.Stripe
                && s.CurrentPeriodEnd < cutoff)
            .ToListAsync(cancellationToken);

        if (lapsed.Count == 0)
        {
            _logger.LogDebug("SubscriptionLapseReconcileJob: no lapsed subscriptions");
            return;
        }

        foreach (var sub in lapsed)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var previousStatus = sub.Status;
            sub.Status = SubscriptionStatus.Canceled;
            sub.UpdatedAt = DateTime.UtcNow;
            if (sub.EndedAt is null) sub.EndedAt = DateTime.UtcNow;

            _context.SubscriptionHistories.Add(new SubscriptionHistory
            {
                UserSubscriptionId = sub.Id,
                SubscriptionId = sub.Id,
                UserId = sub.UserId,
                AspNetUserId = sub.AspNetUserId,
                EventType = EventTypeReconcileLapsed,
                Action = ActionLapse,
                Description = Description,
                PreviousStatus = previousStatus,
                NewStatus = SubscriptionStatus.Canceled,
                PreviousPlanId = sub.PlanId,
                NewPlanId = sub.PlanId,
                IsSuccess = true,
            });
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "SubscriptionLapseReconcileJob flipped {Count} lapsed subscriptions to canceled",
            lapsed.Count);
    }
}
