using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Long-form reporting endpoints — analytics report generation,
/// resource-utilization reports, system performance snapshots,
/// forecasting, exports, and capacity-planning. Live read-only
/// dashboards live in <see cref="ScheduleAnalyticsController"/>.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule/reporting")]
public class ScheduleReportingController : ControllerBase
{
    private readonly IScheduleReportingManager _reportingManager;
    private readonly ILogger<ScheduleReportingController> _logger;

    public ScheduleReportingController(
        IScheduleReportingManager reportingManager,
        ILogger<ScheduleReportingController> logger)
    {
        _reportingManager = reportingManager;
        _logger = logger;
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<ApiResponse<ScheduleAnalyticsDto>>> GenerateScheduleAnalytics(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var end = endDate ?? DateTime.UtcNow;
            var start = startDate ?? end.AddDays(-7);

            var analytics = await _reportingManager.GenerateScheduleAnalyticsAsync(start, end, cancellationToken);
            return Ok(ApiResponse<ScheduleAnalyticsDto>.Ok(analytics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating schedule analytics");
            return StatusCode(500, ApiResponse<ScheduleAnalyticsDto>.InternalError("An error occurred while generating analytics."));
        }
    }

    [HttpGet("resource-utilization")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScraperResourceUtilizationDto>>>> GetResourceUtilizationReport(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var end = endDate ?? DateTime.UtcNow;
            var start = startDate ?? end.AddDays(-7);

            var utilization = await _reportingManager.GetResourceUtilizationReportAsync(start, end, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScraperResourceUtilizationDto>>.Ok(utilization.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting resource utilization report");
            return StatusCode(500, ApiResponse<PagedResult<ScraperResourceUtilizationDto>>.InternalError("An error occurred while retrieving resource utilization."));
        }
    }

    [HttpGet("alerts")]
    public async Task<ActionResult<ApiResponse<PagedResult<JobAlertDto>>>> GetScheduleAlerts(
        [FromQuery] int maxAlerts = 50,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var alerts = await _reportingManager.GetScheduleAlertsAsync(maxAlerts, cancellationToken);
            return Ok(ApiResponse<PagedResult<JobAlertDto>>.Ok(alerts.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting schedule alerts");
            return StatusCode(500, ApiResponse<PagedResult<JobAlertDto>>.InternalError("An error occurred while retrieving alerts."));
        }
    }

    [HttpGet("performance")]
    public async Task<ActionResult<ApiResponse<SchedulingSystemPerformanceDto>>> GetSystemPerformanceSnapshot(CancellationToken cancellationToken = default)
    {
        try
        {
            var performance = await _reportingManager.GetSystemPerformanceSnapshotAsync(cancellationToken);
            return Ok(ApiResponse<SchedulingSystemPerformanceDto>.Ok(performance));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system performance snapshot");
            return StatusCode(500, ApiResponse<SchedulingSystemPerformanceDto>.InternalError("An error occurred while retrieving performance data."));
        }
    }

    [HttpGet("forecast")]
    public async Task<ActionResult<ApiResponse<ScheduleForecastDto>>> GenerateScheduleForecast([FromQuery] int forecastDays = 7,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var forecastPeriod = TimeSpan.FromDays(forecastDays);
            var forecast = await _reportingManager.GenerateScheduleForecastAsync(forecastPeriod, cancellationToken);
            return Ok(ApiResponse<ScheduleForecastDto>.Ok(forecast));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating schedule forecast");
            return StatusCode(500, ApiResponse<ScheduleForecastDto>.InternalError("An error occurred while generating forecast."));
        }
    }

    [HttpGet("export")]
    public async Task<IActionResult> ExportScheduleData(
        [FromQuery] DateTime? startDate = null,
        [FromQuery] DateTime? endDate = null,
        [FromQuery] ExportFormat format = ExportFormat.Csv,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var end = endDate ?? DateTime.UtcNow;
            var start = startDate ?? end.AddDays(-30);

            var data = await _reportingManager.ExportScheduleDataAsync(start, end, format.ToLowerString(), cancellationToken);

            var contentType = format == ExportFormat.Json
                ? "application/json"
                : "text/csv";
            var fileName = $"schedule-export-{start:yyyyMMdd}-{end:yyyyMMdd}.{format.ToLowerString()}";

            return File(data, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting schedule data");
            return StatusCode(500, ApiResponse<object>.InternalError("An error occurred while exporting data."));
        }
    }

    [HttpGet("capacity-planning")]
    public async Task<ActionResult<ApiResponse<CapacityPlanningDto>>> GenerateCapacityPlanningReport([FromQuery] int planningDays = 30,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var planningHorizon = DateTime.UtcNow.AddDays(planningDays);
            var report = await _reportingManager.GenerateCapacityPlanningReportAsync(planningHorizon, cancellationToken);
            return Ok(ApiResponse<CapacityPlanningDto>.Ok(report));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating capacity planning report");
            return StatusCode(500, ApiResponse<CapacityPlanningDto>.InternalError("An error occurred while generating capacity report."));
        }
    }
}
