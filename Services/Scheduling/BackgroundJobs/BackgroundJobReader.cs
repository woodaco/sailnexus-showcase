using Hangfire;
using Hangfire.Storage;
using Microsoft.Extensions.Options;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Hangfire-backed implementation of <see cref="IBackgroundJobReader"/>.
/// </summary>
public sealed class BackgroundJobReader : IBackgroundJobReader
{
    private const int MaxEnqueuedJobsToFetch = 100;
    private const int NextExecutionsPreviewCount = 5;

    private readonly ILogger<BackgroundJobReader> _logger;
    private readonly ScheduleBackgroundJobOptions _options;
    private readonly BackgroundJobCacheStore _cache;

    public BackgroundJobReader(
        ILogger<BackgroundJobReader> logger,
        IOptions<ScheduleBackgroundJobOptions> options,
        ICacheService cacheService)
    {
        _logger = logger;
        _options = options.Value;
        _cache = new BackgroundJobCacheStore(cacheService, logger, _options);
    }

    public async Task<List<Dictionary<string, object>>> GetScheduledJobsAsync(int skip = 0, int take = 50)
    {
        try
        {
            _logger.LogDebug("Getting scheduled jobs: skip={Skip}, take={Take}", skip, take);

            var scheduledJobs = await _cache.GetScheduledJobsFromCacheAsync();

            if (scheduledJobs.Count == 0)
            {
                _logger.LogDebug("No scheduled jobs found in cache, querying Hangfire storage");

                try
                {
                    var monitor = JobStorage.Current?.GetMonitoringApi();
                    if (monitor != null)
                    {
                        var hangfireScheduled = monitor.ScheduledJobs(0, skip + take);
                        if (hangfireScheduled.Count > 0)
                        {
                            scheduledJobs = hangfireScheduled.Select(j => new ScheduledJobInfo
                            {
                                JobId = j.Key,
                                JobType = j.Value.Job?.Type?.Name ?? BackgroundJobStatusConstants.Unknown,
                                MethodName = j.Value.Job?.Method?.Name ?? BackgroundJobStatusConstants.Unknown,
                                ScheduledAt = j.Value.ScheduledAt ?? DateTime.UtcNow,
                                DelayDuration = j.Value.EnqueueAt > DateTime.UtcNow
                                    ? j.Value.EnqueueAt - DateTime.UtcNow
                                    : TimeSpan.Zero,
                                Status = BackgroundJobStatusConstants.Scheduled,
                                Queue = j.Value.InScheduledState
                                    ? BackgroundJobStatusConstants.Scheduled
                                    : _options.DefaultQueue
                            }).ToList();

                            var enqueuedCount = monitor.EnqueuedCount(_options.DefaultQueue);
                            if (enqueuedCount > 0)
                            {
                                var enqueuedJobs = monitor.EnqueuedJobs(
                                    _options.DefaultQueue,
                                    0,
                                    (int)Math.Min(enqueuedCount, MaxEnqueuedJobsToFetch));
                                scheduledJobs.AddRange(enqueuedJobs.Select(j => new ScheduledJobInfo
                                {
                                    JobId = j.Key,
                                    JobType = j.Value.Job?.Type?.Name ?? BackgroundJobStatusConstants.Unknown,
                                    MethodName = j.Value.Job?.Method?.Name ?? BackgroundJobStatusConstants.Unknown,
                                    ScheduledAt = j.Value.EnqueuedAt ?? DateTime.UtcNow,
                                    Status = BackgroundJobStatusConstants.Enqueued,
                                    Queue = _options.DefaultQueue
                                }));
                            }

                            await _cache.UpdateScheduledJobsCacheAsync(scheduledJobs);

                            _logger.LogInformation(
                                "Retrieved {Count} jobs from Hangfire storage (cache was empty)",
                                scheduledJobs.Count);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not query Hangfire storage for scheduled jobs");
                }
            }

            if (scheduledJobs.Count == 0)
            {
                _logger.LogDebug("No scheduled jobs found in cache or Hangfire storage");
                return new List<Dictionary<string, object>>();
            }

            var result = scheduledJobs
                .Skip(skip)
                .Take(take)
                .Select(job => new Dictionary<string, object>
                {
                    ["job_id"] = job.JobId,
                    ["job_type"] = job.JobType,
                    ["method_name"] = job.MethodName,
                    ["scheduled_at"] = job.ScheduledAt,
                    ["status"] = job.Status,
                    ["queue"] = job.Queue,
                    ["delay_duration"] = job.DelayDuration?.TotalSeconds
                })
                .ToList();

            _logger.LogDebug("Retrieved {Count} scheduled jobs", result.Count);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduled jobs");
            return new List<Dictionary<string, object>>();
        }
    }

    public async Task<List<Dictionary<string, object>>> GetRecurringJobsAsync()
    {
        try
        {
            _logger.LogDebug("Getting recurring jobs");

            var recurringJobs = await _cache.GetRecurringJobsFromCacheAsync();

            if (recurringJobs.Count == 0)
            {
                _logger.LogDebug("No recurring jobs found in cache, querying Hangfire storage");

                try
                {
                    using var connection = JobStorage.Current?.GetConnection();
                    if (connection != null)
                    {
                        var hangfireRecurring = connection.GetRecurringJobs();
                        if (hangfireRecurring.Count > 0)
                        {
                            recurringJobs = hangfireRecurring.Select(j => new RecurringJobInfo
                            {
                                JobId = j.Id,
                                JobType = j.Job?.Type?.Name ?? BackgroundJobStatusConstants.Unknown,
                                MethodName = j.Job?.Method?.Name ?? BackgroundJobStatusConstants.Unknown,
                                CronExpression = j.Cron,
                                TimeZone = j.TimeZoneId ?? TimeZoneInfo.Local.Id,
                                CreatedAt = j.CreatedAt ?? DateTime.UtcNow,
                                Status = j.Removed
                                    ? BackgroundJobStatusConstants.Cancelled
                                    : BackgroundJobStatusConstants.Active,
                                Queue = j.Queue ?? _options.DefaultQueue,
                                NextExecution = j.NextExecution,
                                LastExecution = j.LastExecution
                            }).ToList();

                            await _cache.UpdateRecurringJobsCacheAsync(recurringJobs);

                            _logger.LogInformation(
                                "Retrieved {Count} recurring jobs from Hangfire storage (cache was empty)",
                                recurringJobs.Count);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not query Hangfire storage for recurring jobs");
                }
            }

            if (recurringJobs.Count == 0)
            {
                _logger.LogDebug("No recurring jobs found in cache or Hangfire storage");
                return new List<Dictionary<string, object>>();
            }

            var result = recurringJobs
                .Select(job => new Dictionary<string, object>
                {
                    ["job_id"] = job.JobId,
                    ["job_type"] = job.JobType,
                    ["method_name"] = job.MethodName,
                    ["cron_expression"] = job.CronExpression,
                    ["time_zone"] = job.TimeZone,
                    ["created_at"] = job.CreatedAt,
                    ["status"] = job.Status,
                    ["queue"] = job.Queue,
                    ["next_execution"] = job.NextExecution!,
                    ["last_execution"] = job.LastExecution!
                })
                .ToList();

            _logger.LogDebug("Retrieved {Count} recurring jobs", result.Count);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recurring jobs");
            return new List<Dictionary<string, object>>();
        }
    }

    public async Task<Dictionary<string, object>> GetJobStatisticsAsync()
    {
        try
        {
            _logger.LogDebug("Calculating job statistics");

            var cachedStats = await _cache.Cache.GetAsync<Dictionary<string, object>>(
                BackgroundJobCacheStore.JobStatisticsKey);
            if (cachedStats != null && cachedStats.Count > 0)
            {
                return cachedStats;
            }

            var scheduledJobs = await _cache.GetScheduledJobsFromCacheAsync();
            var recurringJobs = await _cache.GetRecurringJobsFromCacheAsync();

            var statistics = new Dictionary<string, object>
            {
                ["timestamp"] = DateTime.UtcNow,
                ["total_scheduled_jobs"] = scheduledJobs.Count,
                ["total_recurring_jobs"] = recurringJobs.Count,
                ["active_recurring_jobs"] = recurringJobs.Count(j => j.Status == BackgroundJobStatusConstants.Active),
                ["cancelled_recurring_jobs"] = recurringJobs.Count(j => j.Status == BackgroundJobStatusConstants.Cancelled),
                ["scheduled_jobs_by_status"] = scheduledJobs.GroupBy(j => j.Status).ToDictionary(g => g.Key, g => g.Count()),
                ["jobs_by_type"] = scheduledJobs
                    .Concat(recurringJobs.Select(r => new ScheduledJobInfo { JobType = r.JobType }))
                    .GroupBy(j => j.JobType)
                    .ToDictionary(g => g.Key, g => g.Count()),
                ["default_queue"] = _options.DefaultQueue,
                ["job_retention_days"] = _options.JobRetentionDays,
                ["max_retry_attempts"] = _options.MaxRetryAttempts
            };

            var nextExecutions = recurringJobs
                .Where(j => j.Status == BackgroundJobStatusConstants.Active && j.NextExecution.HasValue)
                .OrderBy(j => j.NextExecution)
                .Take(NextExecutionsPreviewCount)
                .Select(j => new { job_id = j.JobId, next_execution = j.NextExecution })
                .ToList();

            statistics["next_executions"] = nextExecutions;

            await _cache.Cache.SetAsync(
                BackgroundJobCacheStore.JobStatisticsKey,
                statistics,
                TimeSpan.FromMinutes(BackgroundJobCacheStore.StatisticsCacheMinutes));

            _logger.LogDebug(
                "Calculated job statistics: {ScheduledJobs} scheduled, {RecurringJobs} recurring",
                scheduledJobs.Count, recurringJobs.Count);

            return statistics;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating job statistics");
            return new Dictionary<string, object>
            {
                ["error"] = ex.Message,
                ["timestamp"] = DateTime.UtcNow
            };
        }
    }
}
