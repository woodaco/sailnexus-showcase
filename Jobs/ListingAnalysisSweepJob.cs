using Hangfire;
using Hangfire.Common;
using SailNexus.DTOs.Boats.Analysis;
using SailNexus.Infrastructure;
using SailNexus.Services.Boats;
using SailNexus.Services.Configuration;

namespace SailNexus.Jobs;

/// <summary>
/// Daily sweep that finds listings whose analysis is stale or missing and
/// enqueues a comprehensive run for each. Replaces the legacy
/// <c>AIAnalysisBackgroundJob.RefreshStaleAnalysesAsync</c> path which
/// inlined heuristic generation; this job only enqueues real LLM work via
/// the orchestrator.
///
/// Per-listing enqueues are staggered to avoid flooding the LLM router on
/// startup. Each enqueued comprehensive run runs four LLM calls in parallel
/// inside its own Hangfire worker, so router pressure is bounded by Hangfire
/// worker count, not by sweep size.
/// </summary>
public class ListingAnalysisSweepJob
{
    private readonly IBoatAnalysisPersistenceService _persistence;
    private readonly IListingAnalysisOrchestrator _orchestrator;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly IBackgroundJobClient _bgJobs;
    private readonly ILogger<ListingAnalysisSweepJob> _logger;

    public ListingAnalysisSweepJob(
        IBoatAnalysisPersistenceService persistence,
        IListingAnalysisOrchestrator orchestrator,
        IServiceDiscoveryService serviceDiscovery,
        IDatabaseConfigurationProvider configProvider,
        IBackgroundJobClient bgJobs,
        ILogger<ListingAnalysisSweepJob> logger)
    {
        _persistence = persistence;
        _orchestrator = orchestrator;
        _serviceDiscovery = serviceDiscovery;
        _configProvider = configProvider;
        _bgJobs = bgJobs;
        _logger = logger;
    }

    [Queue("maintenance")]
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 900 })]
    public async Task SweepStaleAnalysesAsync(CancellationToken ct = default)
    {
        _logger.LogInformation("Starting AI analysis sweep");

        var jobConfig = await _configProvider.GetJobExecutionConfigurationAsync();
        var llmReadyTimeout = TimeSpan.FromMinutes(jobConfig.LlmServiceReadyTimeoutMinutes);
        var batchSize = jobConfig.AiAnalysisBatchSize;
        var processingDelay = TimeSpan.FromSeconds(jobConfig.BatchProcessingDelaySeconds);

        try
        {
            var isReady = await _serviceDiscovery.WaitForServiceReadyAsync("python-llm", llmReadyTimeout, ct);
            if (!isReady)
            {
                _logger.LogWarning("Python LLM service not available, skipping AI analysis sweep");
                return;
            }
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is OperationCanceledException)
        {
            _logger.LogWarning("Python LLM service connection error: {Error}", ex.Message);
            throw;
        }

        var listingIds = await _persistence.GetListingsNeedingAnalysisAsync(batchSize, ct);
        _logger.LogInformation(
            "Found {Count} listings needing AI analysis (batch size: {BatchSize})",
            listingIds.Count, batchSize);

        // W6-12: stagger via Hangfire.Schedule rather than in-process
        // Task.Delay. This frees the sweep worker thread immediately (delays
        // no longer block a queue slot for minutes), and the stagger
        // survives backend restarts because the schedule persists in
        // Hangfire's job store.
        var staggered = 0;
        for (int i = 0; i < listingIds.Count; i++)
        {
            if (ct.IsCancellationRequested)
            {
                _logger.LogInformation("Sweep cancelled after scheduling {Scheduled} listings", staggered);
                break;
            }
            var listingId = listingIds[i];
            var delay = TimeSpan.FromTicks(processingDelay.Ticks * i);
            _bgJobs.Schedule<ListingAnalysisSweepJob>(
                j => j.RequestSingleAsync(listingId),
                delay);
            staggered++;
        }

        _logger.LogInformation(
            "AI analysis sweep complete: {Scheduled} scheduled with {Delay}s base stagger",
            staggered, processingDelay.TotalSeconds);
    }

    /// <summary>
    /// Single-listing companion to the sweep: requests a comprehensive
    /// analysis for one listing, swallowing the same "already queued" /
    /// transient-fault classifications that the original in-line loop did.
    /// Marked public so Hangfire's expression-tree scheduler can reference
    /// it. See <see cref="SweepStaleAnalysesAsync"/> for the call site.
    /// </summary>
    [Queue("maintenance")]
    public async Task RequestSingleAsync(int listingId)
    {
        try
        {
            await _orchestrator.RequestAnalysisAsync(
                listingId,
                AnalysisReason.StaleRefresh,
                requestingAspNetUserId: null,
                AnalysisPriority.Low,
                CancellationToken.None);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogDebug("Skipping listing {ListingId}: {Reason}", listingId, ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to enqueue analysis for listing {ListingId}", listingId);
        }
    }
}
