using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Run lifecycle controls: cancel + force-cancel (single + bulk), running
/// list, raw run update, heartbeat, latest-run lookup. Notifies the SignalR
/// hub. Carved from PythonScraperManager.Runs.cs (T-0688 sub-slice 3).
/// </summary>
public sealed class ScraperRunControlManager : IScraperRunControlManager
{
    private readonly IScraperRunRepository _runRepo;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<ScraperRunControlManager> _logger;

    public ScraperRunControlManager(
        IScraperRunRepository runRepo,
        IHubContext<ScraperHub> hubContext,
        ILogger<ScraperRunControlManager> logger)
    {
        _runRepo = runRepo ?? throw new ArgumentNullException(nameof(runRepo));
        _hubContext = hubContext ?? throw new ArgumentNullException(nameof(hubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<CancelRunResult> CancelScraperRunAsync(int runId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Cancel requested for run {RunId}", runId);

            var run = await _runRepo.GetByIdAsync(runId);
            if (run == null)
            {
                return new CancelRunResult
                {
                    Success = false,
                    RunId = runId,
                    Error = "Run not found"
                };
            }

            if (run.Status != ScraperRunStatus.Running)
            {
                return new CancelRunResult
                {
                    Success = false,
                    RunId = runId,
                    Status = run.Status.ToString(),
                    Error = "Run is not in a cancellable state"
                };
            }

            // Set to Cancelling - Python will pick this up on next status check
            run.Status = ScraperRunStatus.Cancelling;
            run.LastHeartbeat = DateTime.UtcNow;

            if (run.Errors == null)
                run.Errors = new List<string>();
            run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Cancellation requested by user");

            await _runRepo.UpdateAsync(run);

            // Notify frontend immediately via SignalR
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, new
            {
                runId,
                status = "Cancelling",
                message = "Cancellation requested - waiting for scraper to stop",
                timestamp = DateTime.UtcNow
            });

            _logger.LogInformation("Run {RunId} marked as Cancelling", runId);

            return new CancelRunResult
            {
                Success = true,
                RunId = runId,
                Status = "Cancelling",
                Message = "Cancellation initiated. Scraper will stop at next checkpoint."
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel run {RunId}", runId);
            return new CancelRunResult
            {
                Success = false,
                RunId = runId,
                Error = $"Failed to cancel run: {ex.Message}"
            };
        }
    }

    public async Task<CancelRunResult> ForceCancelScraperRunAsync(int runId, CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogWarning("FORCE CANCEL requested for run {RunId}", runId);

            var run = await _runRepo.GetByIdAsync(runId);
            if (run == null)
            {
                return new CancelRunResult
                {
                    Success = false,
                    RunId = runId,
                    Error = "Run not found"
                };
            }

            var previousStatus = run.Status.ToString();
            run.Status = ScraperRunStatus.Cancelled;
            run.EndTime = DateTime.UtcNow;
            run.LastHeartbeat = DateTime.UtcNow;

            if (run.Errors == null)
                run.Errors = new List<string>();
            run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Force cancelled by user (was: {previousStatus})");

            await _runRepo.UpdateAsync(run);

            // Notify frontend via SignalR
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, new
            {
                runId,
                status = "Cancelled",
                message = "Force cancelled by user",
                timestamp = DateTime.UtcNow
            });

            _logger.LogWarning("Run {RunId} force cancelled (was: {PreviousStatus})", runId, previousStatus);

            return new CancelRunResult
            {
                Success = true,
                RunId = runId,
                PreviousStatus = previousStatus,
                Status = "Cancelled",
                Message = "Run force cancelled successfully"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to force cancel run {RunId}", runId);
            return new CancelRunResult
            {
                Success = false,
                RunId = runId,
                Error = $"Failed to force cancel run: {ex.Message}"
            };
        }
    }

    public async Task<BulkCancelResult> CancelAllScraperRunsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogWarning("CANCEL ALL RUNS requested");

            var runningRuns = await _runRepo.GetRunningRunsAsync();
            var cancelledCount = 0;

            foreach (var run in runningRuns)
            {
                run.Status = ScraperRunStatus.Cancelling;
                run.LastHeartbeat = DateTime.UtcNow;

                if (run.Errors == null)
                    run.Errors = new List<string>();
                run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Bulk cancellation requested by user");

                await _runRepo.UpdateAsync(run);
                cancelledCount++;
            }

            // Notify frontend
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.BulkCancellation, new
            {
                cancelledCount,
                timestamp = DateTime.UtcNow,
                message = $"Cancellation initiated for {cancelledCount} runs"
            });

            _logger.LogWarning("Marked {Count} runs for cancellation", cancelledCount);

            return new BulkCancelResult
            {
                Success = true,
                CancelledCount = cancelledCount,
                Message = $"Cancellation initiated for {cancelledCount} runs"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cancel all runs");
            return new BulkCancelResult
            {
                Success = false,
                CancelledCount = 0,
                Error = $"Failed to cancel all runs: {ex.Message}"
            };
        }
    }

    public async Task<BulkCancelResult> ForceCancelAllScraperRunsAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogWarning("FORCE CANCEL ALL RUNS requested");

            var stuckRuns = (await _runRepo.GetRunningRunsAsync())
                .Where(r => r.Status == ScraperRunStatus.Running || r.Status == ScraperRunStatus.Cancelling)
                .ToList();

            var cancelledCount = 0;
            foreach (var run in stuckRuns)
            {
                var previousStatus = run.Status.ToString();
                run.Status = ScraperRunStatus.Cancelled;
                run.EndTime = DateTime.UtcNow;
                run.LastHeartbeat = DateTime.UtcNow;

                if (run.Errors == null)
                    run.Errors = new List<string>();
                run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Force cancelled by user (was: {previousStatus})");

                await _runRepo.UpdateAsync(run);
                cancelledCount++;
            }

            // Notify frontend
            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.BulkCancellation, new
            {
                cancelledCount,
                timestamp = DateTime.UtcNow,
                message = $"Force cancelled {cancelledCount} stuck runs"
            });

            _logger.LogWarning("Force cancelled {Count} stuck runs", cancelledCount);

            return new BulkCancelResult
            {
                Success = true,
                CancelledCount = cancelledCount,
                Message = $"Force cancelled {cancelledCount} stuck runs"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to force cancel all runs");
            return new BulkCancelResult
            {
                Success = false,
                CancelledCount = 0,
                Error = $"Failed to force cancel all runs: {ex.Message}"
            };
        }
    }

    public async Task<List<ScraperRun>> GetRunningRunsAsync(CancellationToken cancellationToken = default) => await _runRepo.GetRunningRunsAsync();

    public async Task<ScraperRun> UpdateScraperRunAsync(ScraperRun run, CancellationToken cancellationToken = default) => await _runRepo.UpdateAsync(run);

    public async Task UpdateHeartbeatAsync(int scraperId, DateTime timestamp, CancellationToken cancellationToken = default) => await _runRepo.UpdateHeartbeatAsync(scraperId, timestamp);

    public async Task<ScraperRun?> GetLatestRunForScraperAsync(int scraperId, CancellationToken cancellationToken = default) => await _runRepo.GetLatestRunForScraperAsync(scraperId);
}
