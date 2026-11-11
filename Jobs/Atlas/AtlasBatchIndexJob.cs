using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Atlas;
using SailNexus.Services.Atlas;

namespace SailNexus.Jobs.Atlas;

/// <summary>
/// Single Hangfire job that indexes all un-indexed atlas codex entries
/// in small sequential batches. Scheduled with a delay by the seed
/// runner so the Python service has time to start up before any
/// embedding requests are made.
///
/// Unlike <see cref="IndexAtlasEntryJob"/> (one job per entry), this
/// avoids flooding the Hangfire queue with hundreds of simultaneous
/// jobs on cold boot.
/// </summary>
public class AtlasBatchIndexJob
{
    private readonly IAtlasIndexingService _indexingService;
    private readonly SailboatNexusContext _context;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly ILogger<AtlasBatchIndexJob> _logger;

    public AtlasBatchIndexJob(
        IAtlasIndexingService indexingService,
        SailboatNexusContext context,
        IServiceDiscoveryService serviceDiscovery,
        ILogger<AtlasBatchIndexJob> logger)
    {
        _indexingService = indexingService;
        _context = context;
        _serviceDiscovery = serviceDiscovery;
        _logger = logger;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 120, 300 })]
    [Queue("semantic")]
    public async Task IndexUnindexedEntriesAsync(CancellationToken ct)
    {
        var pythonReady = await _serviceDiscovery.WaitForServiceReadyAsync(
            "python-scraper", TimeSpan.FromMinutes(3), ct);
        if (!pythonReady)
        {
            _logger.LogWarning("AtlasBatchIndexJob: Python service not ready after waiting 3 minutes, aborting for retry");
            throw new InvalidOperationException("Python service not ready");
        }

        var unindexedIds = await _context.AtlasCodexEntries
            .Where(e => e.Status == CodexStatus.Published)
            .Where(e => e.LastIndexedAt == null || (e.UpdatedDate != null && e.LastIndexedAt < e.UpdatedDate))
            .OrderBy(e => e.Id)
            .Select(e => e.Id)
            .ToListAsync(ct);

        if (unindexedIds.Count == 0)
        {
            _logger.LogDebug("AtlasBatchIndexJob: no un-indexed entries found");
            return;
        }

        _logger.LogInformation("AtlasBatchIndexJob: indexing {Count} entries", unindexedIds.Count);

        int success = 0, fail = 0;

        // Process in chunks of 10, but each chunk is a single HTTP round-trip
        // via IndexBatchNowAsync — 10x faster than the old loop that called
        // IndexNowAsync once per entry and paid the full balancer acquire
        // round-trip every time (pre-Phase-3 this was ~500s wall-clock for
        // 50 entries on a cold boot when the LLM server was busy).
        const int batchSize = 10;
        for (int i = 0; i < unindexedIds.Count; i += batchSize)
        {
            var batch = unindexedIds.Skip(i).Take(batchSize).ToList();

            try
            {
                var results = await _indexingService.IndexBatchNowAsync(batch, ct);
                foreach (var result in results)
                {
                    if (result.Success)
                        success++;
                    else
                        fail++;
                }
            }
            catch (HttpRequestException ex)
            {
                fail += batch.Count;
                _logger.LogWarning(
                    "AtlasBatchIndexJob: batch of {Count} failed: {Error}",
                    batch.Count, ex.Message);
                // If Python is still not up, bail early — Hangfire will retry.
                if (fail >= 20 && success == 0)
                {
                    _logger.LogWarning(
                        "AtlasBatchIndexJob: 20+ consecutive failures with 0 successes — " +
                        "Python service likely not ready. Aborting for retry.");
                    throw;
                }
            }

            // Small delay between batches to avoid slamming the embedding endpoint.
            if (i + batchSize < unindexedIds.Count)
            {
                await Task.Delay(200, ct);
            }
        }

        _logger.LogInformation(
            "AtlasBatchIndexJob: complete — {Success} succeeded, {Fail} failed out of {Total}",
            success, fail, unindexedIds.Count);
    }
}
