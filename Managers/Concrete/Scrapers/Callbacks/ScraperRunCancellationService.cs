using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scrapers;

namespace SailNexus.Managers.Concrete.Scrapers.Callbacks;

/// <summary>
/// Run-lifecycle cancellation operations: graceful / acknowledge / force,
/// per-run / per-config / bulk.
///
/// Carved out of the old <c>ScraperCallbackManager.Cancellation</c>
/// partial (T-0688 Wave E). SignalR broadcast bodies + payload shapes +
/// heartbeat-tracker untrack + ScraperRunStatus enum transitions
/// preserved byte-for-byte from the pre-split impl. Inbound HTTP handlers
/// in <see cref="SailNexus.Controllers.Scrapers.ScraperLifecycleController"/>
/// drive every method here; broadcasts originate from the controller's
/// scoped service (still routed through <see cref="IHubContext{ScraperHub}"/>),
/// which is consistent with the CLAUDE.md rule
/// "broadcasts originate inside stream consumers" — these are user-driven
/// command paths, not stream callbacks.
/// </summary>
public sealed class ScraperRunCancellationService : IScraperRunCancellationService
{
    private readonly IScraperRunRepository _runRepo;
    private readonly HeartbeatMonitorService _heartbeatMonitor;
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<ScraperRunCancellationService> _logger;

    public ScraperRunCancellationService(
        IScraperRunRepository runRepo,
        HeartbeatMonitorService heartbeatMonitor,
        IHubContext<ScraperHub> hubContext,
        ILogger<ScraperRunCancellationService> logger)
    {
        _runRepo = runRepo;
        _heartbeatMonitor = heartbeatMonitor;
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task<RunCancellationResult> CancelRunAsync(int runId)
    {
        _logger.LogInformation("Cancel requested for run {RunId}", runId);

        var run = await _runRepo.GetByIdAsync(runId);
        if (run == null)
        {
            return new RunCancellationResult
            {
                Success = false,
                RunId = runId,
                NotFound = true,
                Error = "Run not found"
            };
        }

        if (run.Status != ScraperRunStatus.Running)
        {
            return new RunCancellationResult
            {
                Success = false,
                RunId = runId,
                InvalidState = true,
                CurrentStatus = run.Status.ToString(),
                Error = "Run is not in a cancellable state"
            };
        }

        run.Status = ScraperRunStatus.Cancelling;
        run.LastHeartbeat = DateTime.UtcNow;

        run.Errors ??= new List<string>();
        run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Cancellation requested by user");

        await _runRepo.UpdateAsync(run);

        var cancelPayload = new
        {
            runId,
            status = "Cancelling",
            message = "Cancellation requested - waiting for scraper to stop",
            timestamp = DateTime.UtcNow
        };

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, cancelPayload);

        // Also send to run-specific group for targeted updates
        if (runId > 0)
        {
            await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, cancelPayload);
        }

        _logger.LogInformation("Run {RunId} marked as Cancelling", runId);

