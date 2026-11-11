using Microsoft.AspNetCore.Authorization;
using SailNexus.Constants;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Configuration;
using SailNexus.Filters;
using SailNexus.Models.Configuration;
using System.Security.Claims;
using SailNexus.Managers.Abstract.Configuration;

using SailNexus.Infrastructure;
namespace SailNexus.Controllers.Configuration;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class SystemSettingsController : ApiControllerBase
{
    private readonly ISystemSettingsManager _configManager;
    private readonly ILogger<SystemSettingsController> _logger;

    public SystemSettingsController(
        ISystemSettingsManager configManager,
        ILogger<SystemSettingsController> logger)
    {
        _configManager = configManager;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<SystemSettingsDto>>> GetSystemSettings(CancellationToken cancellationToken = default)
    {
        try
        {
            var settings = await _configManager.GetSystemSettingsAsync(cancellationToken);
            return Ok(ApiResponse<SystemSettingsDto>.Ok(MapToDto(settings)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system settings");
            return StatusCode(500, ApiResponse<SystemSettingsDto>.InternalError("Failed to get system settings"));
        }
    }

    [HttpPut]
    public async Task<ActionResult<ApiResponse<SystemSettingsDto>>> UpdateSystemSettings([FromBody] UpdateSystemSettingsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetCurrentUserId();
            var userName = GetCurrentUserName();
            var ipAddress = GetClientIpAddress();
            var userAgent = Request.Headers.UserAgent.ToString();

            var settings = await _configManager.UpdateSystemSettingsAsync(request, userId, userName, ipAddress, userAgent, cancellationToken);
            return Ok(ApiResponse<SystemSettingsDto>.Ok(MapToDto(settings)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating system settings");
            return StatusCode(500, ApiResponse<SystemSettingsDto>.InternalError("Failed to update system settings"));
        }
    }

    [HttpPost("reset")]
    public async Task<ActionResult<ApiResponse<SystemSettingsDto>>> ResetToDefaults(CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetCurrentUserId();
            var userName = GetCurrentUserName();
            var ipAddress = GetClientIpAddress();

            var settings = await _configManager.ResetSystemSettingsToDefaultsAsync(userId, userName, ipAddress, cancellationToken);

            _logger.LogInformation("System settings reset to defaults by user {UserId}", userId);

            return Ok(ApiResponse<SystemSettingsDto>.Ok(MapToDto(settings)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting system settings to defaults");
            return StatusCode(500, ApiResponse<SystemSettingsDto>.InternalError("Failed to reset system settings"));
        }
    }


    [HttpGet("history")]
    public async Task<ActionResult<ApiResponse<SystemSettingsHistoryPagedResponse>>> GetSettingsHistory(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _configManager.GetSystemSettingsHistoryAsync(page, pageSize, cancellationToken);
            return Ok(ApiResponse<SystemSettingsHistoryPagedResponse>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system settings history");
            return StatusCode(500, ApiResponse<SystemSettingsHistoryPagedResponse>.InternalError("Failed to get settings history"));
        }
    }

    [HttpGet("history/version/{version:int}")]
    public async Task<ActionResult<ApiResponse<SystemSettingsHistoryDto>>> GetSettingsVersion(int version, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _configManager.GetSystemSettingsVersionAsync(version, cancellationToken);
            if (result == null)
            {
                return NotFound(ApiResponse<SystemSettingsHistoryDto>.NotFound($"Version {version} not found"));
            }
            return Ok(ApiResponse<SystemSettingsHistoryDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system settings version {Version}", version);
            return StatusCode(500, ApiResponse<SystemSettingsHistoryDto>.InternalError("Failed to get settings version"));
        }
    }

    [HttpPost("history/rollback")]
    public async Task<ActionResult<ApiResponse<SystemSettingsDto>>> RollbackToVersion([FromBody] RollbackSystemSettingsRequest request, CancellationToken cancellationToken = default)
    {
        try
        {
            var userId = GetCurrentUserId();
            var userName = GetCurrentUserName();
            var ipAddress = GetClientIpAddress();

            var settings = await _configManager.RollbackSystemSettingsAsync(
                request.Version, userId, userName, ipAddress, request.Reason, cancellationToken);

            _logger.LogInformation("System settings rolled back to version {Version} by user {UserId}", request.Version, userId);

            return Ok(ApiResponse<SystemSettingsDto>.Ok(MapToDto(settings)));
        }
        catch (InvalidOperationException ex)
        {
            return NotFound(ApiResponse<SystemSettingsDto>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rolling back system settings to version {Version}", request.Version);
            return StatusCode(500, ApiResponse<SystemSettingsDto>.InternalError("Failed to rollback settings"));
        }
    }

    [HttpGet("history/compare")]
    public async Task<ActionResult<ApiResponse<VersionComparisonDto>>> CompareVersions(
        [FromQuery] int oldVersion,
        [FromQuery] int newVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _configManager.CompareSystemSettingsVersionsAsync(oldVersion, newVersion, cancellationToken);
            if (result == null)
            {
                return NotFound(ApiResponse<VersionComparisonDto>.NotFound("One or both versions not found"));
            }
            return Ok(ApiResponse<VersionComparisonDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error comparing versions {OldVersion} and {NewVersion}", oldVersion, newVersion);
            return StatusCode(500, ApiResponse<VersionComparisonDto>.InternalError("Failed to compare versions"));
        }
    }

    [HttpPost("history/{historyId:int}/stable")]
    public async Task<ActionResult<ApiResponse<SystemSettingsHistoryDto>>> MarkVersionStable(
        int historyId,
        [FromBody] MarkVersionStableRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _configManager.MarkVersionAsStableAsync(historyId, request.IsStable, request.Notes, cancellationToken);
            if (result == null)
            {
                return NotFound(ApiResponse<SystemSettingsHistoryDto>.NotFound("History entry not found"));
            }
            return Ok(ApiResponse<SystemSettingsHistoryDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking version as stable");
            return StatusCode(500, ApiResponse<SystemSettingsHistoryDto>.InternalError("Failed to mark version as stable"));
        }
    }

    [HttpGet("history/stable/latest")]
    public async Task<ActionResult<ApiResponse<SystemSettingsHistoryDto>>> GetLatestStableVersion(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await _configManager.GetLatestStableVersionAsync(cancellationToken);
            if (result == null)
            {
                return NotFound(ApiResponse<SystemSettingsHistoryDto>.NotFound("No stable version found"));
            }
            return Ok(ApiResponse<SystemSettingsHistoryDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting latest stable version");
            return StatusCode(500, ApiResponse<SystemSettingsHistoryDto>.InternalError("Failed to get latest stable version"));
        }
    }


    private string? GetCurrentUserName()
    {
        return User.FindFirst(ClaimTypes.Email)?.Value
            ?? User.FindFirst(ClaimTypes.Name)?.Value
            ?? User.Identity?.Name;
    }

    private static SystemSettingsDto MapToDto(SystemSettings settings)
    {
        return new SystemSettingsDto
        {
            Id = settings.Id,
            ApplicationName = settings.ApplicationName,
            Environment = settings.Environment,
            Timezone = settings.Timezone,
            MaxConcurrentScrapers = settings.MaxConcurrentScrapers,
            DefaultTimeout = settings.DefaultTimeout,
            RetryAttempts = settings.RetryAttempts,
            EnableLogging = settings.EnableLogging,
            LogLevel = settings.LogLevel,
            LoadBalancingStrategy = settings.LoadBalancingStrategy.ToString(),
            MinDelayBetweenScrapersSeconds = settings.MinDelayBetweenScrapersSeconds
        };
    }

}
