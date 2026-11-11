using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Services.Users;

namespace SailNexus.Jobs;

/// <summary>
/// Proactively deactivates Pro-gated <see cref="AlertSubscription"/> rows for
/// users whose paid plan has lapsed.
///
/// The per-matcher inline auto-deactivation already handles this lazily at
/// match time, but a lapsed user with no inbound events can keep using Pro
/// features indefinitely. This hourly sweep closes that window.
///
/// Runs hourly on the <c>maintenance</c> queue.
/// </summary>
public class ProSubscriptionDeactivationJob
{
    private static readonly AlertSubscriptionKind[] ProKinds =
    [
        AlertSubscriptionKind.DealWatch,
        AlertSubscriptionKind.SimilarBoatWatch,
        AlertSubscriptionKind.MarketWatch,
    ];

    private const string AuditChangeTypeAutoDeactivated = "auto_deactivated";
    private const string AuditReasonProLapsed = "pro_subscription_lapsed";

    private readonly SailboatNexusContext _context;
    private readonly ISubscriptionEnforcementService _subscriptionEnforcement;
    private readonly ILogger<ProSubscriptionDeactivationJob> _logger;

    public ProSubscriptionDeactivationJob(
        SailboatNexusContext context,
        ISubscriptionEnforcementService subscriptionEnforcement,
        ILogger<ProSubscriptionDeactivationJob> logger)
    {
        _context = context;
        _subscriptionEnforcement = subscriptionEnforcement;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("maintenance")]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var active = await _context.AlertSubscriptions
            .Where(s => ProKinds.Contains(s.Kind) && s.IsActive)
            .ToListAsync(cancellationToken);

        if (active.Count == 0) return;

        // Cache CanUseAI per user across the batch so we don't re-query for each
        // subscription (a single user may have multiple Pro-gated alerts).
        var canUseAiCache = new Dictionary<int, bool>();
        var deactivated = 0;
        var usersChecked = 0;

        foreach (var sub in active)
        {
            if (cancellationToken.IsCancellationRequested) break;

            if (!canUseAiCache.TryGetValue(sub.UserId, out var canUseAi))
            {
                canUseAi = await _subscriptionEnforcement.CanUseAIFeaturesAsync(sub.UserId);
                canUseAiCache[sub.UserId] = canUseAi;
                usersChecked++;
            }

            if (canUseAi) continue;

            sub.IsActive = false;
            sub.UpdatedAt = DateTime.UtcNow;
            _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
            {
                AlertSubscriptionId = sub.Id,
                ChangedAt = DateTime.UtcNow,
                ChangeType = AuditChangeTypeAutoDeactivated,
                Reason = AuditReasonProLapsed,
            });
            deactivated++;
        }

        if (deactivated > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "ProSubscriptionDeactivationJob deactivated {Count} Pro-gated subscriptions across {Users} users",
                deactivated, canUseAiCache.Count(kv => !kv.Value));
        }
        else
        {
            _logger.LogDebug(
                "ProSubscriptionDeactivationJob: {Active} active Pro-gated subs across {Users} users; all still Pro",
                active.Count, usersChecked);
        }
    }
}
