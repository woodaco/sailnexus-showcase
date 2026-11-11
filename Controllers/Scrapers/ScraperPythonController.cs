using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.DTOs.Analytics;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using SailNexus.Services.Scrapers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Pass-through endpoints to the Python scraper microservice: capabilities,
/// configuration templates, validation, health, worker (Crawl4AI session)
/// management, and Python-side log retrieval / export.
///
/// S15 / FIND-001: every action here is operator-only. The class-level role gate
/// is the authorization boundary; a bare [Authorize] let any signed-in user edit,
/// delete or halt the ingestion pipeline. Python-service callers authenticate with
/// the API-key scheme, whose principal carries the Admin role.
/// </summary>
[ApiController]
[Route("api/scrapers")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[EnableRateLimiting("ScraperPolicy")]
public class ScraperPythonController : ControllerBase
{
    private readonly IScraperHealthQueryManager _healthQuery;
    private readonly IScraperAdminManager _adminManager;
    private readonly IPythonScraperOpsService _pythonOps;
    private readonly IPythonScraperCrawl4AiSessionService _pythonSessions;
    private readonly ILogger<ScraperPythonController> _logger;

    public ScraperPythonController(
        IScraperHealthQueryManager healthQuery,
        IScraperAdminManager adminManager,
        IPythonScraperOpsService pythonOps,
        IPythonScraperCrawl4AiSessionService pythonSessions,
        ILogger<ScraperPythonController> logger)
    {
        _healthQuery = healthQuery ?? throw new ArgumentNullException(nameof(healthQuery));
        _adminManager = adminManager ?? throw new ArgumentNullException(nameof(adminManager));
        _pythonOps = pythonOps ?? throw new ArgumentNullException(nameof(pythonOps));
        _pythonSessions = pythonSessions ?? throw new ArgumentNullException(nameof(pythonSessions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("python-validate")]
    public async Task<ActionResult<ApiResponse<object>>> ValidatePythonConfiguration([FromBody] object configData, CancellationToken ct = default)
    {
        try
        {
            var result = await _pythonOps.ValidateExtractionSchemaAsync(
                new Dictionary<string, object> { ["schema"] = configData }, "JSON", ct);
            return Ok(ApiResponse<object>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating Python configuration");
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to validate configuration"));
        }
    }

    [HttpGet("python-health")]
    public async Task<ActionResult<SystemMonitoringDto>> GetPythonScraperHealth(CancellationToken ct = default)
    {
        try
        {
            var health = await _healthQuery.GetPythonScraperHealthAsync(ct);
            return Ok(health);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Python scraper service health");
            return StatusCode(503, new SystemMonitoringDto
            {
                OverallStatus = "error",
                Service = "sailboat_nexus",
                Version = "2.0.0",
                Timestamp = DateTime.UtcNow.ToString("o"),
            });
        }
    }

    [HttpGet("python-workers")]
    public async Task<IActionResult> GetPythonWorkers(CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);

            var workers = sessions?.Select(session => new
            {
                worker_id = session.TryGetValue("session_id", out var sessionId) ? sessionId.ToString() : ((int)(DateTimeOffset.UtcNow.ToUnixTimeSeconds() % int.MaxValue)).ToString(),
                scraper_id = session.TryGetValue("scraper_id", out var scraperId) ? scraperId : 0,
                status = session.TryGetValue("status", out var status) ? status.ToString() : "unknown",
                created_at = session.TryGetValue("started_at", out var startedAt) ? startedAt : DateTime.UtcNow,
                last_used = session.TryGetValue("started_at", out var lastUsed) ? lastUsed : DateTime.UtcNow,
                total_requests = session.TryGetValue("completed", out var completed) ? completed : 0,
                successful_requests = session.TryGetValue("completed", out var success) ? success : 0,
                failed_requests = 0,
                current_url = session.TryGetValue("url", out var url) ? url.ToString() : "",
                session_type = "crawl4ai",
            }).Cast<object>().ToList() ?? new List<object>();

            return Ok(ApiResponse<WorkersResponse>.Ok(new WorkersResponse(workers)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Crawl4AI sessions");
            return StatusCode(500, new { error = "Failed to retrieve worker sessions" });
        }
    }

    [HttpPost("python-workers/{scraperId}/start")]
    public async Task<IActionResult> StartPythonWorker(int scraperId, [FromBody] StartWorkerRequest request, CancellationToken ct = default)
    {
        var result = await _adminManager.StartScraperAdminAsync(scraperId, ct);

        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(new { success = false, error = result.Error });
            }
            return StatusCode(500, new { success = false, error = result.Error });
        }

        return Ok(new
        {
            success = true,
            message = result.Message,
            session_id = result.SessionId,
            worker_id = result.SessionId,
            scraper_id = result.ScraperId,
        });
    }

    [HttpPost("python-workers/{scraperId}/stop")]
    public async Task<IActionResult> StopPythonWorker(int scraperId, CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);
            var scraperSessions = sessions?.Where(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                Convert.ToInt32(sId) == scraperId).ToList() ?? new List<Dictionary<string, object>>();

            if (scraperSessions.Count == 0)
            {
                return Ok(ApiResponse<SuccessMessageResponse>.Ok(new SuccessMessageResponse($"No active sessions found for scraper {scraperId}")));
            }

            var stoppedSessions = 0;
            var totalSessions = scraperSessions.Count;

            foreach (var session in scraperSessions)
            {
                if (session.TryGetValue("session_id", out var sessionId) && sessionId != null)
                {
                    var stopped = await _pythonSessions.StopCrawl4AiSessionAsync(sessionId?.ToString() ?? "", ct);
                    if (stopped) stoppedSessions++;
                }
            }

            return stoppedSessions == totalSessions
                ? Ok(new { success = true, message = $"All {stoppedSessions} sessions for scraper {scraperId} stopped successfully" })
                : Ok(new { success = true, message = $"Stopped {stoppedSessions} of {totalSessions} sessions for scraper {scraperId}" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping Crawl4AI sessions for scraper {ScraperConfigurationId}", scraperId);
            return StatusCode(500, new { success = false, error = "Failed to stop worker sessions" });
        }
    }

    [HttpGet("python-workers/{scraperId}/status")]
    public async Task<IActionResult> GetPythonWorkerStatus(int scraperId, CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);
            var scraperSessions = sessions?.Where(s =>
                s.TryGetValue("scraper_id", out var sId) &&
                Convert.ToInt32(sId) == scraperId).ToList() ?? new List<Dictionary<string, object>>();

            if (scraperSessions.Count == 0)
            {
                return Ok(new
                {
                    worker_id = scraperId,
                    status = "not_found",
                    message = $"No active sessions found for scraper {scraperId}",
                    is_running = false,
                    session_count = 0,
                    sessions = new List<object>(),
                });
            }

            var activeSessions = scraperSessions.Count(s =>
                s.TryGetValue("status", out var status) &&
                (string.Equals(status?.ToString(), "scraping", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(status?.ToString(), "processing", StringComparison.OrdinalIgnoreCase)));

            var completedSessions = scraperSessions.Count(s =>
                s.TryGetValue("status", out var status) &&
                Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                parsed == ScraperRunStatus.Completed);

            var failedSessions = scraperSessions.Count(s =>
                s.TryGetValue("status", out var status) &&
                Enum.TryParse<ScraperRunStatus>(status?.ToString(), true, out var parsed) &&
                parsed == ScraperRunStatus.Failed);

            var isRunning = activeSessions > 0;
            var overallStatus = isRunning ? "running" : (failedSessions > 0 ? "failed" : "idle");

            return Ok(new
            {
                worker_id = scraperId,
                status = overallStatus,
                is_running = isRunning,
                session_count = scraperSessions.Count,
                active_sessions = activeSessions,
                completed_sessions = completedSessions,
                failed_sessions = failedSessions,
                sessions = scraperSessions.Select(s => new
                {
                    session_id = s.TryGetValue("session_id", out var sessionId) ? sessionId.ToString() : "",
                    status = s.TryGetValue("status", out var status) ? status.ToString() : "unknown",
                    started_at = s.TryGetValue("started_at", out var startedAt) ? startedAt : null,
                    url = s.TryGetValue("url", out var url) ? url.ToString() : "",
                }),
            });
        }
        catch (Exception ex)
        {
            var traceId = HttpContext.TraceIdentifier;
            _logger.LogError(ex, "Error getting Crawl4AI session status for scraper {ScraperConfigurationId}. TraceId: {TraceId}", scraperId, traceId);
            return Problem(
                title: "Failed to retrieve worker session status",
                detail: "An unexpected error occurred while retrieving worker session status.",
                statusCode: 500,
                extensions: new Dictionary<string, object?>
                {
                    ["traceId"] = traceId,
                    ["worker_id"] = scraperId,
                    ["status"] = "error",
                    ["is_running"] = false,
                });
        }
    }

    [HttpGet("python-logs")]
    public async Task<IActionResult> GetPythonServiceLogs(
        [FromQuery] string? level = null,
        [FromQuery] string? logger = null,
        [FromQuery] string? runId = null,
        [FromQuery] string? workerId = null,
        [FromQuery] string? timeRange = null,
        [FromQuery] string? search = null,
        [FromQuery] int maxEntries = 1000,
        CancellationToken ct = default)
    {
        try
        {
            var logs = await _pythonOps.GetServiceLogsAsync(
                level, logger, runId, workerId, timeRange, search, maxEntries, ct);
            return Ok(new
            {
                success = true,
                data = logs,
                count = logs.Count(),
                parameters = new { level, logger, runId, workerId, timeRange, search, maxEntries },
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Python service logs");
            return StatusCode(500, new { error = "Failed to retrieve service logs" });
        }
    }

    [HttpGet("python-logs/export")]
    public async Task<IActionResult> ExportPythonServiceLogs(
        [FromQuery] string? level = null,
        [FromQuery] string? logger = null,
        [FromQuery] string? runId = null,
        [FromQuery] string? workerId = null,
        [FromQuery] string? timeRange = null,
        [FromQuery] string? search = null,
        [FromQuery] ExportFormat format = ExportFormat.Json,
        CancellationToken ct = default)
    {
        try
        {
            var exportData = await _pythonOps.ExportServiceLogsAsync(
                level, logger, runId, workerId, timeRange, search, format, ct);
            var contentType = format == ExportFormat.Json ? "application/json" : "text/plain";
            var extension = format.ToString().ToLowerInvariant();
            return File(exportData, contentType, $"python_service_logs_{DateTime.UtcNow:yyyyMMdd_HHmmss}.{extension}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting Python service logs");
            return StatusCode(500, new { error = "Failed to export service logs" });
        }
    }

    [HttpPost("python-workers/stop-all")]
    public async Task<IActionResult> StopAllPythonWorkers(CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);
            if (sessions == null || !sessions.Any())
            {
                return Ok(ApiResponse<SuccessMessageResponse>.Ok(new SuccessMessageResponse("No active sessions to stop")));
            }

            var stoppedSessions = 0;
            var totalSessions = sessions.Count;

            foreach (var session in sessions)
            {
                if (session.TryGetValue("session_id", out var sessionId) && sessionId != null)
                {
                    var stopped = await _pythonSessions.StopCrawl4AiSessionAsync(sessionId?.ToString() ?? "", ct);
                    if (stopped) stoppedSessions++;
                }
            }

            return stoppedSessions == totalSessions
                ? Ok(new { success = true, message = $"All {stoppedSessions} sessions stopped successfully" })
                : Ok(new { success = true, message = $"Stopped {stoppedSessions} of {totalSessions} sessions" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping all Crawl4AI sessions");
            return StatusCode(500, new { success = false, error = "Failed to stop all worker sessions" });
        }
    }

    // Crawl4AI has no pause primitive; endpoint kept for frontend parity and returns not-supported.
    [HttpPost("python-workers/pause-all")]
    public async Task<IActionResult> PauseAllPythonWorkers(CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);
            var activeCount = sessions?.Count ?? 0;
            return Ok(new
            {
                success = false,
                message = $"Pause operation not supported by Crawl4AI. Found {activeCount} active sessions. Use stop instead.",
                supported = false,
                alternative = "Use /python-workers/stop-all to stop all sessions",
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking Crawl4AI sessions for pause operation");
            return StatusCode(500, new { success = false, error = "Failed to check worker sessions" });
        }
    }

    // Crawl4AI has no resume primitive; endpoint kept for frontend parity and returns not-supported.
    [HttpPost("python-workers/resume-all")]
    public async Task<IActionResult> ResumeAllPythonWorkers(CancellationToken ct = default)
    {
        try
        {
            var sessions = await _pythonSessions.GetActiveCrawl4AiSessionsAsync(ct);
            var activeCount = sessions?.Count ?? 0;
            return Ok(new
            {
                success = false,
                message = $"Resume operation not supported by Crawl4AI. Found {activeCount} active sessions. Sessions must be restarted.",
                supported = false,
                alternative = "Use /python-workers/[scraperId]/start to start new sessions",
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking Crawl4AI sessions for resume operation");
            return StatusCode(500, new { success = false, error = "Failed to check worker sessions" });
        }
    }
}

public record WorkersResponse(List<object> Workers);
public record SuccessMessageResponse(string Message);
