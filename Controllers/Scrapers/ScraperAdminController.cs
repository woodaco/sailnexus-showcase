using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Services.Scrapers;
using static SailNexus.Controllers.Scrapers.ScraperControllerHelpers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// Operator/admin endpoints for direct scraper lifecycle (start/stop/pause),
/// admin worker status, and demo-session creation. Python→.NET callbacks
/// flow over Redis streams (scraper:status, scraper:listings) — not HTTP.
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
public class ScraperAdminController : ControllerBase
{
    private readonly IScraperAdminManager _adminManager;
    private readonly IPythonScraperCrawl4AiSessionService _pythonSessions;
    private readonly ILogger<ScraperAdminController> _logger;

    public ScraperAdminController(
        IScraperAdminManager adminManager,
        IPythonScraperCrawl4AiSessionService pythonSessions,
        ILogger<ScraperAdminController> logger)
    {
        _adminManager = adminManager ?? throw new ArgumentNullException(nameof(adminManager));
        _pythonSessions = pythonSessions ?? throw new ArgumentNullException(nameof(pythonSessions));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpPost("demo-session")]
    public async Task<ActionResult<ApiResponse<object>>> CreateDemoSession(CancellationToken ct = default)
    {
        try
        {
            var demoSessionId = $"demo_{DateTime.UtcNow:yyyyMMdd_HHmmss}";

            var config = new
            {
                scraper_id = 1,
                target_url = "https://example.com/boats",
                extraction_type = "demo",
                demo_mode = true,
            };

            var sessionCreated = await _pythonSessions.CreateCrawl4AiSessionAsync(demoSessionId, config, ct);

            if (sessionCreated)
            {
                await LogAuditActionAsync(_adminManager, HttpContext, "Create", "Demo Session", demoSessionId, "Created demo session for testing", ct);

                return Ok(ApiResponse<object>.Ok(new
                {
                    session_id = demoSessionId,
                    message = "Demo session created successfully",
                }));
            }
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to create demo session"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating demo session");
            return StatusCode(500, ApiResponse<object>.InternalError("Error creating demo session"));
        }
    }

    // W1-21: Deleted callback/status and callback/data HTTP endpoints.
    // Per CLAUDE.md "Master ↔ worker": HTTP is start/stop/test only;
    // all callbacks flow over Redis streams (scraper:status, scraper:listings).
    // Verified no consumer: Python's only callback usage hits
    // /api/python-callback/status (different controller).

    [HttpPost("admin/scrapers/{id}/start")]
    public async Task<ActionResult<ApiResponse<object>>> StartScraperAdmin(int id, CancellationToken ct = default)
    {
        var result = await _adminManager.StartScraperAdminAsync(id, ct);

        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<object>.NotFound(result.Error));
            }
            if (result.Error?.Contains("inactive") == true || result.Error?.Contains("already running") == true)
            {
                return BadRequest(ApiResponse<object>.ValidationError(result.Error));
            }
            return StatusCode(500, ApiResponse<object>.InternalError(result.Error ?? "Failed to start scraper"));
        }

        await LogAuditActionAsync(_adminManager, HttpContext, "Start", "Scraper", id.ToString(), $"Started scraper: {result.ScraperName}", ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            message = result.Message,
            session_id = result.SessionId,
            scraper_id = result.ScraperId,
        }));
    }

    [HttpPost("admin/scrapers/{id}/stop")]
    public async Task<ActionResult<ApiResponse<object>>> StopScraperAdmin(int id, CancellationToken ct = default)
    {
        var result = await _adminManager.StopScraperAdminAsync(id, ct);

        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<object>.NotFound(result.Error));
            }
            return StatusCode(500, ApiResponse<object>.InternalError(result.Error ?? "Failed to stop scraper"));
        }

        await LogAuditActionAsync(_adminManager, HttpContext, "Stop", "Scraper", id.ToString(),
            $"Stopped scraper: {result.ScraperName}, cancelled {result.RunsCancelled} runs, stopped {result.SessionsStopped} sessions, destroyed {result.SessionsDestroyed} sessions", ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            message = result.Message,
            runs_cancelled = result.RunsCancelled,
            sessions_stopped = result.SessionsStopped,
            sessions_destroyed = result.SessionsDestroyed,
            scraper_id = result.ScraperId,
        }));
    }

    [HttpPost("admin/scrapers/{id}/pause")]
    public async Task<ActionResult<ApiResponse<object>>> PauseScraperAdmin(int id, CancellationToken ct = default)
    {
        var result = await _adminManager.PauseScraperAdminAsync(id, ct);

        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<object>.NotFound(result.Error));
            }
            if (result.Error?.Contains("not running") == true)
            {
                return BadRequest(ApiResponse<object>.ValidationError(result.Error));
            }
            return StatusCode(500, ApiResponse<object>.InternalError(result.Error ?? "Failed to pause scraper"));
        }

        await LogAuditActionAsync(_adminManager, HttpContext, "Pause", "Scraper", id.ToString(), $"Paused scraper: {result.ScraperName}", ct);

        return Ok(ApiResponse<object>.Ok(new
        {
            message = result.Message,
            scraper_id = result.ScraperId,
        }));
    }

    [HttpGet("admin/workers/status")]
    public async Task<ActionResult<ApiResponse<object>>> GetAdminWorkersStatus(CancellationToken ct = default)
    {
        var workerStatuses = await _adminManager.GetAdminWorkersStatusAsync(ct);
        return Ok(ApiResponse<object>.Ok(workerStatuses));
    }
}
