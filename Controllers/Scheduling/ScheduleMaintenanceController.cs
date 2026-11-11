using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Enums;
using SailNexus.Models.Scheduling;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Schedule maintenance: cleanup, archival, optimisation, integrity
/// checks, failed-job retries, plus the live scheduling configuration
/// endpoints and the realtime status feed. Lower-level read-only
/// dashboards live in <see cref="ScheduleAnalyticsController"/>; bulk
/// job operations live in <see cref="ScheduleBulkController"/>.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleMaintenanceController : ControllerBase
{
    private readonly IScheduleMaintenanceManager _maintenanceManager;
    private readonly IScheduleConfigurationManager _configurationManager;
    private readonly IScheduleJobControlManager _jobControlManager;
    private readonly ILogger<ScheduleMaintenanceController> _logger;

    public ScheduleMaintenanceController(
        IScheduleMaintenanceManager maintenanceManager,
        IScheduleConfigurationManager configurationManager,
        IScheduleJobControlManager jobControlManager,
        ILogger<ScheduleMaintenanceController> logger)
    {
        _maintenanceManager = maintenanceManager;
        _configurationManager = configurationManager;
        _jobControlManager = jobControlManager;
        _logger = logger;
    }

    [HttpPost("maintenance/recalculate-success-rates")]
    public async Task<ActionResult<ApiResponse<object>>> RecalculateSuccessRates(CancellationToken cancellationToken = default)
    {
        try
        {
            await _jobControlManager.RecalculateSuccessRatesAsync(cancellationToken);
            return NoContent();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error recalculating success rates");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while recalculating success rates."));
        }
    }

    [HttpGet("configuration")]
    public async Task<ActionResult<ApiResponse<SchedulingConfigurationDto>>> GetSchedulingConfiguration(CancellationToken cancellationToken = default)
    {
        try
        {
            var dto = await _configurationManager.GetSchedulingConfigurationAsync(cancellationToken);
            return Ok(ApiResponse<SchedulingConfigurationDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting scheduling configuration");
            return StatusCode(500, ApiResponse<SchedulingConfigurationDto>.InternalError("An error occurred while retrieving scheduling configuration."));
        }
    }

    [HttpPut("configuration")]
    public async Task<ActionResult<ApiResponse<SchedulingConfigurationDto>>> UpdateSchedulingConfiguration([FromBody] UpdateSchedulingConfigRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var dto = await _configurationManager.UpdateSchedulingConfigurationAsync(request, cancellationToken);
            return Ok(ApiResponse<SchedulingConfigurationDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating scheduling configuration");
            return StatusCode(500, ApiResponse<SchedulingConfigurationDto>.InternalError("An error occurred while updating scheduling configuration."));
        }
    }

    [HttpGet("status/realtime")]
    public async Task<ActionResult<ApiResponse<RealtimeSchedulingStatusDto>>> GetRealtimeStatus(CancellationToken cancellationToken = default)
    {
        try
        {
            var dto = await _configurationManager.GetRealtimeStatusAsync(cancellationToken);
            return Ok(ApiResponse<RealtimeSchedulingStatusDto>.Ok(dto));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting realtime scheduling status");
            return StatusCode(500, ApiResponse<RealtimeSchedulingStatusDto>.InternalError("An error occurred while retrieving realtime status."));
        }
    }

    [HttpPost("maintenance/cleanup")]
    public async Task<ActionResult<ApiResponse<MaintenanceResultDto>>> CleanupCompletedJobs([FromBody] CleanupRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var daysToKeep = request?.DaysToKeep ?? 30;
            var cutoffDate = DateTime.UtcNow.AddDays(-daysToKeep);

            _logger.LogInformation("Starting cleanup of completed jobs older than {CutoffDate}", cutoffDate);

            var cleanedCount = await _maintenanceManager.CleanupCompletedJobsAsync(cutoffDate, cancellationToken);

            return Ok(ApiResponse<MaintenanceResultDto>.Ok(new MaintenanceResultDto
            {
                Success = true,
                AffectedCount = cleanedCount,
                Message = $"Successfully cleaned up {cleanedCount} completed jobs older than {daysToKeep} days"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during cleanup of completed jobs");
            return StatusCode(500, ApiResponse<MaintenanceResultDto>.InternalError("An error occurred during cleanup."));
        }
    }

    [HttpPost("maintenance/archive-executions")]
    public async Task<ActionResult<ApiResponse<MaintenanceResultDto>>> ArchiveOldExecutions([FromBody] ArchiveExecutionsRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var maxPerJob = request?.MaxExecutionsPerJob ?? 100;

            _logger.LogInformation("Starting archival of old executions (max {Max} per job)", maxPerJob);

            var archivedCount = await _maintenanceManager.ArchiveOldExecutionsAsync(maxPerJob, cancellationToken);

            return Ok(ApiResponse<MaintenanceResultDto>.Ok(new MaintenanceResultDto
            {
                Success = true,
                AffectedCount = archivedCount,
                Message = $"Successfully archived {archivedCount} old executions"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during execution archival");
            return StatusCode(500, ApiResponse<MaintenanceResultDto>.InternalError("An error occurred during execution archival."));
        }
    }

    [HttpPost("maintenance/optimize-database")]
    public async Task<ActionResult<ApiResponse<MaintenanceResultDto>>> OptimizeDatabase(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting database optimization");

            var success = await _maintenanceManager.OptimizeDatabaseAsync(cancellationToken);

            return Ok(ApiResponse<MaintenanceResultDto>.Ok(new MaintenanceResultDto
            {
                Success = success,
                AffectedCount = 0,
                Message = success ? "Database optimization completed successfully" : "Database optimization completed with warnings"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during database optimization");
            return StatusCode(500, ApiResponse<MaintenanceResultDto>.InternalError("An error occurred during database optimization."));
        }
    }

    [HttpGet("maintenance/health")]
    public async Task<ActionResult<ApiResponse<MaintenanceHealthDto>>> CheckScheduleHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var healthStatus = await _maintenanceManager.CheckScheduleHealthAsync(cancellationToken);

            var isHealthy = healthStatus == ScheduleHealthStatus.Excellent ||
                           healthStatus == ScheduleHealthStatus.Good;

            return Ok(ApiResponse<MaintenanceHealthDto>.Ok(new MaintenanceHealthDto
            {
                IsHealthy = isHealthy,
                Status = healthStatus.ToString(),
                Description = GetHealthDescription(healthStatus),
                CheckedAt = DateTime.UtcNow
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during schedule health check");
            return StatusCode(500, ApiResponse<MaintenanceHealthDto>.InternalError("An error occurred during health check."));
        }
    }

    [HttpPost("maintenance/retry-failed")]
    public async Task<ActionResult<ApiResponse<MaintenanceResultDto>>> RetryFailedJobs([FromBody] RetryFailedRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var maxRetries = request?.MaxRetries ?? 3;

            _logger.LogInformation("Starting retry of failed jobs (max {Retries} attempts)", maxRetries);

            var retriedCount = await _maintenanceManager.RetryFailedJobsAsync(maxRetries, cancellationToken);

            return Ok(ApiResponse<MaintenanceResultDto>.Ok(new MaintenanceResultDto
            {
                Success = true,
                AffectedCount = retriedCount,
                Message = $"Successfully queued {retriedCount} failed jobs for retry"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during failed job retry");
            return StatusCode(500, ApiResponse<MaintenanceResultDto>.InternalError("An error occurred during failed job retry."));
        }
    }

    [HttpPost("maintenance/validate-integrity")]
    public async Task<ActionResult<ApiResponse<MaintenanceResultDto>>> ValidateScheduleIntegrity(CancellationToken cancellationToken = default)
    {
        try
        {
            _logger.LogInformation("Starting schedule integrity validation");

            var isValid = await _maintenanceManager.ValidateScheduleIntegrityAsync(cancellationToken);

            return Ok(ApiResponse<MaintenanceResultDto>.Ok(new MaintenanceResultDto
            {
                Success = isValid,
                AffectedCount = 0,
                Message = isValid ? "Schedule integrity validation passed" : "Schedule integrity validation found issues"
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during schedule integrity validation");
            return StatusCode(500, ApiResponse<MaintenanceResultDto>.InternalError("An error occurred during integrity validation."));
        }
    }

    [HttpGet("maintenance/metrics")]
    public async Task<ActionResult<ApiResponse<MaintenanceMetricsDto>>> GetMaintenanceMetrics(CancellationToken cancellationToken = default)
    {
        try
        {
            var metrics = await _maintenanceManager.GetMaintenanceMetricsAsync(cancellationToken);
            return Ok(ApiResponse<MaintenanceMetricsDto>.Ok(metrics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting maintenance metrics");
            return StatusCode(500, ApiResponse<MaintenanceMetricsDto>.InternalError("An error occurred while retrieving maintenance metrics."));
        }
    }

    private static string GetHealthDescription(ScheduleHealthStatus status)
    {
        return status switch
        {
            ScheduleHealthStatus.Excellent => "All systems operating optimally with no issues detected",
            ScheduleHealthStatus.Good => "System is performing well with minor areas for improvement",
            ScheduleHealthStatus.Fair => "System is operational but performance could be improved",
            ScheduleHealthStatus.Poor => "System has significant issues that should be addressed",
            ScheduleHealthStatus.Warning => "System has warnings that require attention",
            ScheduleHealthStatus.Critical => "System is in critical state and requires immediate attention",
            ScheduleHealthStatus.Failed => "System has failed and requires immediate intervention",
            _ => "Unknown health status"
        };
    }
}
