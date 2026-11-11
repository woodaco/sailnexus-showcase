using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Configuration;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that cleans up stale scraper runs:
/// 1. Finds runs that have been "Running" for too long with no heartbeat
/// 2. Marks them as Failed with an appropriate error message
/// 3. Notifies connected clients via SignalR
///
/// This job runs periodically to ensure orphaned runs don't accumulate
/// when Python callbacks fail or the scraper service crashes.
/// </summary>
public class StaleRunCleanupJob
{
    private readonly IScraperRunRepository _scraperRunRepository;
    private readonly IHubContext<ScraperHub> _scraperHubContext;
    private readonly IDatabaseConfigurationProvider _configProvider;
    private readonly ILogger<StaleRunCleanupJob> _logger;

    public StaleRunCleanupJob(
        IScraperRunRepository scraperRunRepository,
        IHubContext<ScraperHub> scraperHubContext,
        IDatabaseConfigurationProvider configProvider,
        ILogger<StaleRunCleanupJob> logger)
    {
        _scraperRunRepository = scraperRunRepository;
        _scraperHubContext = scraperHubContext;
        _configProvider = configProvider;
        _logger = logger;
    }

    /// <summary>
    /// Clean up stale scraper runs - runs periodically via Hangfire
    /// </summary>
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 2, DelaysInSeconds = new[] { 60, 300 })]
    [Queue("maintenance")]
    public async Task CleanupStaleRunsAsync()
    {
        _logger.LogInformation("🧹 Starting stale scraper run cleanup job");

        try
        {
            // Get configurable threshold from database configuration
            var jobConfig = await _configProvider.GetJobExecutionConfigurationAsync();
            var thresholdMinutes = jobConfig.StaleRunCleanupThresholdMinutes;
            var staleThreshold = TimeSpan.FromMinutes(thresholdMinutes);

            // MONITORING: Log current active runs count for visibility
            var allActiveRuns = await _scraperRunRepository.GetRunningRunsAsync();
            _logger.LogInformation("📊 Current scraper status: {ActiveCount} active runs", allActiveRuns.Count);

            if (allActiveRuns.Any())
            {
                foreach (var activeRun in allActiveRuns.Take(10))
                {
                    var age = DateTime.UtcNow - activeRun.StartTime;
                    var lastHeartbeatAge = activeRun.LastHeartbeat.HasValue
                        ? DateTime.UtcNow - activeRun.LastHeartbeat.Value
                        : (TimeSpan?)null;

                    _logger.LogDebug("  Active run {RunId}: ScraperId={ScraperId}, Age={AgeMinutes:F0}min, LastHeartbeat={HeartbeatAge}",
                        activeRun.Id,
                        activeRun.ScraperConfigurationId,
                        age.TotalMinutes,
                        lastHeartbeatAge.HasValue ? $"{lastHeartbeatAge.Value.TotalMinutes:F0}min ago" : "never");
                }

                if (allActiveRuns.Count > 10)
                {
                    _logger.LogDebug("  ... and {MoreCount} more active runs", allActiveRuns.Count - 10);
                }
            }

            // Find stale runs (no heartbeat within threshold)
            var staleRuns = await _scraperRunRepository.GetStaleRunsAsync(staleThreshold);

            if (!staleRuns.Any())
            {
                _logger.LogInformation("✅ No stale runs found (threshold: {ThresholdMinutes} minutes)", thresholdMinutes);
                return;
            }

            _logger.LogWarning("⚠️ Found {StaleCount} stale runs to clean up (threshold: {ThresholdMinutes} minutes)",
                staleRuns.Count, thresholdMinutes);

            foreach (var run in staleRuns)
            {
                var runAge = DateTime.UtcNow - run.StartTime;
                _logger.LogWarning("  ❌ Stale run: ID={RunId}, ScraperId={ScraperId}, Started={StartTime}, Age={AgeMinutes:F0}min, LastHeartbeat={LastHeartbeat}",
                    run.Id,
                    run.ScraperConfigurationId,
                    run.StartTime.ToString("HH:mm:ss"),
                    runAge.TotalMinutes,
                    run.LastHeartbeat?.ToString("HH:mm:ss") ?? "never");
            }

            // Mark all stale runs as failed
            var cleanedCount = await _scraperRunRepository.MarkStaleRunsAsFailedAsync(staleThreshold);

            _logger.LogInformation("🧹 Cleaned up {CleanedCount} stale runs", cleanedCount);

            // Notify connected clients that runs have been updated
            if (cleanedCount > 0)
            {
                await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.StaleRunsCleanedUp, new
                {
                    cleanedCount,
                    timestamp = DateTime.UtcNow,
                    message = $"{cleanedCount} stale runs were automatically marked as failed",
                    activeRunsRemaining = allActiveRuns.Count - cleanedCount
                });

                // Also broadcast a refresh signal so UI updates immediately
                await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.RefreshScraperStatus, new
                {
                    reason = "stale_cleanup",
                    timestamp = DateTime.UtcNow
                });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error during stale run cleanup");
            throw; // Re-throw for Hangfire retry
        }
    }

    /// <summary>
    /// One-time cleanup of all orphaned runs - useful after system restart or maintenance
    /// </summary>
    [DisableConcurrentExecution(timeoutInSeconds: 300)]
    [AutomaticRetry(Attempts = 1)]
    [Queue("maintenance")]
    public async Task ForceCleanupAllStaleRunsAsync()
    {
        _logger.LogWarning("Force cleanup of ALL stale runs initiated");

        try
        {
            // Get configurable force cleanup threshold from database
            var jobConfig = await _configProvider.GetJobExecutionConfigurationAsync();
            var forceThreshold = TimeSpan.FromHours(jobConfig.ForceCleanupThresholdHours);

            var staleRuns = await _scraperRunRepository.GetStaleRunsAsync(forceThreshold);

            if (!staleRuns.Any())
            {
                _logger.LogInformation("No runs found older than {Hours} hours to force-clean", forceThreshold.TotalHours);
                return;
            }

            _logger.LogWarning("Force cleaning {Count} runs older than {Hours} hours",
                staleRuns.Count, forceThreshold.TotalHours);

            var cleanedCount = await _scraperRunRepository.MarkStaleRunsAsFailedAsync(forceThreshold);

            _logger.LogInformation("Force cleanup completed: {CleanedCount} runs marked as failed", cleanedCount);

            await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.StaleRunsCleanedUp, new
            {
                cleanedCount,
                timestamp = DateTime.UtcNow,
                message = $"Force cleanup: {cleanedCount} runs were marked as failed",
                isForceCleanup = true
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during force cleanup of stale runs");
            throw;
        }
    }
}
