using System.Linq.Expressions;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Enqueues background jobs on the Hangfire queue. Narrow interface owning
/// only the "submit work" side of the background-job lifecycle.
/// </summary>
public interface IBackgroundJobEnqueuer
{
    /// <summary>
    /// Enqueue a job for immediate execution.
    /// </summary>
    Task<string> EnqueueJobAsync<T>(Expression<Func<T, Task>> methodCall);

    /// <summary>
    /// Schedule a job to run after a specified delay.
    /// </summary>
    Task<string> ScheduleJobAsync<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay);

    /// <summary>
    /// Schedule a recurring job with a cron expression.
    /// </summary>
    Task<string> ScheduleRecurringJobAsync<T>(
        string jobId,
        Expression<Func<T, Task>> methodCall,
        string cronExpression,
        TimeZoneInfo? timeZone = null);
}
