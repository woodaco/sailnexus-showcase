using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Abstract;

/// <summary>
/// Manager for handling scraper error boundary operations.
/// Implements IDesign methodology - orchestrates error handling with data access.
/// </summary>
public interface IScraperErrorBoundaryManager
{
    /// <summary>
    /// Execute scraper operation with error handling and fallbacks
    /// </summary>
    Task<ScraperOperationResult<T>> ExecuteWithFallbackAsync<T>(
        Func<Task<T>> primaryOperation,
        Func<Task<T>>? fallbackOperation,
        ScraperOperationContext context);

    /// <summary>
    /// Execute scraper operation with automatic retry and circuit breaker
    /// </summary>
    Task<ScraperOperationResult<T>> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        ScraperOperationContext context,
        int maxRetries = 3);

    /// <summary>
    /// Handle a failure and determine recovery strategy based on error type and history
    /// </summary>
    Task<RecoveryStrategy> HandleFailureAsync(ScraperOperationContext context, Exception error);

    /// <summary>
    /// Get current error statistics for a scraper
    /// </summary>
    Task<ScraperErrorStatistics> GetErrorStatisticsAsync(int scraperId);

    /// <summary>
    /// Attempt to recover a failed scraper
    /// </summary>
    Task<bool> AttemptRecoveryAsync(int scraperId, RecoveryStrategy strategy);

    /// <summary>
    /// Check if a scraper should be temporarily disabled based on error rate
    /// </summary>
    Task<bool> ShouldDisableScraperAsync(int scraperId);
}
