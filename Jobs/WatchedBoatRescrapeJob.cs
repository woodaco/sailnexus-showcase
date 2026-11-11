using Hangfire;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;

namespace SailNexus.Jobs;

public class WatchedBoatRescrapeJob
{
    private readonly IWatchedBoatRescrapeManager _rescrapeManager;
    private readonly ILogger<WatchedBoatRescrapeJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public WatchedBoatRescrapeJob(
        IWatchedBoatRescrapeManager rescrapeManager,
        ILogger<WatchedBoatRescrapeJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _rescrapeManager = rescrapeManager;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    [DisableConcurrentExecution(timeoutInSeconds: 1500)]
    [AutomaticRetry(Attempts = 1)]
    [Queue("monitoring")]
    public async Task ExecuteAsync(CancellationToken cancellationToken)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(ExecuteAsync));
            return;
        }

        _logger.LogInformation("Starting watched boat rescrape job");

        try
        {
            var result = await _rescrapeManager.ProcessWatchedBoatsAsync(cancellationToken);

            _logger.LogInformation(
                "Watched boat rescrape job complete: {Total} watched, {Due} due, {Dispatched} dispatched, {Errors} errors",
                result.TotalWatchedListings,
                result.DueForRescrape,
                result.DispatchedCount,
                result.ErrorCount);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Watched boat rescrape job was cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during watched boat rescrape job");
            throw; // Re-throw for Hangfire retry
        }
    }
}
