namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration entity for resilience patterns including circuit breaker, retry policies,
/// bulkhead isolation, and timeout settings for the application and Python scraper service.
/// </summary>
public class ResilienceConfiguration
{
    /// <summary>
    /// Unique identifier for the resilience configuration.
    /// </summary>
    public int Id { get; set; }

    #region General Retry Settings

    /// <summary>
    /// Maximum number of retry attempts for transient failures.
    /// Default: 3 retries before giving up.
    /// </summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>
    /// Base delay in seconds between retry attempts.
    /// Used as the starting point for exponential backoff calculations.
    /// Default: 1 second.
    /// </summary>
    public int BaseDelaySeconds { get; set; } = 1;

    /// <summary>
    /// Maximum delay in seconds between retry attempts.
    /// Caps the exponential backoff to prevent excessively long waits.
    /// Default: 30 seconds.
    /// </summary>
    public int MaxDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Timeout in seconds for individual operations.
    /// Operations exceeding this duration will be cancelled.
    /// Default: 30 seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    #endregion

    #region Circuit Breaker Settings

    /// <summary>
    /// Number of consecutive failures required to trip the circuit breaker.
    /// When this threshold is reached, the circuit opens and subsequent calls fail fast.
    /// Default: 5 failures.
    /// </summary>
    public int CircuitBreakerFailureThreshold { get; set; } = 5;

    /// <summary>
    /// Duration in seconds the circuit breaker remains open before transitioning to half-open.
    /// During this period, all calls fail immediately without attempting the operation.
    /// Default: 60 seconds.
    /// </summary>
    public int CircuitBreakerDurationSeconds { get; set; } = 60;

    /// <summary>
    /// Indicates whether circuit breaker functionality is enabled.
    /// When disabled, the system will continue retrying without circuit breaking protection.
    /// Default: true (enabled).
    /// </summary>
    public bool EnableCircuitBreaker { get; set; } = true;

    #endregion

    #region Bulkhead Settings

    /// <summary>
    /// Maximum number of concurrent executions allowed by the bulkhead policy.
    /// Limits parallel operations to prevent resource exhaustion.
    /// Default: 10 concurrent operations.
    /// </summary>
    public int BulkheadMaxParallelization { get; set; } = 10;

    /// <summary>
    /// Maximum number of actions that can be queued when bulkhead is at capacity.
    /// Additional requests beyond this limit will be rejected immediately.
    /// Default: 20 queued actions.
    /// </summary>
    public int BulkheadMaxQueuingActions { get; set; } = 20;

    #endregion

    #region Python Scraper Service Settings

    /// <summary>
    /// Maximum retry attempts specifically for Python scraper service operations.
    /// Higher than general retries due to the nature of web scraping being prone to transient failures.
    /// Default: 10 retries.
    /// </summary>
    public int PythonScraperMaxRetries { get; set; } = 10;

    /// <summary>
    /// Base delay in seconds for Python scraper retry backoff.
    /// Slightly longer than general base delay to accommodate external website rate limits.
    /// Default: 2 seconds.
    /// </summary>
    public int PythonScraperBaseDelay { get; set; } = 2;

    /// <summary>
    /// Maximum delay in seconds for Python scraper retry backoff.
    /// Extended maximum to handle websites with aggressive rate limiting.
    /// Default: 60 seconds.
    /// </summary>
    public int PythonScraperMaxDelay { get; set; } = 60;

    /// <summary>
    /// Timeout in seconds for Python scraper operations.
    /// Extended timeout to accommodate slow-loading pages and complex scraping operations.
    /// Default: 300 seconds (5 minutes).
    /// </summary>
    public int PythonScraperTimeout { get; set; } = 300;

    /// <summary>
    /// Circuit breaker duration in seconds specifically for Python scraper service.
    /// Longer duration to allow external websites time to recover from issues.
    /// Default: 120 seconds (2 minutes).
    /// </summary>
    public int PythonScraperCBDuration { get; set; } = 120;

    #endregion

    #region Audit Fields

    /// <summary>
    /// Timestamp when this configuration was initially created.
    /// Automatically set when the entity is first persisted.
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Timestamp when this configuration was last modified.
    /// Updated automatically whenever the configuration is changed.
    /// </summary>
    public DateTime UpdatedAt { get; set; }

    #endregion
}
