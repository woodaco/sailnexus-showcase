namespace SailNexus.Models.Configuration;

/// <summary>
/// Configuration for job execution settings, background tasks, and batch processing.
/// All job-related thresholds and limits should be defined here, not hardcoded.
/// </summary>
public class JobExecutionConfiguration
{
    public int Id { get; set; }

    #region Stale Job Detection

    /// <summary>
    /// Maximum minutes a job can run before being marked as stale/stuck.
    /// Default: 15 minutes.
    /// </summary>
    public int MaxRunningExecutionMinutes { get; set; } = 15;

    /// <summary>
    /// Maximum minutes before a stale scraper run is cleaned up.
    /// Default: 5 minutes.
    /// </summary>
    public int StaleRunCleanupThresholdMinutes { get; set; } = 5;

    /// <summary>
    /// Maximum minutes before a stale enrichment job is recovered.
    /// Default: 30 minutes.
    /// </summary>
    public int StaleEnrichmentJobThresholdMinutes { get; set; } = 30;

    /// <summary>
    /// Force cleanup threshold in hours for jobs that are definitely stuck.
    /// Default: 1 hour.
    /// </summary>
    public int ForceCleanupThresholdHours { get; set; } = 1;

    #endregion

    #region Batch Processing

    /// <summary>
    /// Maximum batch size for AI analysis jobs.
    /// Default: 50 items per batch.
    /// </summary>
    public int AiAnalysisBatchSize { get; set; } = 50;

    /// <summary>
    /// Delay in seconds between processing items in batch jobs.
    /// Default: 5 seconds.
    /// </summary>
    public int BatchProcessingDelaySeconds { get; set; } = 5;

    /// <summary>
    /// Delay in seconds between enrichment jobs.
    /// Default: 30 seconds.
    /// </summary>
    public int DelayBetweenEnrichmentJobsSeconds { get; set; } = 30;

    /// <summary>
    /// Batch size for log integrity checks.
    /// Default: 1000 records.
    /// </summary>
    public int LogIntegrityBatchSize { get; set; } = 1000;

    /// <summary>
    /// Database command timeout in seconds for batch operations.
    /// Default: 300 seconds (5 minutes).
    /// </summary>
    public int DatabaseCommandTimeoutSeconds { get; set; } = 300;

    #endregion

    #region Service Readiness

    /// <summary>
    /// Maximum minutes to wait for Python scraper service to be ready.
    /// Default: 5 minutes.
    /// </summary>
    public int PythonScraperReadyTimeoutMinutes { get; set; } = 5;

    /// <summary>
    /// Maximum minutes to wait for LLM service to be ready.
    /// Default: 5 minutes.
    /// </summary>
    public int LlmServiceReadyTimeoutMinutes { get; set; } = 5;

    #endregion

    #region Retry Settings

    /// <summary>
    /// Maximum retry attempts for job execution.
    /// Default: 3 attempts.
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Maximum delay in milliseconds for exponential backoff.
    /// Default: 30000ms (30 seconds).
    /// </summary>
    public int MaxRetryDelayMs { get; set; } = 30000;

    #endregion

    #region Audit Fields

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    #endregion
}
