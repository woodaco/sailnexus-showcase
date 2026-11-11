using Hangfire;
using SailNexus.Infrastructure;
using SailNexus.Services.Semantic;

namespace SailNexus.Jobs;

/// <summary>
/// Per-listing Hangfire worker: embeds a single BoatListing into the Python/Qdrant
/// semantic index. Enqueued by <see cref="BoatIndexingService.EnqueueIndexAsync"/>
/// on every listing create/update, and by <see cref="SemanticIndexReconcileJob"/>
/// for stale/unindexed rows found by the nightly sweep.
///
/// Retry strategy: 3 attempts with 60s/300s/900s backoff. After exhausting retries
/// Hangfire drops the job; the reconcile sweep will pick it up again next night.
/// </summary>
public class IndexBoatListingJob
{
    private readonly IBoatIndexingService _indexingService;
    private readonly ILogger<IndexBoatListingJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public IndexBoatListingJob(
        IBoatIndexingService indexingService,
        ILogger<IndexBoatListingJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _indexingService = indexingService;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })]
    [Queue("semantic")]
    public async Task IndexAsync(int listingId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(IndexAsync));
            return;
        }

        _logger.LogDebug("Indexing listing {ListingId} into semantic vector store", listingId);
        var result = await _indexingService.IndexNowAsync(listingId, CancellationToken.None);
        if (!result.Success)
        {
            _logger.LogWarning(
                "Indexing listing {ListingId} reported failure (not retrying): {Error}",
                listingId, result.ErrorMessage);
        }
    }

    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 30, 120 })]
    [Queue("semantic")]
    public async Task DeleteAsync(int listingId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(DeleteAsync));
            return;
        }

        _logger.LogDebug("Removing listing {ListingId} from semantic vector store", listingId);
        await _indexingService.DeleteNowAsync(listingId, CancellationToken.None);
    }
}
