using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;

namespace SailNexus.Jobs;

/// <summary>
/// Recurring job that finds BoatImages that haven't been analyzed by AI yet
/// and enqueues BoatImageAnalysisJob for each boat.
/// </summary>
public class UnanalyzedBoatImageSweepJob
{
    private readonly SailboatNexusContext _context;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<UnanalyzedBoatImageSweepJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public UnanalyzedBoatImageSweepJob(
        SailboatNexusContext context,
        IBackgroundJobClient backgroundJobClient,
        ILogger<UnanalyzedBoatImageSweepJob> logger,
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
    public async Task SweepUnanalyzedBoatImagesAsync()
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(SweepUnanalyzedBoatImagesAsync));
            return;
        }

        _logger.LogInformation("Starting unanalyzed boat image sweep...");

        try
        {
            var boatIds = await _context.BoatImages
                .Where(bi => !bi.IsAnalyzed && bi.IsActive)
                .Select(bi => bi.BoatId)
                .Distinct()
                .Take(50)
                .ToListAsync();

            if (boatIds.Count == 0)
            {
                _logger.LogDebug("No unanalyzed boat images found.");
                return;
            }

            _logger.LogInformation("Found {Count} boats with unanalyzed images, enqueueing analysis jobs...",
                boatIds.Count);

            foreach (var boatId in boatIds)
            {
                _backgroundJobClient.Enqueue<BoatImageAnalysisJob>(
                    job => job.AnalyzeBoatImagesAsync(boatId));
            }

            _logger.LogInformation("Enqueued {Count} boat image analysis jobs from sweep.", boatIds.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during unanalyzed boat image sweep");
            throw;
        }
    }
}
