using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Notifications;
using SailNexus.DTOs.Scrapers;
using SailNexus.Managers.Abstract;
using System.Security.Claims;

namespace SailNexus.Controllers.Notifications;

[ApiController]
[Route("api/admin/alerts")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class ScraperAlertsController : ControllerBase
{
    private readonly IScraperAlertsManager _alertsManager;
    private readonly ILogger<ScraperAlertsController> _logger;

    public ScraperAlertsController(
        IScraperAlertsManager alertsManager,
        ILogger<ScraperAlertsController> logger)
    {
        _alertsManager = alertsManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<List<ScraperAlertDto>>>> GetScraperAlerts(CancellationToken cancellationToken = default)
    {
        try
        {
            var alerts = await _alertsManager.GetScraperAlertsAsync();
            return Ok(ApiResponse<List<ScraperAlertDto>>.Ok(alerts, $"Retrieved {alerts.Count} alerts"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving scraper alerts");
            return StatusCode(500, ApiResponse<List<ScraperAlertDto>>.Fail("Error retrieving alerts", "RETRIEVE_ERROR"));
        }
    }

    [HttpPost]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperAlertDto>>> CreateScraperAlert([FromBody] CreateScraperAlertRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var alert = await _alertsManager.CreateScraperAlertAsync(request, userId);
            return Ok(ApiResponse<ScraperAlertDto>.Ok(alert, "Alert created successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating scraper alert");
            return StatusCode(500, ApiResponse<ScraperAlertDto>.Fail("Error creating alert", "CREATE_ERROR"));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<ScraperAlertDto>>> UpdateScraperAlert(int id, [FromBody] UpdateScraperAlertRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var alert = await _alertsManager.UpdateScraperAlertAsync(id, request, userId);
            return Ok(ApiResponse<ScraperAlertDto>.Ok(alert, "Alert updated successfully"));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<ScraperAlertDto>.Fail("Alert not found", "NOT_FOUND"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scraper alert {Id}", id);
            return StatusCode(500, ApiResponse<ScraperAlertDto>.Fail("Error updating alert", "UPDATE_ERROR"));
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = RoleNames.SuperAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> DeleteScraperAlert(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            await _alertsManager.DeleteScraperAlertAsync(id, userId);
            return Ok(ApiResponse<object>.Ok(true, "Alert deleted successfully"));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.Fail("Alert not found", "NOT_FOUND"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting scraper alert {Id}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Error deleting alert", "DELETE_ERROR"));
        }
    }

    [HttpPost("{id}/test")]
    public async Task<ActionResult<ApiResponse<AlertTestResultDto>>> TestAlert(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var testResult = await _alertsManager.TestAlertAsync(id);
            return Ok(ApiResponse<AlertTestResultDto>.Ok(testResult, "Alert tested successfully"));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<AlertTestResultDto>.Fail("Alert not found", "NOT_FOUND"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error testing alert {Id}", id);
            return StatusCode(500, ApiResponse<AlertTestResultDto>.Fail("Error testing alert", "TEST_ERROR"));
        }
    }

    [HttpGet("system/health")]
    public async Task<ActionResult<ApiResponse<SystemHealthDto>>> GetSystemHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var health = await _alertsManager.GetSystemHealthAsync();
            return Ok(ApiResponse<SystemHealthDto>.Ok(health, "System health retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system health");
            return StatusCode(500, ApiResponse<SystemHealthDto>.Fail("Error getting system health", "HEALTH_ERROR"));
        }
    }

    [HttpGet("active")]
    public async Task<ActionResult<ApiResponse<List<ActiveAlertDto>>>> GetActiveAlerts(CancellationToken cancellationToken = default)
    {
        try
        {
            var activeAlerts = await _alertsManager.GetActiveAlertsAsync();
            return Ok(ApiResponse<List<ActiveAlertDto>>.Ok(activeAlerts, $"Retrieved {activeAlerts.Count} active alerts"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving active alerts");
            return StatusCode(500, ApiResponse<List<ActiveAlertDto>>.Fail("Error retrieving active alerts", "RETRIEVE_ERROR"));
        }
    }

    [HttpPost("{id}/dismiss")]
    [Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
    public async Task<ActionResult<ApiResponse<object>>> DismissAlert(int id, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            await _alertsManager.DismissAlertAsync(id, userId);

            _logger.LogInformation("Alert dismissed by {UserId} - Alert ID: {AlertId}", userId, id);
            return Ok(ApiResponse<object>.Ok(true, "Alert dismissed"));
        }
        catch (ArgumentException)
        {
            return NotFound(ApiResponse<object>.Fail("Alert not found", "NOT_FOUND"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error dismissing alert {Id}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Error dismissing alert", "DISMISS_ERROR"));
        }
    }

    [HttpGet("critical")]
    public async Task<ActionResult<ApiResponse<List<ActiveAlertDto>>>> GetCriticalAlerts(CancellationToken cancellationToken = default)
    {
        try
        {
            var criticalAlerts = await _alertsManager.GetCriticalAlertsAsync();
            return Ok(ApiResponse<List<ActiveAlertDto>>.Ok(criticalAlerts, $"Retrieved {criticalAlerts.Count} critical alerts"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving critical alerts");
            return StatusCode(500, ApiResponse<List<ActiveAlertDto>>.Fail("Error retrieving critical alerts", "CRITICAL_ERROR"));
        }
    }

    [HttpPost("silence/non-critical")]
    [Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
    public async Task<ActionResult<ApiResponse<object>>> SilenceNonCriticalAlerts(CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? "";
            var silencedCount = await _alertsManager.SilenceNonCriticalAlertsAsync(userId);

            _logger.LogWarning("Bulk silence executed by {UserId} - {Count} alerts silenced", userId, silencedCount);
            return Ok(ApiResponse<object>.Ok(silencedCount, $"Bulk silence completed: {silencedCount} non-critical alerts silenced"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error executing bulk silence");
            return StatusCode(500, ApiResponse<object>.Fail("Error executing bulk silence", "SILENCE_ERROR"));
        }
    }
}
