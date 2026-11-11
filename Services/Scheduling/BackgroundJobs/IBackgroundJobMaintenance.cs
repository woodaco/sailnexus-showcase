namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Long-running maintenance operations on the background-job system:
/// retry, retention cleanup, and batch enrichment of pending boats.
/// </summary>
public interface IBackgroundJobMaintenance
{
    /// <summary>
    /// Retry (requeue) a failed job.
    /// </summary>
    Task<bool> RetryFailedJobAsync(string jobId);

    /// <summary>
    /// Clean up completed / cancelled / failed jobs older than the given
    /// retention window.
    /// </summary>
    Task<int> CleanupOldJobsAsync(int retentionDays);

    /// <summary>
    /// Enqueue enrichment for the boats currently flagged as pending
    /// (low quality score or missing critical specs).
    /// </summary>
    Task<int> EnrichPendingBoatsAsync();
}
