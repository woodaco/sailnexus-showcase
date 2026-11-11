#nullable enable
using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Enrichment;
using SailNexus.Services.Enrichment;

namespace SailNexus.Jobs;

/// <summary>
/// Recurring Hangfire job that finds stale boats (no enrichment in the last
/// <c>StaleAfter</c> window) and queues single-boat enrichment jobs for them.
/// </summary>
public sealed class AutoEnrichmentBackgroundJob
{
    private const int BatchSize = 50;
    private static readonly TimeSpan StaleAfter = TimeSpan.FromDays(30);

    private readonly SailboatNexusContext _db;
    private readonly IBackgroundJobClient _hangfire;
    private readonly ILogger<AutoEnrichmentBackgroundJob> _logger;

    public AutoEnrichmentBackgroundJob(
        SailboatNexusContext db,
        IBackgroundJobClient hangfire,
        ILogger<AutoEnrichmentBackgroundJob> logger)
    {
        _db = db;
        _hangfire = hangfire;
        _logger = logger;
    }

    [Queue("enrichment")]
    [AutomaticRetry(Attempts = 0)]
    public async Task ExecuteAsync(CancellationToken ct)
    {
        var cutoff = DateTime.UtcNow - StaleAfter;
        var candidateIds = await _db.Boats.AsNoTracking()
            .Where(b => b.LastEnriched == null || b.LastEnriched < cutoff)
            .OrderBy(b => b.LastEnriched ?? DateTime.MinValue)
            .Take(BatchSize)
            .Select(b => b.Id)
            .ToListAsync(ct);

        var activeStates = new[]
        {
            EnrichmentStatus.Pending, EnrichmentStatus.Queued,
            EnrichmentStatus.Running, EnrichmentStatus.AwaitingCallback,
        };
        var alreadyQueued = await _db.BoatEnrichmentJobs.AsNoTracking()
            .Where(j => j.Scope == EnrichmentScope.SingleBoat
                        && j.BoatId != null
                        && candidateIds.Contains(j.BoatId!.Value)
                        && activeStates.Contains(j.Status))
            .Select(j => j.BoatId!.Value)
            .ToListAsync(ct);

        var toEnqueue = candidateIds.Except(alreadyQueued).ToList();

        foreach (var boatId in toEnqueue)
        {
            var job = new BoatEnrichmentJob
            {
                Scope = EnrichmentScope.SingleBoat,
                BoatId = boatId,
                Priority = EnrichmentPriority.Low,
                Status = EnrichmentStatus.Queued,
                CreatedUtc = DateTime.UtcNow,
            };
            _db.BoatEnrichmentJobs.Add(job);
            await _db.SaveChangesAsync(ct);
            _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
        }

        _logger.LogInformation(
            "AutoEnrichmentBackgroundJob enqueued {Count} boat(s) (candidates={C}, already-queued={AQ})",
            toEnqueue.Count, candidateIds.Count, alreadyQueued.Count);
    }

    /// <summary>
    /// Enqueue enrichment for a single boat listing. Intended for callers that just
    /// created/approved a listing and want the pipeline to kick off immediately.
    /// </summary>
    [Queue("enrichment")]
    [AutomaticRetry(Attempts = 0)]
    public async Task RunEnrichmentPipelineAsync(int listingId, IJobCancellationToken? cancellation)
    {
        var ct = cancellation?.ShutdownToken ?? CancellationToken.None;
        var existing = await _db.BoatEnrichmentJobs
            .Where(j => j.Scope == EnrichmentScope.Listing
                        && j.BoatListingId == listingId
                        && (j.Status == EnrichmentStatus.Pending
                            || j.Status == EnrichmentStatus.Queued
                            || j.Status == EnrichmentStatus.Running
                            || j.Status == EnrichmentStatus.AwaitingCallback))
            .Select(j => j.Id)
            .FirstOrDefaultAsync(ct);
        if (existing != 0) return;

        var job = new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.Listing,
            BoatListingId = listingId,
            Priority = EnrichmentPriority.Normal,
            Status = EnrichmentStatus.Queued,
            CreatedUtc = DateTime.UtcNow,
        };
        _db.BoatEnrichmentJobs.Add(job);
        await _db.SaveChangesAsync(ct);
        _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
    }

    /// <summary>
    /// Enqueue enrichment for a specific boat (make/model aggregate, not a listing).
    /// </summary>
    [Queue("enrichment")]
    [AutomaticRetry(Attempts = 0)]
    public async Task RunEnrichmentForBoatAsync(int boatId, IJobCancellationToken? cancellation)
    {
        var ct = cancellation?.ShutdownToken ?? CancellationToken.None;
        var existing = await _db.BoatEnrichmentJobs
            .Where(j => j.Scope == EnrichmentScope.SingleBoat
                        && j.BoatId == boatId
                        && (j.Status == EnrichmentStatus.Pending
                            || j.Status == EnrichmentStatus.Queued
                            || j.Status == EnrichmentStatus.Running
                            || j.Status == EnrichmentStatus.AwaitingCallback))
            .Select(j => j.Id)
            .FirstOrDefaultAsync(ct);
        if (existing != 0) return;

        var job = new BoatEnrichmentJob
        {
            Scope = EnrichmentScope.SingleBoat,
            BoatId = boatId,
            Priority = EnrichmentPriority.Normal,
            Status = EnrichmentStatus.Queued,
            CreatedUtc = DateTime.UtcNow,
        };
        _db.BoatEnrichmentJobs.Add(job);
        await _db.SaveChangesAsync(ct);
        _hangfire.Enqueue<IBoatEnrichmentPipeline>(p => p.ExecuteAsync(job.Id, CancellationToken.None));
    }
}
