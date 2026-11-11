using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;

namespace SailNexus.Jobs;

/// <summary>
/// Recurring job that finds <see cref="Models.Listings.ListingImage"/>
/// rows that haven't been analyzed by AI yet and enqueues
/// <see cref="ImageAnalysisJob"/> for each parent listing. Mirrors
/// <see cref="UnanalyzedBoatImageSweepJob"/> for the BoatImage table, but
/// scoped to per-listing images (W6-10).
/// </summary>
public class UnanalyzedListingImageSweepJob
{
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<UnanalyzedListingImageSweepJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public UnanalyzedListingImageSweepJob(
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        ILogger<UnanalyzedListingImageSweepJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 900)]
    [AutomaticRetry(Attempts = 3)]
    [Queue("analysis")]
    public async Task SweepUnanalyzedListingImagesAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(SweepUnanalyzedListingImagesAsync));
            return;
        }

        _logger.LogInformation("Starting unanalyzed listing image sweep...");

        try
        {
            var listingIds = await _context.ListingImages
                .Where(li => !li.IsAnalyzed && li.IsActive)
                .Select(li => li.BoatListingId)
                .Distinct()
                .Take(50)
                .ToListAsync();

            if (listingIds.Count == 0)
            {
                _logger.LogDebug("No unanalyzed listing images found.");
                return;
            }

            _logger.LogInformation("Found {Count} listings with unanalyzed images, enqueueing analysis jobs...",
                listingIds.Count);

            foreach (var listingId in listingIds)
            {
                _backgroundJobClient.Enqueue<ImageAnalysisJob>(
                    job => job.AnalyzeListingImagesAsync(listingId));
            }

            _logger.LogInformation("Enqueued {Count} listing image analysis jobs from sweep.", listingIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during unanalyzed listing image sweep");
            throw;
        }
    }
}
