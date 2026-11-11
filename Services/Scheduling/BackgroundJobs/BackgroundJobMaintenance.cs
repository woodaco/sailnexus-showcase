using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Jobs;
using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling.BackgroundJobs;

/// <summary>
/// Hangfire-backed implementation of <see cref="IBackgroundJobMaintenance"/>.
/// Owns retention cleanup, retry, and the batch boat-enrichment kickoff.
/// </summary>
public sealed class BackgroundJobMaintenance : IBackgroundJobMaintenance
{
    private const int EnrichmentBatchSize = 20;
    private const int EnrichmentDataQualityThresholdNumerator = 7;
    private const int EnrichmentStaleDays = 7;
    private const int EnrichmentDelayBetweenJobsSeconds = 30;
    private const int SecondsPerMinute = 60;

    private readonly ILogger<BackgroundJobMaintenance> _logger;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IServiceProvider _serviceProvider;
    private readonly BackgroundJobCacheStore _cache;

    public BackgroundJobMaintenance(
        ILogger<BackgroundJobMaintenance> logger,
        IBackgroundJobClient backgroundJobClient,
        IServiceProvider serviceProvider,
        IOptions<ScheduleBackgroundJobOptions> options,
        ICacheService cacheService)
    {
        _logger = logger;
        _backgroundJobClient = backgroundJobClient;
        _serviceProvider = serviceProvider;
        _cache = new BackgroundJobCacheStore(cacheService, logger, options.Value);
    }

    public Task<bool> RetryFailedJobAsync(string jobId)
    {
        try
        {
            _logger.LogDebug("Retrying failed job: {JobId}", jobId);

            if (string.IsNullOrWhiteSpace(jobId))
            {
                _logger.LogWarning("Job ID is null or empty");
                return Task.FromResult(false);
            }

            var success = _backgroundJobClient.Requeue(jobId);

            if (success)
            {
                _logger.LogInformation("Job requeued successfully: {JobId}", jobId);
                return Task.FromResult(true);
            }

            _logger.LogWarning("Failed to requeue job: {JobId}", jobId);
            return Task.FromResult(false);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrying failed job: {JobId}", jobId);
            return Task.FromResult(false);
        }
    }

    public async Task<int> CleanupOldJobsAsync(int retentionDays)
    {
        try
        {
            _logger.LogInformation("Cleaning up jobs older than {RetentionDays} days", retentionDays);

            var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
            var scheduledJobs = await _cache.GetScheduledJobsFromCacheAsync();

            var oldJobs = scheduledJobs.Where(j =>
                j.ScheduledAt <= cutoffDate &&
                Enum.TryParse<JobStatus>(j.Status, true, out var jobStatus) &&
                (jobStatus == JobStatus.Completed || jobStatus == JobStatus.Cancelled || jobStatus == JobStatus.Failed))
                .ToList();

            var cleanedCount = 0;

            foreach (var job in oldJobs)
            {
                try
                {
                    _backgroundJobClient.Delete(job.JobId);
                    await _cache.RemoveJobStatusAsync(job.JobId);
                    cleanedCount++;
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Failed to clean up job: {JobId}", job.JobId);
                }
            }

            var remainingJobs = scheduledJobs.Except(oldJobs).ToList();
            await _cache.UpdateScheduledJobsCacheAsync(remainingJobs);

            _logger.LogInformation("Cleaned up {CleanedCount} old jobs", cleanedCount);
            return cleanedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up old jobs");
            return 0;
        }
    }

    public async Task<int> EnrichPendingBoatsAsync()
    {
        _logger.LogInformation("Starting batch enrichment for pending boats");

        try
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();

            const decimal dataQualityThreshold = EnrichmentDataQualityThresholdNumerator / 10m;
            var staleCutoff = DateTime.UtcNow.AddDays(-EnrichmentStaleDays);
            var pendingBoats = await context.Boats
                .Where(b => b.DataQualityScore < dataQualityThreshold || !b.LengthOverall.HasValue || !b.Displacement.HasValue)
                .Where(b => b.LastEnriched == null || b.LastEnriched < staleCutoff)
                .OrderByDescending(b => b.CreatedDate)
                .Take(EnrichmentBatchSize)
                .Select(b => new { b.Id, b.Make, b.Model })
                .ToListAsync();

            if (pendingBoats.Count == 0)
            {
                _logger.LogInformation("No boats pending enrichment");
                return 0;
            }

            var enqueuedCount = 0;
            var delaySeconds = 0;

            foreach (var boat in pendingBoats)
            {
                try
                {
                    var boatId = boat.Id;
                    _backgroundJobClient.Schedule<AutoEnrichmentBackgroundJob>(
                        job => job.RunEnrichmentForBoatAsync(boatId, null!),
                        TimeSpan.FromSeconds(delaySeconds));
                    enqueuedCount++;
                    delaySeconds += EnrichmentDelayBetweenJobsSeconds;

                    _logger.LogDebug(
                        "Scheduled enrichment for boat {BoatId}: {Make} {Model} (delay: {Delay}s)",
                        boat.Id, boat.Make, boat.Model, delaySeconds - EnrichmentDelayBetweenJobsSeconds);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to schedule enrichment for boat {BoatId}", boat.Id);
                }
            }

            _logger.LogInformation(
                "Scheduled {Count} boats for enrichment over {TotalTime} minutes",
                enqueuedCount, ((double)delaySeconds / SecondsPerMinute).ToString("F1"));
            return enqueuedCount;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during batch enrichment");
            return 0;
        }
    }
}
