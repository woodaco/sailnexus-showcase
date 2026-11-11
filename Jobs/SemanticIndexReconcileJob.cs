using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Services.Semantic;

namespace SailNexus.Jobs;

/// <summary>
/// Nightly safety-net sweep that finds active BoatListings which are either never indexed,
/// stale (LastUpdatedDate newer than LastIndexedAt), or indexed under an older embedding
/// model version, and enqueues per-listing <see cref="IndexBoatListingJob"/> workers to
/// bring them into sync.
///
/// Runs at 03:00 UTC (registered in Program.cs). Capped at 5000 rows per run so a single
/// sweep can't saturate the embedding server — multiple runs will eventually catch up.
/// </summary>
public class SemanticIndexReconcileJob
{
    private readonly SailboatNexusContext _context;
    private readonly IBoatIndexingService _indexingService;
    private readonly IConfiguration _configuration;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly ILogger<SemanticIndexReconcileJob> _logger;

    private const int MaxListingsPerRun = 5000;
    private const int MaxFailureCountBeforeSkipping = 5;

    public SemanticIndexReconcileJob(
        SailboatNexusContext context,
        IBoatIndexingService indexingService,
        IConfiguration configuration,
        ILogger<SemanticIndexReconcileJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _indexingService = indexingService;
        _configuration = configuration;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 1)]
    [Queue("semantic")]
    public async Task RunAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(RunAsync));
            return;
        }

        var currentVersion = _configuration.GetValue<string>("Semantic:EmbeddingModelVersion") ?? "nomic-embed-text:v1";
        _logger.LogInformation(
            "Semantic index reconcile starting (model={Version}, cap={Cap})",
            currentVersion, MaxListingsPerRun);

        // Find candidates:
        // 1. Active, not deleted
        // 2. Either never indexed, stale, or indexed under a different embedding model
        // 3. Not stuck on repeated failures (let operators investigate those manually)
        var staleIds = await _context.BoatListings
            .Where(l => l.IsActive && !l.IsDeleted)
            .Where(l => l.IndexFailureCount < MaxFailureCountBeforeSkipping)
            .Where(l =>
                l.LastIndexedAt == null
                || l.LastIndexedAt < l.LastUpdatedDate
                || l.IndexVersion != currentVersion)
            .OrderBy(l => l.LastIndexedAt ?? DateTime.MinValue)  // Oldest first so never-indexed get priority
            .Select(l => l.Id)
            .Take(MaxListingsPerRun)
            .ToListAsync();

        if (staleIds.Count == 0)
        {
            _logger.LogInformation("Semantic index reconcile: nothing to do, index is in sync");
            return;
        }

        _logger.LogInformation(
            "Semantic index reconcile: enqueuing {Count} listings for re-indexing",
            staleIds.Count);

        await _indexingService.EnqueueBatchIndexAsync(staleIds);

        _logger.LogInformation(
            "Semantic index reconcile done: {Count} listings queued",
            staleIds.Count);
    }
}
