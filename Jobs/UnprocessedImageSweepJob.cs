using Hangfire;
using Hangfire.Common;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;

namespace SailNexus.Jobs;

/// <summary>
/// Recurring job that finds ListingImages that haven't been downloaded yet
/// (IsStored=false, no permanent error) and enqueues processing jobs for them.
/// This ensures images that failed transiently or were missed during seeding
/// eventually get downloaded and stored locally.
/// </summary>
public class UnprocessedImageSweepJob
{
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<UnprocessedImageSweepJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public UnprocessedImageSweepJob(
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        ILogger<UnprocessedImageSweepJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    /// <summary>
    /// Sweep for listings with unprocessed images and enqueue download jobs.
    /// Skips images that have a permanent StorageError to avoid retrying known-bad URLs
    /// unless they haven't been attempted in over 1 day (the improved Tier 3 Python
    /// fallback gives transient failures a much higher chance of succeeding on retry).
    /// </summary>
    [DisableConcurrentExecution(timeoutInSeconds: 600)]
    [Queue("images")]
    public async Task SweepUnprocessedImagesAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(SweepUnprocessedImagesAsync));
            return;
        }

        _logger.LogInformation("Starting unprocessed image sweep...");

        try
        {
            var retryThreshold = DateTime.UtcNow.AddDays(-1);

            // Find listing IDs that have at least one unprocessed image
            // Include images with no error (never attempted) OR old errors (retry after cooldown)
            var listingIds = await _context.ListingImages
                .Where(li => !li.IsStored
                    && !string.IsNullOrEmpty(li.Url)
                    && li.IsActive
                    && (li.StorageError == null || li.LastUpdatedDate < retryThreshold))
                .Select(li => li.BoatListingId)
                .Distinct()
                .OrderBy(id => id)
                .Take(100) // Process in batches to avoid overwhelming the queue
                .ToListAsync();

            if (listingIds.Count == 0)
            {
                _logger.LogDebug("No unprocessed images found.");
                return;
            }

            // Filter out listings that already have a ListingImageProcessingJob
            // in flight (enqueued, processing, or scheduled for retry). Without
            // this, a startup-time seeder enqueue + this sweep's 30-min-later
            // catch-up both hit the same listing, racing on SaveChangesAsync.
            var inFlight = CollectInFlightListingIds();
            if (inFlight.Count > 0)
            {
                var before = listingIds.Count;
                listingIds = listingIds.Where(id => !inFlight.Contains(id)).ToList();
                if (listingIds.Count < before)
                {
                    _logger.LogInformation(
                        "Skipped {Skipped} listings already in-flight (remaining: {Remaining})",
                        before - listingIds.Count, listingIds.Count);
                }
                if (listingIds.Count == 0)
                {
                    return;
                }
            }

            _logger.LogInformation("Found {Count} listings with unprocessed images, enqueueing download jobs...",
                listingIds.Count);

            // Clear old errors for images being retried so the job will attempt them again
            var staleErrorImages = await _context.ListingImages
                .Where(li => !li.IsStored
                    && li.StorageError != null
                    && li.LastUpdatedDate < retryThreshold
                    && listingIds.Contains(li.BoatListingId))
                .ToListAsync();

            foreach (var image in staleErrorImages)
            {
                image.StorageError = null;
            }

            if (staleErrorImages.Count > 0)
            {
                await _context.SaveChangesAsync();
                _logger.LogInformation("Cleared {Count} stale error records for retry.", staleErrorImages.Count);
            }

            foreach (var listingId in listingIds)
            {
                _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
                    job => job.ProcessListingImagesAsync(listingId));
            }

            _logger.LogInformation("Enqueued {Count} image processing jobs from sweep.", listingIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during unprocessed image sweep");
            throw;
        }
    }

    /// <summary>
    /// Inspect Hangfire's monitoring API for ListingImageProcessingJob
    /// invocations already enqueued, processing, or scheduled-for-retry,
    /// and return the set of listing IDs to skip. Capped at
    /// <see cref="MonitorPageCap"/> per queue state to bound cost at scale.
    /// </summary>
    private static HashSet<int> CollectInFlightListingIds()
    {
        const int MonitorPageCap = 2000;
        var inFlight = new HashSet<int>();
        var monitor = JobStorage.Current.GetMonitoringApi();
        var targetMethod = nameof(ListingImageProcessingJob.ProcessListingImagesAsync);

        void Collect(Job? job)
        {
            if (job is null) return;
            if (job.Method.Name != targetMethod) return;
            if (job.Method.DeclaringType != typeof(ListingImageProcessingJob)) return;
            if (job.Args.Count > 0 && job.Args[0] is int id)
                inFlight.Add(id);
        }

        foreach (var entry in monitor.EnqueuedJobs("images", 0, MonitorPageCap))
            Collect(entry.Value.Job);

        foreach (var entry in monitor.ProcessingJobs(0, MonitorPageCap))
            Collect(entry.Value.Job);

        foreach (var entry in monitor.ScheduledJobs(0, MonitorPageCap))
            Collect(entry.Value.Job);

        return inFlight;
    }
}
