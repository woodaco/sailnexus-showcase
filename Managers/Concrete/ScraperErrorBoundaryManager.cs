using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Scrapers;
using SailNexus.Monitoring;
using SailNexus.Services;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Concrete;

/// <summary>
/// Manager for handling scraper error boundary operations.
/// Implements IDesign methodology - orchestrates error handling with data access.
/// The actual error processing logic is delegated to IScraperErrorBoundaryService.
/// </summary>
public class ScraperErrorBoundaryManager : IScraperErrorBoundaryManager
{
    // Thresholds for elevated alerting and disable recommendations.
    private const double CriticalErrorRateThreshold = 0.7;
    private const int CriticalErrorRateMinSamples = 10;
    private const double DisableErrorRateThreshold = 0.8;
    private const int DisableMinSamples = 5;
    private static readonly TimeSpan StatisticsWindow = TimeSpan.FromHours(1);

    private readonly SailboatNexusContext _context;
    private readonly IScraperErrorBoundaryService _errorBoundaryService;
    private readonly IScraperHealthService _healthService;
    private readonly ILogger<ScraperErrorBoundaryManager> _logger;

    public ScraperErrorBoundaryManager(
        SailboatNexusContext context,
        IScraperErrorBoundaryService errorBoundaryService,
        IScraperHealthService healthService,
        ILogger<ScraperErrorBoundaryManager> logger)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _errorBoundaryService = errorBoundaryService ?? throw new ArgumentNullException(nameof(errorBoundaryService));
        _healthService = healthService ?? throw new ArgumentNullException(nameof(healthService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ScraperOperationResult<T>> ExecuteWithFallbackAsync<T>(
        Func<Task<T>> primaryOperation,
        Func<Task<T>>? fallbackOperation,
        ScraperOperationContext context)
    {
        // Delegate to the service for the actual execution logic
        var result = await _errorBoundaryService.ExecuteWithFallbackAsync(primaryOperation, fallbackOperation, context);

        // Record the outcome in the health service. Success is tracked
        // in-memory by the boundary service itself; only failures need
        // to be persisted via the health service.
        if (!result.Success && result.Error != null)
        {
            await RecordFailureAsync(context.ScraperConfigurationId, result.Error);
        }

        return result;
    }

    public async Task<ScraperOperationResult<T>> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        ScraperOperationContext context,
        int maxRetries = 3)
    {
        return await _errorBoundaryService.ExecuteWithRetryAsync(operation, context, maxRetries);
    }

    public async Task<RecoveryStrategy> HandleFailureAsync(ScraperOperationContext context, Exception error)
    {
        // Get error statistics from the database
        var stats = await GetErrorStatisticsFromDatabaseAsync(context.ScraperConfigurationId);

        // Let the service determine the recovery strategy based on the error and stats
        var strategy = _errorBoundaryService.DetermineRecoveryStrategy(error, stats);

        _logger.LogWarning("Handling failure for scraper {ScraperConfigurationId}. Error rate: {ErrorRate:P2}. Strategy: {Strategy}",
            context.ScraperConfigurationId, stats.ErrorRate, strategy);

        // Critical-error-rate alerting: logged as a critical-level log event.
        // The admin dashboard's SignalR consumer picks up critical log events
        // via LogIntegrityStatus / ScraperStuckAlert channels (see
        // ScraperAlertsManager). Direct per-user inbox notification for a
        // placeholder "admin" user was dead code in the legacy system and
        // is not reinstated here.
        if (stats.ErrorRate > CriticalErrorRateThreshold && stats.TotalRequests > CriticalErrorRateMinSamples)
        {
            _logger.LogCritical(
                "Scraper critical error rate: scraper={ScraperId} rate={ErrorRate:P1} strategy={Strategy} requests={Requests}",
                context.ScraperConfigurationId, stats.ErrorRate, strategy, stats.TotalRequests);
        }

        return strategy;
    }

    public async Task<ScraperErrorStatistics> GetErrorStatisticsAsync(int scraperId)
    {
        return await GetErrorStatisticsFromDatabaseAsync(scraperId);
    }

    public async Task<bool> AttemptRecoveryAsync(int scraperId, RecoveryStrategy strategy)
    {
        // Check if we can attempt recovery (throttle)
        if (!_errorBoundaryService.CanAttemptRecovery(scraperId))
        {
            _logger.LogDebug("Skipping recovery attempt for scraper {ScraperConfigurationId} - too recent", scraperId);
            return false;
        }

        _errorBoundaryService.RecordRecoveryAttempt(scraperId);
        _logger.LogInformation("Attempting recovery for scraper {ScraperConfigurationId} using strategy {Strategy}", scraperId, strategy);

        try
        {
            return strategy switch
            {
                RecoveryStrategy.RestartProcess => await RestartScraperProcessAsync(scraperId),
                RecoveryStrategy.TemporaryDisable => await TemporarilyDisableScraperAsync(scraperId),
                RecoveryStrategy.UseCache => await EnableCacheFallbackAsync(scraperId),
                RecoveryStrategy.SwitchToManualMode => await SwitchToManualModeAsync(scraperId),
                _ => true // Other strategies don't require explicit recovery actions
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Recovery attempt failed for scraper {ScraperConfigurationId} with strategy {Strategy}", scraperId, strategy);
            return false;
        }
    }

    public async Task<bool> ShouldDisableScraperAsync(int scraperId)
    {
        var stats = await GetErrorStatisticsFromDatabaseAsync(scraperId);

        // Disable if error rate is very high and we have enough samples
        var shouldDisable = stats.ErrorRate > DisableErrorRateThreshold && stats.TotalRequests >= DisableMinSamples;

        if (shouldDisable)
        {
            _logger.LogWarning("Recommending to disable scraper {ScraperConfigurationId} due to high error rate: {ErrorRate:P2}",
                scraperId, stats.ErrorRate);
        }

        return shouldDisable;
    }

    // Private Helper Methods

    private async Task<ScraperErrorStatistics> GetErrorStatisticsFromDatabaseAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        var stats = new ScraperErrorStatistics { ScraperConfigurationId = scraperId };
        var windowStart = DateTime.UtcNow - StatisticsWindow;

        try
        {
            var recentRuns = await _context.ScraperRuns
                .Where(r => r.ScraperConfigurationId == scraperId && r.StartTime >= windowStart)
                .ToListAsync(cancellationToken);

            stats.TotalRequests = recentRuns.Count;
            stats.FailedRequests = recentRuns.Count(r => r.Status == ScraperRunStatus.Failed);

            if (recentRuns.Count > 0)
            {
                stats.LastError = recentRuns
                    .Where(r => r.Status == ScraperRunStatus.Failed)
                    .Max(r => r.EndTime ?? r.StartTime);

                var completedRuns = recentRuns.Where(r => r.EndTime.HasValue).ToList();
                if (completedRuns.Count > 0)
                {
                    stats.AverageResponseTime = TimeSpan.FromTicks(
                        (long)completedRuns.Average(r => (r.EndTime!.Value - r.StartTime).Ticks));
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error getting statistics for scraper {ScraperConfigurationId}", scraperId);
        }

        return stats;
    }

    private async Task RecordFailureAsync(int scraperId, Exception error)
    {
        await _healthService.RecordRequestOutcomeAsync(scraperId, false, TimeSpan.Zero, error.Message);
    }

    private async Task<bool> RestartScraperProcessAsync(int scraperId)
    {
        _logger.LogInformation("Restarting scraper process for scraper {ScraperConfigurationId}", scraperId);
        // Implementation would depend on how scrapers are managed
        return await Task.FromResult(true);
    }

    private async Task<bool> TemporarilyDisableScraperAsync(int scraperId, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Temporarily disabling scraper {ScraperConfigurationId}", scraperId);

        try
        {
            var scraper = await _context.ScraperConfigurations.FindAsync(scraperId, cancellationToken);
            if (scraper != null)
            {
                scraper.IsActive = false;
                scraper.UpdatedAt = DateTime.UtcNow;
                await _context.SaveChangesAsync(cancellationToken);
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to disable scraper {ScraperConfigurationId}", scraperId);
        }

        return false;
    }

    private async Task<bool> EnableCacheFallbackAsync(int scraperId)
    {
        _logger.LogInformation("Enabling cache fallback for scraper {ScraperConfigurationId}", scraperId);
        // Implementation would enable cache-only mode for this scraper
        return await Task.FromResult(true);
    }

    private async Task<bool> SwitchToManualModeAsync(int scraperId)
    {
        _logger.LogInformation("Switching scraper {ScraperConfigurationId} to manual mode", scraperId);
        // Implementation would disable automatic runs and notify admins
        return await Task.FromResult(true);
    }
}
