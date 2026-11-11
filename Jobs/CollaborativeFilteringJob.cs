using Hangfire;
using SailNexus.Infrastructure;
using SailNexus.Services;
using SailNexus.Services.Semantic;

namespace SailNexus.Jobs;

/// <summary>
/// Background job for managing collaborative filtering operations.
/// Handles:
/// - Periodic CF matrix rebuilds with latest interaction data
/// - Syncing feedback data between .NET and Python services
/// - Monitoring CF system health
/// </summary>
public class CollaborativeFilteringJob
{
    // T-0688: split ISemanticRecommendationClient — job only calls
    // TriggerCollaborativeFilteringRebuildAsync + GetCollaborativeFilteringStatsAsync,
    // both on ISemanticRecommendationsClient.
    private readonly ISemanticRecommendationsClient _semanticRecommendations;
    private readonly IServiceDiscoveryService _serviceDiscovery;
    private readonly ILogger<CollaborativeFilteringJob> _logger;

    public CollaborativeFilteringJob(
        ISemanticRecommendationsClient semanticRecommendations,
        IServiceDiscoveryService serviceDiscovery,
        ILogger<CollaborativeFilteringJob> logger)
    {
        _semanticRecommendations = semanticRecommendations;
        _serviceDiscovery = serviceDiscovery;
        _logger = logger;
    }

    /// <summary>
    /// Rebuild collaborative filtering matrices with recent interaction data.
    /// Runs hourly to keep recommendations fresh with new user feedback.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 300, 900 })]
    [Queue("learning")]
    public async Task RebuildMatricesAsync()
    {
        if (!await WaitForServiceReadyAsync()) return;

        _logger.LogInformation("Starting collaborative filtering matrix rebuild job");

        try
        {
            // Trigger rebuild with last 7 days of interaction data
            var success = await _semanticRecommendations.TriggerCollaborativeFilteringRebuildAsync(
                daysBack: 7,
                forceSync: true);

            if (success)
            {
                _logger.LogInformation("CF matrix rebuild triggered successfully");

                // Log stats after rebuild
                await LogCfStatsAsync();
            }
            else
            {
                _logger.LogWarning("CF matrix rebuild trigger failed - service may be unavailable");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to rebuild CF matrices");
            throw;
        }
    }

    /// <summary>
    /// Extended rebuild with full interaction history.
    /// Runs weekly to do a full matrix rebuild with more history.
    /// </summary>
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 600, 1800 })]
    [Queue("learning")]
    public async Task FullRebuildAsync()
    {
        if (!await WaitForServiceReadyAsync()) return;

        _logger.LogInformation("Starting full collaborative filtering rebuild with extended history");

        try
        {
            // Use 30 days of history for weekly full rebuild
            var success = await _semanticRecommendations.TriggerCollaborativeFilteringRebuildAsync(
                daysBack: 30,
                forceSync: true);

            if (success)
            {
                _logger.LogInformation("Full CF matrix rebuild triggered successfully");
                await LogCfStatsAsync();
            }
            else
            {
                _logger.LogWarning("Full CF matrix rebuild trigger failed");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to perform full CF rebuild");
            throw;
        }
    }

    /// <summary>
    /// Monitor CF system health and log statistics.
    /// Runs every 6 hours to track CF system performance.
    /// </summary>
    [Queue("monitoring")]
    public async Task MonitorCfHealthAsync()
    {
        if (!await WaitForServiceReadyAsync()) return;

        _logger.LogDebug("Checking collaborative filtering system health");

        try
        {
            var stats = await _semanticRecommendations.GetCollaborativeFilteringStatsAsync();

            if (stats == null)
            {
                _logger.LogWarning("CF system health check failed - could not retrieve stats");
                return;
            }

            // Log key metrics
            _logger.LogInformation(
                "CF Health: Users={Users}, Items={Items}, Interactions={Interactions}, " +
                "MatrixAvailable={MatrixAvailable}, LastSync={LastSync}",
                stats.TotalUsers,
                stats.TotalItems,
                stats.TotalInteractions,
                stats.MatrixAvailable,
                stats.LastSync?.ToString("o") ?? "never");

            // Alert if matrix is stale (not rebuilt in over 2 hours)
            if (stats.MatrixLastBuilt.HasValue)
            {
                var hoursSinceRebuild = (DateTime.UtcNow - stats.MatrixLastBuilt.Value).TotalHours;
                if (hoursSinceRebuild > 2)
                {
                    _logger.LogWarning(
                        "CF matrix is stale - last rebuilt {Hours:F1} hours ago",
                        hoursSinceRebuild);
                }
            }
            else if (stats.MatrixAvailable)
            {
                _logger.LogDebug("CF matrix available but last build time unknown");
            }
            else
            {
                _logger.LogWarning("CF matrix not available - recommendations may be degraded");
            }

            // Check for low interaction count (may indicate sync issues)
            if (stats.TotalInteractions < 10 && stats.TotalUsers > 0)
            {
                _logger.LogWarning(
                    "Low CF interaction count ({Count}) - check if sync is working",
                    stats.TotalInteractions);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error monitoring CF health");
            // Don't rethrow - this is a monitoring job, failures are non-critical
        }
    }

    private async Task<bool> WaitForServiceReadyAsync()
    {
        try
        {
            var isReady = await _serviceDiscovery.WaitForServiceReadyAsync("python-llm", TimeSpan.FromMinutes(2));
            if (!isReady)
            {
                _logger.LogWarning("Python LLM service not available, skipping collaborative filtering job");
                return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is TaskCanceledException or OperationCanceledException)
        {
            // Cancellation during startup is expected - don't retry
            _logger.LogWarning("Python LLM service wait cancelled during startup: {Error}", ex.Message);
            return false;
        }
        catch (HttpRequestException ex)
        {
            // Service is permanently unavailable - rethrow so Hangfire can retry
            _logger.LogError(ex, "Python LLM service connection failed, will retry via Hangfire");
            throw;
        }
    }

    private async Task LogCfStatsAsync()
    {
        try
        {
            var stats = await _semanticRecommendations.GetCollaborativeFilteringStatsAsync();
            if (stats != null)
            {
                _logger.LogInformation(
                    "CF Stats: {Users} users, {Items} items, {Interactions} interactions, " +
                    "matrix shape: {Shape}, sync count: {SyncCount}",
                    stats.TotalUsers,
                    stats.TotalItems,
                    stats.TotalInteractions,
                    stats.MatrixShape != null ? $"{stats.MatrixShape[0]}x{stats.MatrixShape[1]}" : "n/a",
                    stats.SyncCount);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Could not log CF stats: {Error}", ex.Message);
        }
    }
}
