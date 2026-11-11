using Hangfire;
using Microsoft.Extensions.Options;
using SailNexus.Infrastructure;
using System.Linq.Expressions;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Hangfire-backed implementation of <see cref="IBackgroundJobEnqueuer"/>.
/// </summary>
public sealed class BackgroundJobEnqueuer : IBackgroundJobEnqueuer
{
    private readonly ILogger<BackgroundJobEnqueuer> _logger;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly ScheduleBackgroundJobOptions _options;
    private readonly BackgroundJobCacheStore _cache;

    public BackgroundJobEnqueuer(
        ILogger<BackgroundJobEnqueuer> logger,
        IBackgroundJobClient backgroundJobClient,
        IRecurringJobManager recurringJobManager,
        IOptions<ScheduleBackgroundJobOptions> options,
        ICacheService cacheService)
    {
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
        _recurringJobManager = recurringJobManager;
        _options = options.Value;
        _cache = new BackgroundJobCacheStore(cacheService, logger, _options);

        _logger.LogDebug("BackgroundJobEnqueuer initialized with queue: {DefaultQueue}", _options.DefaultQueue);
    }

    public async Task<string> EnqueueJobAsync<T>(Expression<Func<T, Task>> methodCall)
    {
        try
        {
            _logger.LogDebug("Enqueuing job for immediate execution");

            var jobId = _backgroundJobClient.Enqueue(methodCall);

            if (string.IsNullOrEmpty(jobId))
            {
                _logger.LogError("Failed to enqueue job - Hangfire returned null job ID");
                return string.Empty;
            }

            var jobInfo = new ScheduledJobInfo
            {
                JobId = jobId,
                JobType = typeof(T).Name,
                MethodName = BackgroundJobCronUtility.ExtractMethodName(methodCall),
                ScheduledAt = DateTime.UtcNow,
                DelayDuration = TimeSpan.Zero,
                Status = BackgroundJobStatusConstants.Enqueued,
                Queue = _options.DefaultQueue
            };

            await _cache.CacheJobInfoAsync(jobId, jobInfo);
            await _cache.UpdateScheduledJobsListAsync(jobId, jobInfo);

            _logger.LogInformation("Job enqueued successfully: {JobId}, Type: {JobType}, Method: {MethodName}",
                jobId, typeof(T).Name, jobInfo.MethodName);

            return jobId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enqueuing job for type: {JobType}", typeof(T).Name);
            return string.Empty;
        }
    }

    public async Task<string> ScheduleJobAsync<T>(Expression<Func<T, Task>> methodCall, TimeSpan delay)
    {
        try
        {
            _logger.LogDebug("Scheduling job with delay: {Delay}", delay);

            var jobId = _backgroundJobClient.Schedule(methodCall, delay);

            if (string.IsNullOrEmpty(jobId))
            {
                _logger.LogError("Failed to schedule job - Hangfire returned null job ID");
                return string.Empty;
            }

            var jobInfo = new ScheduledJobInfo
            {
                JobId = jobId,
                JobType = typeof(T).Name,
                MethodName = BackgroundJobCronUtility.ExtractMethodName(methodCall),
                ScheduledAt = DateTime.UtcNow,
                DelayDuration = delay,
                Status = BackgroundJobStatusConstants.Scheduled,
                Queue = _options.DefaultQueue
            };

            await _cache.CacheJobInfoAsync(jobId, jobInfo);
            await _cache.UpdateScheduledJobsListAsync(jobId, jobInfo);

            _logger.LogInformation(
                "Job scheduled successfully: {JobId}, Type: {JobType}, Method: {MethodName}, Delay: {Delay}",
                jobId, typeof(T).Name, jobInfo.MethodName, delay);

            return jobId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scheduling job for type: {JobType}", typeof(T).Name);
            return string.Empty;
        }
    }

    public async Task<string> ScheduleRecurringJobAsync<T>(
        string jobId,
        Expression<Func<T, Task>> methodCall,
        string cronExpression,
        TimeZoneInfo? timeZone = null)
    {
        try
        {
            _logger.LogDebug("Scheduling recurring job: {JobId}, Cron: {CronExpression}", jobId, cronExpression);

            if (string.IsNullOrWhiteSpace(jobId))
            {
                jobId = Guid.NewGuid().ToString();
            }

            if (!BackgroundJobCronUtility.IsValidCronExpression(cronExpression))
            {
                _logger.LogError("Invalid cron expression provided: {CronExpression}", cronExpression);
                return string.Empty;
            }

            timeZone ??= TimeZoneInfo.Local;

            _recurringJobManager.AddOrUpdate(
                jobId,
                _options.DefaultQueue,
                methodCall,
                cronExpression,
                new RecurringJobOptions { TimeZone = timeZone });

            var jobInfo = new RecurringJobInfo
            {
                JobId = jobId,
                JobType = typeof(T).Name,
                MethodName = BackgroundJobCronUtility.ExtractMethodName(methodCall),
                CronExpression = cronExpression,
                TimeZone = timeZone.Id,
                CreatedAt = DateTime.UtcNow,
                Status = BackgroundJobStatusConstants.Active,
                Queue = _options.DefaultQueue,
                NextExecution = BackgroundJobCronUtility.GetNextExecutionTime(cronExpression, timeZone, _logger)
            };

            await _cache.CacheRecurringJobInfoAsync(jobId, jobInfo);

            _logger.LogInformation(
                "Recurring job scheduled successfully: {JobId}, Type: {JobType}, Method: {MethodName}, Cron: {CronExpression}",
                jobId, typeof(T).Name, jobInfo.MethodName, cronExpression);

            return jobId;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error scheduling recurring job: {JobId}, Type: {JobType}", jobId, typeof(T).Name);
            return string.Empty;
        }
    }
}
