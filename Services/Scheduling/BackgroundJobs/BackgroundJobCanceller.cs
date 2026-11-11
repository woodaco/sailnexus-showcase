using Hangfire;
using Microsoft.Extensions.Options;
using SailNexus.Infrastructure;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Hangfire-backed implementation of <see cref="IBackgroundJobCanceller"/>.
/// </summary>
public sealed class BackgroundJobCanceller : IBackgroundJobCanceller
{
    private readonly ILogger<BackgroundJobCanceller> _logger;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IRecurringJobManager _recurringJobManager;
    private readonly BackgroundJobCacheStore _cache;

    public BackgroundJobCanceller(
        ILogger<BackgroundJobCanceller> logger,
        IBackgroundJobClient backgroundJobClient,
        IRecurringJobManager recurringJobManager,
        IOptions<ScheduleBackgroundJobOptions> options,
        ICacheService cacheService)
    {
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
        _recurringJobManager = recurringJobManager;
        _cache = new BackgroundJobCacheStore(cacheService, logger, options.Value);
    }

    public async Task<bool> CancelJobAsync(string jobId)
    {
        try
        {
            _logger.LogDebug("Canceling job: {JobId}", jobId);

            if (string.IsNullOrWhiteSpace(jobId))
            {
                _logger.LogWarning("Job ID is null or empty");
                return false;
            }

            var success = _backgroundJobClient.Delete(jobId);

            if (success)
            {
                var cachedJob = await _cache.GetCachedJobInfoAsync(jobId);
                if (cachedJob != null)
                {
                    cachedJob.Status = BackgroundJobStatusConstants.Cancelled;
                    cachedJob.CancelledAt = DateTime.UtcNow;
                    await _cache.CacheJobInfoAsync(jobId, cachedJob);
                }

                _logger.LogInformation("Job cancelled successfully: {JobId}", jobId);
                return true;
            }

            _logger.LogWarning("Failed to cancel job: {JobId}", jobId);
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error canceling job: {JobId}", jobId);
            return false;
        }
    }

    public async Task<bool> CancelRecurringJobAsync(string jobId)
    {
        try
        {
            _logger.LogDebug("Canceling recurring job: {JobId}", jobId);

            if (string.IsNullOrWhiteSpace(jobId))
            {
                _logger.LogWarning("Job ID is null or empty");
                return false;
            }

            _recurringJobManager.RemoveIfExists(jobId);

            var cachedJob = await _cache.GetCachedRecurringJobInfoAsync(jobId);
            if (cachedJob != null)
            {
                cachedJob.Status = BackgroundJobStatusConstants.Cancelled;
                cachedJob.CancelledAt = DateTime.UtcNow;
                await _cache.CacheRecurringJobInfoAsync(jobId, cachedJob);
            }

            _logger.LogInformation("Recurring job cancelled successfully: {JobId}", jobId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error canceling recurring job: {JobId}", jobId);
            return false;
        }
    }

    public async Task<Dictionary<string, object>> GetJobStatusAsync(string jobId)
    {
        try
        {
            _logger.LogDebug("Getting job status: {JobId}", jobId);

            if (string.IsNullOrWhiteSpace(jobId))
            {
                return new Dictionary<string, object>
                {
                    ["error"] = "Job ID is null or empty",
                    ["status"] = "invalid"
                };
            }

            var cachedJob = await _cache.GetCachedJobInfoAsync(jobId);
            if (cachedJob != null)
            {
                var status = new Dictionary<string, object>
                {
                    ["job_id"] = jobId,
                    ["job_type"] = cachedJob.JobType,
                    ["method_name"] = cachedJob.MethodName,
                    ["scheduled_at"] = cachedJob.ScheduledAt,
                    ["status"] = cachedJob.Status,
                    ["queue"] = cachedJob.Queue,
                    ["delay_duration"] = cachedJob.DelayDuration?.TotalSeconds
                };

                if (cachedJob.CancelledAt.HasValue)
                {
                    status["cancelled_at"] = cachedJob.CancelledAt.Value;
                }

                if (cachedJob.CompletedAt.HasValue)
                {
                    status["completed_at"] = cachedJob.CompletedAt.Value;
                }

                return status;
            }

            return new Dictionary<string, object>
            {
                ["job_id"] = jobId,
                ["status"] = "unknown",
                ["note"] = "Job information not found in cache"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting job status: {JobId}", jobId);
            return new Dictionary<string, object>
            {
                ["error"] = ex.Message,
                ["status"] = "error",
                ["job_id"] = jobId
            };
        }
    }
}
