namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Configuration options for the background job services (queue defaults,
/// retention, retry, monitoring).
/// </summary>
public class ScheduleBackgroundJobOptions
{
    /// <summary>
    /// Default queue name for jobs.
    /// </summary>
    public string DefaultQueue { get; set; } = "default";

    /// <summary>
    /// Number of days to retain job information.
    /// </summary>
    public int JobRetentionDays { get; set; } = 7;

    /// <summary>
    /// Maximum number of retry attempts for failed jobs.
    /// </summary>
    public int MaxRetryAttempts { get; set; } = 3;

    /// <summary>
    /// Enable job performance monitoring.
    /// </summary>
    public bool EnableJobMonitoring { get; set; } = true;

    /// <summary>
    /// Enable automatic cleanup of old completed/cancelled jobs.
    /// </summary>
    public bool EnableAutoCleanup { get; set; } = true;
}

/// <summary>
/// Information about a scheduled (one-shot) job persisted in the cache.
/// </summary>
public class ScheduledJobInfo
{
    public string JobId { get; set; } = string.Empty;
    public string JobType { get; set; } = string.Empty;
    public string MethodName { get; set; } = string.Empty;
    public DateTime ScheduledAt { get; set; }
    public TimeSpan? DelayDuration { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Queue { get; set; } = string.Empty;
    public DateTime? CompletedAt { get; set; }
    public DateTime? CancelledAt { get; set; }
}

/// <summary>
/// Information about a recurring job persisted in the cache.
/// </summary>
public class RecurringJobInfo
{
    public string JobId { get; set; } = string.Empty;
    public string JobType { get; set; } = string.Empty;
    public string MethodName { get; set; } = string.Empty;
    public string CronExpression { get; set; } = string.Empty;
    public string TimeZone { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Queue { get; set; } = string.Empty;
    public DateTime? NextExecution { get; set; }
    public DateTime? LastExecution { get; set; }
    public DateTime? CancelledAt { get; set; }
}

/// <summary>
/// String status constants persisted alongside cached job info. These are
/// distinct from <see cref="SailNexus.Models.Scheduling.JobStatus"/> values
/// (which are domain-level scheduled-job statuses) and exist purely to
/// describe the Hangfire lifecycle.
/// </summary>
internal static class BackgroundJobStatusConstants
{
    public const string Enqueued = "enqueued";
    public const string Scheduled = "scheduled";
    public const string Active = "active";
    public const string Cancelled = "cancelled";
    public const string Unknown = "Unknown";
}