        return new RunCancellationResult
        {
            Success = true,
            RunId = runId,
            Status = "Cancelling",
            Message = "Cancellation initiated. Scraper will stop at next checkpoint."
        };
    }

    public async Task<ShouldContinueResult> ShouldContinueRunAsync(int runId)
    {
        var run = await _runRepo.GetByIdAsync(runId);
        if (run == null)
        {
            return new ShouldContinueResult
            {
                ShouldContinue = false,
                Reason = "run_not_found",
                RunId = runId
            };
        }

        run.LastHeartbeat = DateTime.UtcNow;
        await _runRepo.UpdateAsync(run);

        var shouldContinue = run.Status == ScraperRunStatus.Running;
        var reason = run.Status switch
        {
            ScraperRunStatus.Running => "running",
            ScraperRunStatus.Cancelling => "cancellation_requested",
            ScraperRunStatus.Cancelled => "already_cancelled",
            ScraperRunStatus.Completed or ScraperRunStatus.Success => "already_completed",
            ScraperRunStatus.Failed => "already_failed",
            _ => "unknown_status"
        };

        _logger.LogDebug("Status check for run {RunId}: shouldContinue={ShouldContinue}, reason={Reason}",
            runId, shouldContinue, reason);

        return new ShouldContinueResult
        {
            ShouldContinue = shouldContinue,
            Reason = reason,
            RunId = runId,
            Status = run.Status.ToString(),
            LastHeartbeat = run.LastHeartbeat
        };
    }

    public async Task<RunCancellationResult> AcknowledgeCancellationAsync(int runId)
    {
        _logger.LogInformation("Cancellation acknowledged by Python for run {RunId}", runId);

        var run = await _runRepo.GetByIdAsync(runId);
        if (run == null)
        {
            return new RunCancellationResult
            {
                Success = false,
                RunId = runId,
                NotFound = true,
                Error = "Run not found"
            };
        }

        run.Status = ScraperRunStatus.Cancelled;
        run.EndTime = DateTime.UtcNow;
        run.LastHeartbeat = DateTime.UtcNow;

        run.Errors ??= new List<string>();
        run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Scraper stopped gracefully after cancellation request");

        await _runRepo.UpdateAsync(run);

        var ackPayload = new
        {
            runId,
            status = "Cancelled",
            message = "Scraper stopped successfully",
            timestamp = DateTime.UtcNow
        };

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, ackPayload);

        // Also send to run-specific group for targeted updates
        if (runId > 0)
        {
            await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, ackPayload);
        }

        _heartbeatMonitor.UntrackRun(runId);
        _logger.LogInformation("Run {RunId} fully cancelled", runId);

        return new RunCancellationResult
        {
            Success = true,
            RunId = runId,
            Status = "Cancelled"
        };
    }

    public async Task<BulkCancellationResult> CancelRunsByScraperConfigAsync(int scraperConfigId)
    {
        _logger.LogInformation("Cancel requested for scraper config {ScraperConfigId}", scraperConfigId);

        var runningRuns = await _runRepo.GetRunningRunsAsync();
        var scraperRuns = runningRuns.Where(r => r.ScraperConfigurationId == scraperConfigId).ToList();

        if (!scraperRuns.Any())
        {
            return new BulkCancellationResult
            {
                Success = true,
                CancelledCount = 0,
                ScraperConfigurationId = scraperConfigId,
                Message = "No running runs found for this scraper"
            };
        }

        var cancelledCount = 0;
        foreach (var run in scraperRuns)
        {
            run.Status = ScraperRunStatus.Cancelling;
            run.LastHeartbeat = DateTime.UtcNow;

            run.Errors ??= new List<string>();
            run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Cancellation requested by user");

            await _runRepo.UpdateAsync(run);
            cancelledCount++;

            var configCancelPayload = new
            {
                runId = run.Id,
                scraperConfigurationId = scraperConfigId,
                status = "Cancelling",
                message = "Cancellation requested - waiting for scraper to stop",
                timestamp = DateTime.UtcNow
            };

            await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, configCancelPayload);

            // Also send to run-specific group for targeted updates
            if (run.Id > 0)
            {
                await _hubContext.Clients.Group($"ScraperRun_{run.Id}").SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, configCancelPayload);
            }
        }

        _logger.LogInformation("Marked {Count} runs for cancellation for scraper {ScraperConfigId}", cancelledCount, scraperConfigId);

        return new BulkCancellationResult
        {
            Success = true,
            CancelledCount = cancelledCount,
            ScraperConfigurationId = scraperConfigId,
            Message = $"Cancellation initiated for {cancelledCount} run(s)"
        };
    }

    public async Task<BulkCancellationResult> CancelAllRunsAsync()
    {
        _logger.LogWarning("CANCEL ALL RUNS requested");

        var runningRuns = await _runRepo.GetRunningRunsAsync();
        var cancelledCount = 0;

        foreach (var run in runningRuns)
        {
            run.Status = ScraperRunStatus.Cancelling;
            run.LastHeartbeat = DateTime.UtcNow;

            run.Errors ??= new List<string>();
            run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Bulk cancellation requested");

            await _runRepo.UpdateAsync(run);
            cancelledCount++;
        }

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.BulkCancellation, new
        {
            cancelledCount,
            timestamp = DateTime.UtcNow,
            message = $"Cancellation initiated for {cancelledCount} runs"
        });

        _logger.LogWarning("Marked {Count} runs for cancellation", cancelledCount);

        return new BulkCancellationResult
        {
            Success = true,
            CancelledCount = cancelledCount,
            Message = $"Cancellation initiated for {cancelledCount} runs"
        };
    }

    public async Task<RunCancellationResult> ForceCancelRunAsync(int runId)
    {
        _logger.LogWarning("FORCE CANCEL requested for run {RunId}", runId);

        var run = await _runRepo.GetByIdAsync(runId);
        if (run == null)
        {
            return new RunCancellationResult
            {
                Success = false,
                RunId = runId,
                NotFound = true,
                Error = "Run not found"
            };
        }

        var previousStatus = run.Status.ToString();
        run.Status = ScraperRunStatus.Cancelled;
        run.EndTime = DateTime.UtcNow;
        run.LastHeartbeat = DateTime.UtcNow;

        run.Errors ??= new List<string>();
        run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Force cancelled by admin (was: {previousStatus})");

        await _runRepo.UpdateAsync(run);

        var forceCancelPayload = new
        {
            runId,
            status = "Cancelled",
            message = "Force cancelled by admin",
            timestamp = DateTime.UtcNow
        };

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, forceCancelPayload);

        // Also send to run-specific group for targeted updates
        if (runId > 0)
        {
            await _hubContext.Clients.Group($"ScraperRun_{runId}").SendAsync(SignalRMethods.Scraper.ScrapingStatusUpdate, forceCancelPayload);
        }

        _heartbeatMonitor.UntrackRun(runId);
        _logger.LogWarning("Run {RunId} force cancelled (was: {PreviousStatus})", runId, previousStatus);

        return new RunCancellationResult
        {
            Success = true,
            RunId = runId,
            PreviousStatus = previousStatus,
            Status = "Cancelled",
            Message = "Run force cancelled successfully"
        };
    }

    public async Task<BulkCancellationResult> ForceCancelAllRunsAsync()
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

            run.Errors ??= new List<string>();
            run.Errors.Add($"[{DateTime.UtcNow:yyyy-MM-dd HH:mm:ss}] Force cancelled by admin (was: {previousStatus})");

            await _runRepo.UpdateAsync(run);
            _heartbeatMonitor.UntrackRun(run.Id);
            cancelledCount++;
        }

        await _hubContext.Clients.All.SendAsync(SignalRMethods.Scraper.BulkCancellation, new
        {
            cancelledCount,
            timestamp = DateTime.UtcNow,
            message = $"Force cancelled {cancelledCount} stuck runs"
        });

        _logger.LogWarning("Force cancelled {Count} stuck runs", cancelledCount);

        return new BulkCancellationResult
        {
            Success = true,
            CancelledCount = cancelledCount,
            Message = $"Force cancelled {cancelledCount} stuck runs"
        };
    }
}
