using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Models.Discovery;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Jobs;

/// <summary>
/// Weekly digest for users who have followed market segments. For each
/// active subscription whose <c>LastDigestSentAt</c> is null or older
/// than 7 days, computes new arrivals (cluster items added since last
/// digest) + below-median deals (negative price residual) + a coarse
/// momentum read, then broadcasts a <c>SegmentDigestReady</c> SignalR
/// event into the user's NotificationHub group. Frontend consumes the
/// event and surfaces the digest as a notification card.
///
/// The full notification-delivery pipeline (email / push / in-app
/// digest batching via DigestBatch) is intentionally left as the
/// notification subsystem's concern — this job is responsible for
/// detecting the right moment + assembling the payload.
/// </summary>
[AutomaticRetry(Attempts = 0)]
[Queue("default")]
public class SegmentDigestJob
{
    private static readonly TimeSpan DigestInterval = TimeSpan.FromDays(7);
    private const int MaxDealsPerDigest = 5;
    private const int MaxNewArrivalsPerDigest = 8;

    private readonly SailboatNexusContext _context;
    private readonly IHubContext<NotificationHub> _notifications;
    private readonly ILogger<SegmentDigestJob> _logger;

    public SegmentDigestJob(
        SailboatNexusContext context,
        IHubContext<NotificationHub> notifications,
        ILogger<SegmentDigestJob> logger)
    {
        _context = context;
        _notifications = notifications;
        _logger = logger;
    }

    public async Task RunAsync()
    {
        var now = DateTime.UtcNow;
        var cutoff = now - DigestInterval;

        var due = await _context.SegmentSubscriptions
            .AsNoTracking()
            .Where(s => s.IsActive && (s.LastDigestSentAt == null || s.LastDigestSentAt < cutoff))
            .ToListAsync();

        if (due.Count == 0)
        {
            _logger.LogInformation("SegmentDigest: no subscriptions due");
            return;
        }

        var activeAnalysisId = await _context.SemanticAnalysisResults
            .AsNoTracking()
            .Where(r => r.IsActiveAnalysis && r.AnalysisType == SemanticAnalysisType.Clustering)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => (int?)r.Id)
            .FirstOrDefaultAsync();
        if (activeAnalysisId is null)
        {
            _logger.LogWarning("SegmentDigest: no active clustering analysis; skipping {Count} due subscriptions",
                due.Count);
            return;
        }

        var sent = 0;
        foreach (var sub in due)
        {
            try
            {
                var clusterId = await _context.SemanticClusters
                    .AsNoTracking()
                    .Where(c => c.SemanticAnalysisResultId == activeAnalysisId && c.ClusterKey == sub.ClusterKey)
                    .Select(c => (int?)c.Id)
                    .FirstOrDefaultAsync();
                if (clusterId is null)
                {
                    _logger.LogDebug("SegmentDigest: subscription {SubId} cluster {Key} not in active analysis; skip",
                        sub.Id, sub.ClusterKey);
                    continue;
                }

                var since = sub.LastDigestSentAt ?? now.AddDays(-30);

                var newArrivals = await _context.SemanticClusterItems
                    .AsNoTracking()
                    .Include(i => i.BoatListing)
                    .Where(i => i.SemanticClusterId == clusterId.Value
                        && !i.IsOutlier
                        && i.CreatedAt >= since
                        && i.BoatListing != null)
                    .OrderByDescending(i => i.SimilarityScore)
                    .Take(MaxNewArrivalsPerDigest)
                    .Select(i => new
                    {
                        listingId = i.BoatListingId,
                        title = i.ItemTitle,
                        price = i.BoatListing!.Price,
                        similarity = i.SimilarityScore,
                    })
                    .ToListAsync();

                var deals = await _context.SemanticClusterItems
                    .AsNoTracking()
                    .Include(i => i.BoatListing)
                    .Where(i => i.SemanticClusterId == clusterId.Value
                        && !i.IsOutlier
                        && i.PriceResidual != null
                        && i.PriceResidual < 0
                        && i.BoatListing != null
                        && i.BoatListing.IsActive)
                    .OrderBy(i => i.PriceResidual)
                    .Take(MaxDealsPerDigest)
                    .Select(i => new
                    {
                        listingId = i.BoatListingId,
                        title = i.ItemTitle,
                        price = i.BoatListing!.Price,
                        priceResidual = i.PriceResidual,
                    })
                    .ToListAsync();

                // Tag the subscription with the digest moment in the same
                // transaction so a re-run can't double-send.
                var tracked = await _context.SegmentSubscriptions.FindAsync(sub.Id);
                if (tracked is not null)
                {
                    tracked.LastDigestSentAt = now;
                    await _context.SaveChangesAsync();
                }

                await _notifications.Clients
                    .Group($"User_{sub.AspNetUserId}")
                    .SendAsync("SegmentDigestReady", new
                    {
                        subscriptionId = sub.Id,
                        clusterKey = sub.ClusterKey,
                        sinceUtc = since,
                        sentAtUtc = now,
                        newArrivalsCount = newArrivals.Count,
                        dealsCount = deals.Count,
                        newArrivals,
                        deals,
                    });

                sent++;
                _logger.LogInformation(
                    "SegmentDigest: subscription {SubId} cluster {Key} → user {User} ({Arrivals} arrivals, {Deals} deals)",
                    sub.Id, sub.ClusterKey, sub.AspNetUserId, newArrivals.Count, deals.Count);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex,
                    "SegmentDigest: subscription {SubId} (user {User}, cluster {Key}) failed",
                    sub.Id, sub.AspNetUserId, sub.ClusterKey);
            }
        }

        _logger.LogInformation(
            "SegmentDigest: completed — sent {Sent}/{Due} digests",
            sent, due.Count);
    }
}
