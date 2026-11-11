namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Cancels in-flight or scheduled background jobs and reports per-job
/// status. Narrow interface owning the "stop / inspect a known job"
/// surface.
/// </summary>
public interface IBackgroundJobCanceller
{
    /// <summary>
    /// Cancel a one-shot scheduled or enqueued job.
    /// </summary>
    Task<bool> CancelJobAsync(string jobId);

    /// <summary>
    /// Cancel (remove) a recurring job.
    /// </summary>
    Task<bool> CancelRecurringJobAsync(string jobId);

    /// <summary>
    /// Get the cached status snapshot for a single job.
    /// </summary>
    Task<Dictionary<string, object>> GetJobStatusAsync(string jobId);
}
