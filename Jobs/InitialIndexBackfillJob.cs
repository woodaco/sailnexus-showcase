using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Services.Semantic;

namespace SailNexus.Jobs;

/// <summary>
/// One-shot bulk backfill: enumerates every active BoatListing and enqueues an index job.
/// Triggered manually from the admin semantic-index page when standing up the vector store
/// for the first time, after an embedding-model change, or after a schema migration that
/// requires re-embedding everything.
///
/// Unlike <see cref="SemanticIndexReconcileJob"/> this ignores the stale/version checks and
/// re-indexes regardless. Still paginates to avoid holding 50k rows in memory, and enqueues
/// in chunks so operators can see progress via the Hangfire dashboard.
/// </summary>
public class InitialIndexBackfillJob
{
    private readonly SailboatNexusContext _context;
    private readonly IBoatIndexingService _indexingService;
    private readonly ILogger<InitialIndexBackfillJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    private const int BatchSize = 200;

    public InitialIndexBackfillJob(
        SailboatNexusContext context,
        IBoatIndexingService indexingService,
        ILogger<InitialIndexBackfillJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _indexingService = indexingService;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 0)]
    [Queue("semantic")]
    public async Task RunAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(RunAsync));
            return;
        }

        _logger.LogInformation("Initial index backfill starting");

        var totalQueued = 0;
        var lastId = 0;

        while (true)
        {
            var ids = await _context.BoatListings
                .Where(l => l.IsActive && !l.IsDeleted && l.Id > lastId)
                .OrderBy(l => l.Id)
                .Select(l => l.Id)
                .Take(BatchSize)
                .ToListAsync();

            if (ids.Count == 0) break;

            await _indexingService.EnqueueBatchIndexAsync(ids);
            totalQueued += ids.Count;
            lastId = ids[^1];

            _logger.LogInformation(
                "Initial backfill: enqueued batch of {Batch}, total so far {Total}",
                ids.Count, totalQueued);

            // Yield control briefly so this job doesn't hog the worker thread
            await Task.Delay(50);
        }

        _logger.LogInformation("Initial index backfill complete: {Total} listings enqueued", totalQueued);
    }
}
