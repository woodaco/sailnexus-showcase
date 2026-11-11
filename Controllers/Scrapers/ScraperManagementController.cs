using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scrapers;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Authorization;
using SailNexus.Managers.Abstract.Scrapers;
using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Text.Json;
using static SailNexus.Controllers.Scrapers.ScraperControllerHelpers;

namespace SailNexus.Controllers.Scrapers;

/// <summary>
/// CRUD + lifecycle-toggle endpoints for scraper configuration definitions:
/// list, fetch, create, update, delete, clone, toggle, bulk operations,
/// auto-detect, explore, heartbeat reporting, and force-reset.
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
[RequestSizeLimit(52428800)]
public class ScraperManagementController : ControllerBase
{
    private readonly IScraperCrudManager _crud;
    private readonly IScraperAdminManager _adminManager;
    private readonly IScraperLifecycleManager _lifecycle;
    private readonly IScraperRunControlManager _runControl;
    private readonly Services.Scrapers.IPythonScraperHealthService _pythonHealth;
    private readonly Services.Scrapers.IPythonScraperWorkerAdminService _pythonAdmin;
    private readonly ILogger<ScraperManagementController> _logger;

    public ScraperManagementController(
        IScraperCrudManager crud,
        IScraperAdminManager adminManager,
        IScraperLifecycleManager lifecycle,
        IScraperRunControlManager runControl,
        Services.Scrapers.IPythonScraperHealthService pythonHealth,
        Services.Scrapers.IPythonScraperWorkerAdminService pythonAdmin,
        ILogger<ScraperManagementController> logger)
    {
        _crud = crud ?? throw new ArgumentNullException(nameof(crud));
        _adminManager = adminManager ?? throw new ArgumentNullException(nameof(adminManager));
        _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
        _runControl = runControl ?? throw new ArgumentNullException(nameof(runControl));
        _pythonHealth = pythonHealth ?? throw new ArgumentNullException(nameof(pythonHealth));
        _pythonAdmin = pythonAdmin ?? throw new ArgumentNullException(nameof(pythonAdmin));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    [HttpGet]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<ScraperConfigurationDto>>), 200)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperConfigurationDto>>>> GetAllScrapers(
        [FromQuery] bool activeOnly = false,
        [FromQuery] bool includeRuns = false,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
    {
        try
        {
            _logger.LogInformation("Retrieving scrapers - ActiveOnly: {ActiveOnly}, IncludeRuns: {IncludeRuns}", activeOnly, includeRuns);
            var scrapers = await _crud.GetAllScrapersAsync(ct);
            if (activeOnly)
            {
                scrapers = scrapers.Where(s => s.IsActive).ToList();
            }
            var dtos = scrapers.Select(s => MapToDto(s, includeRuns: includeRuns)).ToList();
            return Ok(ApiResponse<PagedResult<ScraperConfigurationDto>>.Ok(dtos.ToPagedResult(page, pageSize)));
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for getting scrapers");
            return StatusCode(503, ApiResponse<PagedResult<ScraperConfigurationDto>>.ServiceUnavailable("Scraper service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting all scrapers");
            return StatusCode(500, ApiResponse<PagedResult<ScraperConfigurationDto>>.InternalError("Failed to retrieve scrapers"));
        }
    }

    [HttpGet("active")]
    public Task<ActionResult<ApiResponse<PagedResult<ScraperConfigurationDto>>>> GetActiveScrapers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken ct = default)
        => GetAllScrapers(activeOnly: true, includeRuns: false, page: page, pageSize: pageSize, ct: ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType(typeof(ScraperConfigurationDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> GetScraper([Range(1, int.MaxValue)] int id, CancellationToken ct = default)
    {
        try
        {
            if (id <= 0)
            {
                _logger.LogWarning("Invalid scraper ID provided: {Id}", id);
                return BadRequest(ApiResponse<ScraperConfigurationDto>.ValidationError("Scraper ID must be greater than 0"));
            }
            _logger.LogInformation("Retrieving scraper with ID: {Id}", id);
            var scraper = await _crud.GetScraperAsync(id, ct);
            if (scraper == null)
            {
                _logger.LogWarning("Scraper not found: {Id}", id);
                return NotFound(ApiResponse<ScraperConfigurationDto>.NotFound($"Scraper with ID {id} not found"));
            }
            return Ok(ApiResponse<ScraperConfigurationDto>.Ok(MapToDto(scraper, includeRuns: true)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for scraper {Id}", id);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status400BadRequest, "Invalid arguments for scraper");
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogError(ex, "Service operation failed for scraper {Id}", id);
            return StatusCode(503, ApiResponse<ScraperConfigurationDto>.ServiceUnavailable("Scraper service temporarily unavailable"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error getting scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to retrieve scraper"));
        }
    }

    /// <summary>
    /// SUBSCRIPTION ENFORCED: Free users cannot create scrapers. Paid users limited by plan.
    /// </summary>
    [HttpPost]
    [RequireSubscriptionFeature(SubscriptionFeatures.CreateScraper)]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> CreateScraper([FromBody] CreateScraperRequest request, CancellationToken ct = default)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var scraper = await _crud.CreateScraperAsync(request, ct);
            var dto = MapToDto(scraper);
            return CreatedAtAction(nameof(GetScraper), new { id = scraper.Id }, ApiResponse<ScraperConfigurationDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper");
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to create scraper"));
        }
    }

    [HttpPut("{id}")]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> UpdateScraper(int id, [FromBody] UpdateScraperRequest request, CancellationToken ct = default)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }
            var scraper = await _crud.UpdateScraperAsync(id, request, ct);
            return Ok(ApiResponse<ScraperConfigurationDto>.Ok(MapToDto(scraper)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Scraper {ScraperConfigurationId} not found for update", id);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status404NotFound, "Scraper not found");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to update scraper"));
        }
    }

    [HttpDelete("{id}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteScraper(int id, CancellationToken ct = default)
    {
        try
        {
            await _crud.DeleteScraperAsync(id, ct);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to delete scraper"));
        }
    }

    [HttpPost("bulk")]
    [ProducesResponseType(typeof(object), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<object>>> BulkOperation([FromBody] BulkScraperOperationRequest request, CancellationToken ct = default)
    {
        try
        {
            var scraperIds = request.ScraperConfigurationIds.ToList();
            if (scraperIds.Count == 0)
            {
                return BadRequest(ApiResponse<object>.ValidationError("No scraper IDs provided"));
            }

            _logger.LogInformation("Bulk operation {Operation} requested for {Count} scrapers: [{Ids}]",
                request.Operation, scraperIds.Count, string.Join(", ", scraperIds));

            var details = new List<object>();
            var successCount = 0;
            var failedCount = 0;

            foreach (var scraperId in scraperIds)
            {
                try
                {
                    switch (request.Operation)
                    {
                        case BulkScraperOperation.Start:
                            var startResult = await _adminManager.StartScraperAdminAsync(scraperId, ct);
                            if (startResult.Success)
                            {
                                successCount++;
                                details.Add(new { scraperId, success = true, message = startResult.Message });
                            }
                            else
                            {
                                failedCount++;
                                details.Add(new { scraperId, success = false, message = startResult.Error ?? "Failed to start" });
                            }
                            break;

                        case BulkScraperOperation.Stop:
                            var stopResult = await _adminManager.StopScraperAdminAsync(scraperId, ct);
                            if (stopResult.Success)
                            {
                                successCount++;
                                details.Add(new { scraperId, success = true, message = stopResult.Message });
                            }
                            else
                            {
                                failedCount++;
                                details.Add(new { scraperId, success = false, message = stopResult.Error ?? "Failed to stop" });
                            }
                            break;

                        case BulkScraperOperation.Enable:
                            await _crud.ToggleScraperAsync(scraperId, true, ct);
                            successCount++;
                            details.Add(new { scraperId, success = true, message = "Enabled successfully" });
                            break;

                        case BulkScraperOperation.Disable:
                            await _crud.ToggleScraperAsync(scraperId, false, ct);
                            successCount++;
                            details.Add(new { scraperId, success = true, message = "Disabled successfully" });
                            break;

                        case BulkScraperOperation.Delete:
                            await _crud.DeleteScraperAsync(scraperId, ct);
                            successCount++;
                            details.Add(new { scraperId, success = true, message = "Deleted successfully" });
                            break;

                        case BulkScraperOperation.Restart:
                            var restartStopResult = await _adminManager.StopScraperAdminAsync(scraperId, ct);
                            if (restartStopResult.Success)
                            {
                                var restartStartResult = await _adminManager.StartScraperAdminAsync(scraperId, ct);
                                if (restartStartResult.Success)
                                {
                                    successCount++;
                                    details.Add(new { scraperId, success = true, message = "Restarted successfully" });
                                }
                                else
                                {
                                    failedCount++;
                                    details.Add(new { scraperId, success = false, message = restartStartResult.Error ?? "Failed to restart (start failed)" });
                                }
                            }
                            else
                            {
                                failedCount++;
                                details.Add(new { scraperId, success = false, message = restartStopResult.Error ?? "Failed to restart (stop failed)" });
                            }
                            break;

                        default:
                            failedCount++;
                            details.Add(new { scraperId, success = false, message = $"Unknown operation: {request.Operation}" });
                            break;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Bulk operation {Operation} failed for scraper {ScraperId}", request.Operation, scraperId);
                    failedCount++;
                    details.Add(new { scraperId, success = false, message = $"Operation failed (correlationId: {HttpContext.TraceIdentifier})" });
                }
            }

            var message = failedCount == 0
                ? $"Bulk operation completed successfully for {successCount} scrapers"
                : $"Bulk operation completed: {successCount} succeeded, {failedCount} failed";

            await LogAuditActionAsync(_adminManager, HttpContext, "BulkOperation", "ScraperConfiguration", "bulk",
                $"{request.Operation} on {scraperIds.Count} scrapers: {successCount} succeeded, {failedCount} failed", ct);

            return Ok(ApiResponse<object>.Ok(new
            {
                success = failedCount == 0,
                message,
                affectedCount = scraperIds.Count,
                failedCount,
                details,
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error performing bulk operation {Operation}", request.Operation);
            return StatusCode(500, ApiResponse<object>.InternalError("Failed to perform bulk operation"));
        }
    }

    /// <summary>
    /// SUBSCRIPTION ENFORCED: Free users cannot clone scrapers. Paid users limited by plan.
    /// </summary>
    [HttpPost("{id}/clone")]
    [RequireSubscriptionFeature(SubscriptionFeatures.CreateScraper)]
    [ProducesResponseType(typeof(ScraperConfigurationDto), 200)]
    [ProducesResponseType(400)]
    [ProducesResponseType(404)]
    [ProducesResponseType(500)]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> CloneScraper(int id, [FromBody] CloneScraperRequest? request = null, CancellationToken ct = default)
    {
        try
        {
            var aspNetUserId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var clonedScraper = await _crud.CloneScraperAsync(id, request?.NewName, ct);

            _logger.LogInformation(
                "Scraper {OriginalId} cloned to {NewId} by user {UserId}",
                id, clonedScraper.Id, aspNetUserId);

            return Ok(ApiResponse<ScraperConfigurationDto>.Ok(MapToDto(clonedScraper)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Scraper {ScraperConfigurationId} not found for clone", id);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status404NotFound, "Scraper not found");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cloning scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to clone scraper"));
        }
    }

    [HttpPost("{id}/toggle")]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> ToggleScraper(int id, [FromBody] ToggleScraperRequest request, CancellationToken ct = default)
    {
        try
        {
            var scraper = await _crud.ToggleScraperAsync(id, request.IsActive, ct);
            return Ok(ApiResponse<ScraperConfigurationDto>.Ok(MapToDto(scraper)));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Scraper {ScraperConfigurationId} not found for toggle", id);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status404NotFound, "Scraper not found");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to toggle scraper"));
        }
    }

    [HttpPost("{id}/test")]
    public async Task<ActionResult<ApiResponse<ScraperTestResultDto>>> TestScraper(int id, [FromBody] TestScraperRequest? request = null, CancellationToken ct = default)
    {
        try
        {
            var scraper = await _crud.GetScraperAsync(id, ct);
            if (scraper == null)
            {
                return NotFound(ApiResponse<ScraperTestResultDto>.NotFound($"Scraper with ID {id} not found"));
            }

            var testUrl = request?.TestUrl ?? scraper.TargetUrl;
            var probe = await _pythonHealth.HealthCheckScraperAsync(
                scraperId: id,
                targetUrl: testUrl,
                cancellationToken: ct);

            if (probe is null)
            {
                return Ok(ApiResponse<ScraperTestResultDto>.Ok(new ScraperTestResultDto
                {
                    Success = false,
                    Message = "Python scraper service did not return a probe result.",
                    Error = "no_response",
                }));
            }

            var cloudflareDetected = string.Equals(probe.AccessMethod, "flaresolverr", StringComparison.OrdinalIgnoreCase);
            var detectedAntiBot = !string.Equals(probe.AccessMethod, "direct", StringComparison.OrdinalIgnoreCase)
                || probe.StatusCode is 403 or 429 or 503;

            return Ok(ApiResponse<ScraperTestResultDto>.Ok(new ScraperTestResultDto
            {
                Success = probe.Healthy,
                Message = probe.Healthy
                    ? $"Reached via {probe.AccessMethod}"
                    : $"Probe failed via {probe.AccessMethod}",
                ResponseTime = probe.ResponseTimeMs,
                StatusCode = probe.StatusCode,
                CloudflareDetected = cloudflareDetected,
                DetectedAntiBot = detectedAntiBot,
                Error = probe.Error,
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing scraper {ScraperConfigurationId}", id);
            return StatusCode(500, ApiResponse<ScraperTestResultDto>.InternalError("Failed to test scraper"));
        }
    }

    /// <summary>
    /// SUBSCRIPTION ENFORCED: Only Enterprise users can create scrapers.
    /// </summary>
    [HttpPost("auto-detect")]
    [RequireSubscriptionFeature(SubscriptionFeatures.CreateScraper)]
    public async Task<ActionResult<ApiResponse<ScraperConfigurationDto>>> AutoDetectScraper([FromBody] AutoDetectScraperRequest request, CancellationToken ct = default)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var pythonResult = await _pythonAdmin.ExploreWebsiteAsync(
                request.WebsiteUrl,
                maxPages: 5,
                analyzeStructure: true,
                extractSample: true,
                timeout: 60,
                cancellationToken: ct);

            var managerCreateRequest = new CreateScraperRequest
            {
                Name = pythonResult.ContainsKey("suggested_name") ? pythonResult["suggested_name"]?.ToString() ?? "" : $"Auto-detected from {new Uri(request.WebsiteUrl).Host}",
                BaseUrl = request.WebsiteUrl,
                IsActive = false,
            };

            var scraper = await _crud.CreateScraperAsync(managerCreateRequest, ct);
            return Ok(ApiResponse<ScraperConfigurationDto>.Ok(MapToDto(scraper)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error auto-detecting scraper for {WebsiteUrl}", request.WebsiteUrl);
            return StatusCode(500, ApiResponse<ScraperConfigurationDto>.InternalError("Failed to auto-detect scraper"));
        }
    }

    [HttpPost("explore")]
    public async Task<ActionResult<ApiResponse<ExplorationResult>>> ExploreWebsite([FromBody] ExploreWebsiteRequest request, CancellationToken ct = default)
    {
        try
        {
            var explorationResult = await _lifecycle.ExploreWebsiteAsync(request, ct);
            return Ok(ApiResponse<ExplorationResult>.Ok(explorationResult));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid arguments for explore website {WebsiteUrl}", request.WebsiteUrl);
            return ScraperErrorResults.Sanitized(HttpContext, StatusCodes.Status400BadRequest, "Invalid explore-website request");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exploring website {WebsiteUrl}", request.WebsiteUrl);
            return StatusCode(500, ApiResponse<ExplorationResult>.InternalError("Failed to explore website"));
        }
    }

    [HttpPost("{scraperId}/heartbeat")]
    public async Task<ActionResult<ApiResponse<object>>> ReportHeartbeat(
        int scraperId,
        [FromBody] ScraperHeartbeatRequest request,
        CancellationToken ct = default)
    {
        // Persist the heartbeat timestamp; SignalR fan-out happens off the
        // `scraper:heartbeat` Redis stream (see HeartbeatMonitorService).
        // Python publishes heartbeats to that stream directly — this HTTP
        // endpoint exists only for the rare manual / diagnostic ping.
        var timestamp = request.Timestamp == default ? DateTime.UtcNow : request.Timestamp;
        await _runControl.UpdateHeartbeatAsync(scraperId, timestamp, ct);

        return Ok(ApiResponse<object>.Ok(new { message = "Heartbeat received" }));
    }

    [HttpGet("heartbeats")]
    public async Task<ActionResult<ApiResponse<List<ScraperHeartbeatStatus>>>> GetScraperHeartbeats(CancellationToken ct = default)
    {
        var heartbeats = await _adminManager.GetScraperHeartbeatsAsync(ct);
        return Ok(ApiResponse<List<ScraperHeartbeatStatus>>.Ok(heartbeats));
    }

    [HttpPost("{scraperId}/force-reset")]
    public async Task<ActionResult<ApiResponse<object>>> ForceResetScraper(int scraperId, CancellationToken ct = default)
    {
        var result = await _adminManager.ForceResetScraperAsync(scraperId, ct);
        if (!result.Success)
        {
            if (result.Error?.Contains("not found") == true)
            {
                return NotFound(ApiResponse<object>.Fail(result.Error));
            }
            return StatusCode(500, ApiResponse<object>.Fail(result.Error ?? "Failed to reset scraper"));
        }
        return Ok(ApiResponse<object>.Ok(new { message = result.Message }));
    }
}
