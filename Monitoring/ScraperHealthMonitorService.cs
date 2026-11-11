using Microsoft.EntityFrameworkCore;
using SailNexus.Data;

namespace SailNexus.Monitoring;

public class ScraperHealthMonitorService : BackgroundService
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<ScraperHealthMonitorService> _logger;
    private readonly TimeSpan _checkInterval = TimeSpan.FromMinutes(15); // Check every 15 minutes

    public ScraperHealthMonitorService(
        IServiceProvider serviceProvider,
        ILogger<ScraperHealthMonitorService> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        _logger.LogInformation("Scraper Health Monitor Service started");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await PerformHealthChecksAsync();
                await Task.Delay(_checkInterval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                // Service is stopping
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during health check cycle");
                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); // Wait 5 minutes before retry
            }
        }

        _logger.LogInformation("Scraper Health Monitor Service stopped");
    }

    private async Task PerformHealthChecksAsync()
    {
        using var scope = _serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var healthService = scope.ServiceProvider.GetRequiredService<IScraperHealthService>();

        try
        {
            // Get all active scrapers
            var activeScrapers = await context.ScraperConfigurations
                .Where(s => s.IsActive)
                .Select(s => s.Id)
                .ToListAsync();

            _logger.LogDebug("Performing health checks for {Count} active scrapers", activeScrapers.Count);

            // Process sequentially — healthService shares a scoped DbContext
            foreach (var scraperId in activeScrapers)
            {
                try
                {
                    await healthService.TriggerHealthCheckAsync(scraperId);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Health check failed for scraper {ScraperConfigurationId}", scraperId);
                }
            }

            // Attempt recovery for unhealthy scrapers
            await healthService.RecoverUnhealthyScrapersAsync();

            _logger.LogDebug("Health check cycle completed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during health check process");
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Scraper Health Monitor Service is stopping");
        await base.StopAsync(cancellationToken);
    }
}