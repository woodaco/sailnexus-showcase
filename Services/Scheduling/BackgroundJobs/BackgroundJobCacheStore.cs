using SailNexus.Infrastructure;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Shared cache plumbing used by the segregated background-job services.
/// Wraps <see cref="ICacheService"/> with the cache keys, retention windows,
/// and swallow-and-log semantics that every background-job service needs.
/// Not exposed as a service contract — the segregated services consume the
/// concrete type directly because every method is pure I/O on the shared
/// cache layout.
/// </summary>
internal sealed class BackgroundJobCacheStore
{
    private readonly ICacheService _cacheService;
    private readonly ILogger _logger;
    private readonly ScheduleBackgroundJobOptions _options;

    public const string JobStatusPrefix = "job_status_";
    public const string ScheduledJobsKey = "scheduled_jobs_list";
    public const string RecurringJobsKey = "recurring_jobs_list";
    public const string JobStatisticsKey = "job_statistics";
    public const string RecurringJobCachePrefix = "recurring_";

    public const int ScheduledJobsCacheDays = 1;
    public const int RecurringJobCacheDays = 365;
    public const int StatisticsCacheMinutes = 5;

    public BackgroundJobCacheStore(
        ICacheService cacheService,
        ILogger logger,
        ScheduleBackgroundJobOptions options)
    {
        _cacheService = cacheService;
        _logger = logger;
        _options = options;
    }

    public ICacheService Cache => _cacheService;

    public async Task CacheJobInfoAsync(string jobId, ScheduledJobInfo jobInfo)
    {
        try
        {
            var cacheKey = JobStatusPrefix + jobId;
            await _cacheService.SetAsync(cacheKey, jobInfo, TimeSpan.FromDays(_options.JobRetentionDays));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to cache job info for job: {JobId}", jobId);
        }
    }

    public async Task<ScheduledJobInfo?> GetCachedJobInfoAsync(string jobId)
    {
        try
        {
            var cacheKey = JobStatusPrefix + jobId;
            return await _cacheService.GetAsync<ScheduledJobInfo>(cacheKey);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get cached job info for job: {JobId}", jobId);
            return null;
        }
    }

    public async Task CacheRecurringJobInfoAsync(string jobId, RecurringJobInfo jobInfo)
    {
        try
        {
            var cacheKey = RecurringJobCachePrefix + JobStatusPrefix + jobId;
            await _cacheService.SetAsync(cacheKey, jobInfo, TimeSpan.FromDays(RecurringJobCacheDays));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to cache recurring job info for job: {JobId}", jobId);
        }
    }

    public async Task<RecurringJobInfo?> GetCachedRecurringJobInfoAsync(string jobId)
    {
        try
        {
            var cacheKey = RecurringJobCachePrefix + JobStatusPrefix + jobId;
            return await _cacheService.GetAsync<RecurringJobInfo>(cacheKey);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get cached recurring job info for job: {JobId}", jobId);
            return null;
        }
    }

    public async Task UpdateScheduledJobsListAsync(string jobId, ScheduledJobInfo jobInfo)
    {
        try
        {
            var existingJobs = await GetScheduledJobsFromCacheAsync();
            existingJobs.Add(jobInfo);
            await UpdateScheduledJobsCacheAsync(existingJobs);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to update scheduled jobs list for job: {JobId}", jobId);
        }
    }

    public async Task<List<ScheduledJobInfo>> GetScheduledJobsFromCacheAsync()
    {
        try
        {
            var cached = await _cacheService.GetAsync<List<ScheduledJobInfo>>(ScheduledJobsKey);
            return cached ?? new List<ScheduledJobInfo>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get scheduled jobs from cache");
            return new List<ScheduledJobInfo>();
        }
    }

    public async Task<List<RecurringJobInfo>> GetRecurringJobsFromCacheAsync()
    {
        try
        {
            var cached = await _cacheService.GetAsync<List<RecurringJobInfo>>(RecurringJobsKey);
            return cached ?? new List<RecurringJobInfo>();
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to get recurring jobs from cache");
            return new List<RecurringJobInfo>();
        }
    }

    public async Task UpdateScheduledJobsCacheAsync(List<ScheduledJobInfo> jobs)
    {
        try
        {
            await _cacheService.SetAsync(ScheduledJobsKey, jobs, TimeSpan.FromDays(ScheduledJobsCacheDays));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to update scheduled jobs cache");
        }
    }

    public async Task UpdateRecurringJobsCacheAsync(List<RecurringJobInfo> jobs)
    {
        try
        {
            await _cacheService.SetAsync(RecurringJobsKey, jobs, TimeSpan.FromDays(ScheduledJobsCacheDays));
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to update recurring jobs cache");
        }
    }

    public async Task RemoveJobStatusAsync(string jobId)
    {
        try
        {
            await _cacheService.RemoveAsync(JobStatusPrefix + jobId);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to remove cached job status for: {JobId}", jobId);
        }
    }
}
