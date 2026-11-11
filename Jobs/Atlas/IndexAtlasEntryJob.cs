using Hangfire;
using SailNexus.Infrastructure;
using SailNexus.Services.Atlas;

namespace SailNexus.Jobs.Atlas;

/// <summary>
/// Per-codex-entry Hangfire worker: embeds a single
/// <see cref="SailNexus.Models.Atlas.CodexEntry"/> into the Python/Qdrant
/// vector index. Enqueued by <see cref="AtlasIndexingService.EnqueueIndexAsync"/>
/// on every entry publish/update (Phase 1+).
///
/// Retry strategy mirrors <c>IndexBoatListingJob</c>: 3 attempts with
/// 60s/300s/900s backoff. A nightly reconcile sweep (Phase 1) will
/// pick up anything that still fails.
/// </summary>
public class IndexAtlasEntryJob
{
    private readonly IAtlasIndexingService _indexingService;
    private readonly ILogger<IndexAtlasEntryJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public IndexAtlasEntryJob(
        IAtlasIndexingService indexingService,
        ILogger<IndexAtlasEntryJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _indexingService = indexingService;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 60, 300, 900 })]
    [Queue("semantic")]
    public async Task IndexAsync(int codexEntryId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(IndexAsync));
            return;
        }

        _logger.LogDebug("Indexing atlas entry {Id} into semantic vector store", codexEntryId);
        var result = await _indexingService.IndexNowAsync(codexEntryId, CancellationToken.None);
        if (!result.Success)
        {
            _logger.LogWarning(
                "Indexing atlas entry {Id} reported failure (not retrying): {Error}",
                codexEntryId, result.ErrorMessage);
        }
    }

    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 30, 120 })]
    [Queue("semantic")]
    public async Task DeleteAsync(int codexEntryId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(DeleteAsync));
            return;
        }

        _logger.LogDebug("Removing atlas entry {Id} from semantic vector store", codexEntryId);
        await _indexingService.DeleteNowAsync(codexEntryId, CancellationToken.None);
    }
}
