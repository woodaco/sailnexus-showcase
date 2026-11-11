#nullable enable
using Hangfire;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.Hubs;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;

namespace SailNexus.Jobs;

/// <summary>
/// Recurring Hangfire job that detects enrichment jobs stuck in Running or
/// AwaitingCallback past the stale threshold. Retryable jobs get requeued;
/// others are dead-lettered.
/// </summary>
public sealed class StaleEnrichmentJobRecoveryJob
{
    private static readonly TimeSpan StaleThreshold = TimeSpan.FromMinutes(30);

    private readonly SailboatNexusContext _db;
    private readonly IBackgroundJobClient _hangfire;
    private readonly IEnrichmentBroadcaster _broadcaster;
    private readonly IHubContext<ScraperHub> _hub;
    private readonly ILogger<StaleEnrichmentJobRecoveryJob> _logger;

    public StaleEnrichmentJobRecoveryJob(
        SailboatNexusContext db,
        IBackgroundJobClient hangfire,
        IEnrichmentBroadcaster broadcaster,
        IHubContext<ScraperHub> hub,
        ILogger<StaleEnrichmentJobRecoveryJob> logger)
    {
        _db = db;
        _hangfire = hangfire;
        _broadcaster = broadcaster;
        _hub = hub;
        _logger = logger;
    }

    [Queue("enrichment")]
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecuteAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow - StaleThreshold;
        var staleStatuses = new[] { EnrichmentStatus.Running, EnrichmentStatus.AwaitingCallback };

        var stale = await _db.BoatEnrichmentJobs
            .Where(j => staleStatuses.Contains(j.Status))
            .Where(j => j.StartedUtc != null && j.StartedUtc < cutoff)
            .ToListAsync(ct);

        var requeued = 0;
        var deadLettered = 0;

        foreach (var job in stale)
        {
            // Only bump AttemptCount when we're actually attempting the job again
            // (i.e. requeueing). Non-retryable jobs go straight to dead-letter
            // without consuming an attempt — the dead-letter step is not an attempt.
            if (job.IsRetryable && job.AttemptCount + 1 < job.MaxAttempts)
            {
                job.AttemptCount += 1;
                job.Status = EnrichmentStatus.Queued;
                job.CurrentStage = null;
                job.CorrelationId = null;
                job.FailureReason = "recovered from stale state";
                requeued++;
                _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
            }
            else
            {
                job.Status = EnrichmentStatus.DeadLettered;
                job.CompletedUtc = DateTime.UtcNow;
                job.FailureReason = job.IsRetryable
                    ? "stale recovery: max attempts exceeded"
                    : "stale recovery: job is not retryable";
                deadLettered++;
            }

            await _broadcaster.BroadcastAsync(job, ct);
        }

        if (stale.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
            await _hub.Clients.Group("Admins").SendAsync(
                SignalRMethods.Scraper.StaleEnrichmentJobsRecovered,
                new { Requeued = requeued, DeadLettered = deadLettered, TotalStale = stale.Count },
                ct);
        }

        _logger.LogInformation(
            "StaleEnrichmentJobRecoveryJob: stale={Total} requeued={Req} dead={Dead}",
            stale.Count, requeued, deadLettered);
    }
}
