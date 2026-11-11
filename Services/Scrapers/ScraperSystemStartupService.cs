using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Scrapers;

/// <summary>
/// Hosted service that initializes the scraper system on startup.
/// Handles recovery of running runs from database and marks truly stale runs as failed.
/// </summary>
public class ScraperSystemStartupService : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ScraperSystemStartupService> _logger;
    private readonly IConfiguration _configuration;
    private readonly IHubContext<ScraperHub> _hubContext;

    // Threshold for considering a run stale on startup (reduced from 2 hours to 5 minutes)
    // Since app restart means Python service is gone, no recovery is possible
    private static readonly TimeSpan StartupStaleThreshold = TimeSpan.FromMinutes(5);

    public ScraperSystemStartupService(
        IServiceScopeFactory scopeFactory,
        ILogger<ScraperSystemStartupService> logger,
        IConfiguration configuration,
        IHubContext<ScraperHub> hubContext)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _configuration = configuration;
        _hubContext = hubContext;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("🚀 ScraperSystemStartupService: Initializing scraper system...");

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var runRepo = scope.ServiceProvider.GetRequiredService<IScraperRunRepository>();

            var runningRuns = await runRepo.GetRunningRunsAsync();

            if (!runningRuns.Any())
            {
                _logger.LogInformation("✅ No running scraper runs found in database - clean slate");
                return;
            }

            _logger.LogWarning("⚠️ Found {Count} scraper runs with 'Running' status from previous session",
                runningRuns.Count);

            var recoveredCount = 0;
            var markedFailedCount = 0;

            foreach (var run in runningRuns)
            {
                var runAge = DateTime.UtcNow - run.StartTime;
                var timeSinceLastHeartbeat = run.LastHeartbeat.HasValue
                    ? DateTime.UtcNow - run.LastHeartbeat.Value
                    : runAge; // If no heartbeat, use age

                _logger.LogInformation("  Run {RunId}: Started {StartTime}, Age={AgeHours:F1}h, LastHeartbeat={LastHeartbeat}",
                    run.Id,
                    run.StartTime,
                    runAge.TotalHours,
                    run.LastHeartbeat?.ToString("HH:mm:ss") ?? "never");

                // If run is older than threshold without recent heartbeat, mark as failed
                if (timeSinceLastHeartbeat > StartupStaleThreshold)
                {
                    run.Status = ScraperRunStatus.Failed;
                    run.EndTime = DateTime.UtcNow;
                    run.ErrorMessage = $"Marked as failed during system startup - no heartbeat for {timeSinceLastHeartbeat.TotalHours:F1} hours";

                    if (run.Errors == null)
                        run.Errors = new List<string>();
                    run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] System startup cleanup: Run was stale (no heartbeat for {timeSinceLastHeartbeat.TotalHours:F1}h)");

                    // Don't use UpdateAsync() - entities are already tracked from GetRunningRunsAsync()
                    // Just save changes to avoid entity tracking conflicts with navigation properties
                    await runRepo.SaveChangesAsync();
                    markedFailedCount++;

                    _logger.LogWarning("  ❌ Marked run {RunId} as FAILED (stale - {Hours:F1}h without heartbeat)",
                        run.Id, timeSinceLastHeartbeat.TotalHours);
                }
                else
                {
                    // Run is recent enough, might still be valid
                    // Leave it as Running - the polling mechanism will handle cleanup if needed
                    recoveredCount++;
                    _logger.LogInformation("  ⏳ Run {RunId} is recent enough, leaving as Running for potential recovery",
                        run.Id);
                }
            }

            _logger.LogInformation("📊 Startup cleanup complete: {Recovered} runs left as Running, {MarkedFailed} runs marked as Failed",
                recoveredCount, markedFailedCount);

            // Broadcast refresh signal to all connected clients if we cleaned up any runs
            if (markedFailedCount > 0)
            {
                try
                {
                    await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.RefreshScraperStatus, cancellationToken);
                    _logger.LogInformation("📡 Broadcast RefreshScraperStatus to connected clients");
                }
                catch (Exception hubEx)
                {
                    _logger.LogWarning(hubEx, "Failed to broadcast refresh signal - clients may have stale data");
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error during scraper system startup initialization");
            // Don't throw - we don't want to prevent the application from starting
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogWarning("🛑 ScraperSystemStartupService: Graceful shutdown initiated - cancelling all running scrapers...");

        try
        {
            using var scope = _scopeFactory.CreateScope();
            var runRepo = scope.ServiceProvider.GetRequiredService<IScraperRunRepository>();

            var runningRuns = await runRepo.GetRunningRunsAsync();

            if (!runningRuns.Any())
            {
                _logger.LogInformation("✅ No running scraper runs to cancel");
                return;
            }

            _logger.LogWarning("⚠️ Cancelling {Count} running scraper runs due to application shutdown", runningRuns.Count);

            var cancelledCount = 0;
            foreach (var run in runningRuns)
            {
                try
                {
                    // Mark as Cancelled directly since app shutdown means Python service is also stopping
                    // No point leaving as "Cancelling" - there's nothing to pick it up
                    run.Status = ScraperRunStatus.Cancelled;
                    run.EndTime = DateTime.UtcNow;
                    run.LastHeartbeat = DateTime.UtcNow;

                    if (run.Errors == null)
                        run.Errors = new List<string>();
                    run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Application shutdown - run cancelled");

                    // Don't use UpdateAsync() - entities are already tracked from GetRunningRunsAsync()
                    // Just save changes to avoid entity tracking conflicts with navigation properties
                    await runRepo.SaveChangesAsync();
                    cancelledCount++;

                    _logger.LogInformation("  🛑 Run {RunId} marked as Cancelled", run.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to cancel run {RunId} during shutdown", run.Id);
                }
            }

            _logger.LogInformation("📊 Graceful shutdown: {CancelledCount}/{TotalCount} runs marked for cancellation",
                cancelledCount, runningRuns.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ Error during graceful shutdown - runs may be left in Running state");
            // Don't throw - we don't want to prevent shutdown
        }
    }
}
