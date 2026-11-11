namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Read-side queries against the background-job state: listings and
/// aggregate statistics.
/// </summary>
public interface IBackgroundJobReader
{
    /// <summary>
    /// Get the scheduled / enqueued jobs (paged). Falls back to Hangfire
    /// storage when the cache is cold.
    /// </summary>
    Task<List<Dictionary<string, object>>> GetScheduledJobsAsync(int skip = 0, int take = 50);

    /// <summary>
    /// Get the registered recurring jobs. Falls back to Hangfire storage
    /// when the cache is cold.
    /// </summary>
    Task<List<Dictionary<string, object>>> GetRecurringJobsAsync();

    /// <summary>
    /// Aggregate counts and previews across scheduled + recurring jobs.
    /// </summary>
    Task<Dictionary<string, object>> GetJobStatisticsAsync();
}
