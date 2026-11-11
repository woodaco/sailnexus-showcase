using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Alerts;
using SailNexus.Models.Alerts.Criteria;
using SailNexus.Services.Alerts;

namespace SailNexus.Jobs;

/// <summary>
/// Clears the <c>"seed-pending"</c> <see cref="AlertSubscription.SeedStatus"/>
/// marker on <see cref="AlertSubscriptionKind.SimilarBoatWatch"/> subscriptions
/// whose underlying <see cref="ClusterSeed"/> has now been computed.
///
/// Without this, a subscription that landed before its cluster's first
/// clustering run stays flagged "seed-pending" in the UI indefinitely — the
/// matcher only clears the flag when an event happens to route through that
/// subscription, which may never happen.
///
/// Runs hourly on the <c>alerts</c> queue.
/// </summary>
public class SimilarBoatSeedResolverJob
{
    private readonly SailboatNexusContext _context;
    private readonly ILogger<SimilarBoatSeedResolverJob> _logger;

    private const string SeedStatusPending = "seed-pending";
    private const string SeedResolvedChangeType = "seed_resolved";

    public SimilarBoatSeedResolverJob(
        SailboatNexusContext context,
        ILogger<SimilarBoatSeedResolverJob> logger)
    {
        _context = context;
        _logger = logger;
    }

    [AutomaticRetry(Attempts = 1)]
    [Queue("alerts")]
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    public async Task ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var pending = await _context.AlertSubscriptions
            .Where(s => s.Kind == AlertSubscriptionKind.SimilarBoatWatch
                        && s.SeedStatus == SeedStatusPending
                        && s.IsActive)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0) return;

        var resolved = 0;
        foreach (var sub in pending)
        {
            if (cancellationToken.IsCancellationRequested) break;

            var criteria = CriteriaSerializer.DeserializeSimilarBoatWatch(sub.CriteriaJson);
            if (criteria?.Seed is not ClusterSeed clusterSeed)
            {
                // Seed isn't cluster-based — pending shouldn't apply. Clear it
                // defensively so the UI stops showing the stale badge.
                sub.SeedStatus = null;
                sub.UpdatedAt = DateTime.UtcNow;
                resolved++;
                continue;
            }

            var hasItems = await _context.SemanticClusterItems
                .AnyAsync(c => c.SemanticClusterId == clusterSeed.SemanticClusterId, cancellationToken);

            if (!hasItems) continue;

            sub.SeedStatus = null;
            sub.UpdatedAt = DateTime.UtcNow;
            _context.AlertSubscriptionAudits.Add(new AlertSubscriptionAudit
            {
                AlertSubscriptionId = sub.Id,
                ChangedAt = DateTime.UtcNow,
                ChangeType = SeedResolvedChangeType,
                Reason = $"cluster {clusterSeed.SemanticClusterId} now has items",
            });
            resolved++;
        }

        if (resolved > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation(
                "SimilarBoatSeedResolverJob cleared seed-pending on {Resolved}/{Pending} subscriptions",
                resolved, pending.Count);
        }
    }
}
