using System.Collections.Concurrent;
using System.Threading;
using SailNexus.Models.Scrapers;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Service for handling scraper errors with retry, circuit breaker, and fallback mechanisms.
/// Following IDesign methodology - this service handles pure error processing logic.
/// Database operations are handled by IScraperErrorBoundaryManager.
/// </summary>
public interface IScraperErrorBoundaryService
{
    Task<ScraperOperationResult<T>> ExecuteWithFallbackAsync<T>(
        Func<Task<T>> primaryOperation,
        Func<Task<T>>? fallbackOperation,
        ScraperOperationContext context);

    Task<ScraperOperationResult<T>> ExecuteWithRetryAsync<T>(
        Func<Task<T>> operation,
        ScraperOperationContext context,
        int maxRetries = 3);

    /// <summary>
    /// Classify an exception into an error category
    /// </summary>
    string ClassifyError(Exception exception);

    /// <summary>
    /// Classify an exception into a structured ScraperErrorCode enum value
    /// </summary>
    ScraperErrorCode ClassifyErrorCode(Exception exception);

    RecoveryStrategy DetermineRecoveryStrategy(Exception error, ScraperErrorStatistics stats);

    /// <summary>
    /// Record a successful operation for the scraper (in-memory tracking)
    /// </summary>
    void RecordSuccess(int scraperId);

    /// <summary>
    /// Record a failed operation for the scraper (in-memory tracking)
    /// </summary>
    void RecordFailure(int scraperId, Exception error);

    bool CanAttemptRecovery(int scraperId);

    void RecordRecoveryAttempt(int scraperId);

    ScraperErrorStatistics GetInMemoryStatistics(int scraperId);
}

public class ScraperOperationContext
{
    public int ScraperConfigurationId { get; set; }
    public string OperationType { get; set; } = string.Empty;
    public Dictionary<string, object> Metadata { get; set; } = new();
    public TimeSpan Timeout { get; set; } = TimeSpan.FromMinutes(5);
    public bool AllowFallback { get; set; } = true;
    public int Priority { get; set; } = 1; // 1 = normal, 2 = high, 3 = critical
}

public class ScraperOperationResult<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public Exception? Error { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCategory { get; set; }
    public bool UsedFallback { get; set; }
    public int RetryCount { get; set; }
    public TimeSpan ElapsedTime { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
}

public class ScraperErrorStatistics
{
    public int ScraperConfigurationId { get; set; }

    // Backing fields for thread-safe atomic increment via Interlocked
    internal int _totalRequests;
    internal int _failedRequests;

    public int TotalRequests
    {
        get => Volatile.Read(ref _totalRequests);
        set => Interlocked.Exchange(ref _totalRequests, value);
    }

    public int FailedRequests
    {
        get => Volatile.Read(ref _failedRequests);
        set => Interlocked.Exchange(ref _failedRequests, value);
    }

    public double ErrorRate => TotalRequests > 0 ? (double)FailedRequests / TotalRequests : 0.0;

    /// <summary>
    /// Thread-safe dictionary for tracking errors by category.
    /// Uses ConcurrentDictionary to prevent race conditions during concurrent updates.
    /// </summary>
    public ConcurrentDictionary<string, int> ErrorsByCategory { get; set; } = new();

    public DateTime LastError { get; set; }
    public TimeSpan AverageResponseTime { get; set; }
    public bool IsHealthy => ErrorRate < 0.1; // Less than 10% error rate
}

public enum RecoveryStrategy
{
    None,
    Retry,
    FallbackToDifferentScraper,
    TemporaryDisable,
    RestartProcess,
    SwitchToManualMode,
    UseCache
}
