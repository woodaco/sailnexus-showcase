using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Scheduling;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Configuration;
using SailNexus.Models.Enums;
using SailNexus.Models.Scheduling;

namespace SailNexus.Controllers.Scheduling;

/// <summary>
/// Schedule analytics, dashboards, statistics, optimization, and live
/// health/capacity queries. Read-only over the schedule subsystem. Heavy
/// long-form reports live in <see cref="ScheduleReportingController"/>;
/// raw maintenance metrics live in <see cref="ScheduleMaintenanceController"/>.
/// </summary>
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
[ApiController]
[Route("api/admin/schedule")]
public class ScheduleAnalyticsController : ControllerBase
{
    private readonly IScheduleAnalyticsManager _analyticsManager;
    private readonly IScheduleOptimizationManager _optimizationManager;
    private readonly IScheduleHealthManager _healthManager;
    private readonly ILogger<ScheduleAnalyticsController> _logger;

    public ScheduleAnalyticsController(
        IScheduleAnalyticsManager analyticsManager,
        IScheduleOptimizationManager optimizationManager,
        IScheduleHealthManager healthManager,
        ILogger<ScheduleAnalyticsController> logger)
    {
        _analyticsManager = analyticsManager;
        _optimizationManager = optimizationManager;
        _healthManager = healthManager;
        _logger = logger;
    }

    [HttpGet("analytics")]
    public async Task<ActionResult<ApiResponse<ScheduleAnalyticsDto>>> GetAnalytics([FromQuery] DateTime? fromDate = null, [FromQuery] DateTime? toDate = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var analytics = await _analyticsManager.GetAnalyticsAsync(fromDate, toDate, cancellationToken);
            return Ok(ApiResponse<ScheduleAnalyticsDto>.Ok(analytics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting analytics");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving analytics.", "ANALYTICS_FAILED"));
        }
    }

    [HttpPost("analytics/generate")]
    public async Task<ActionResult<ApiResponse<ScheduleAnalyticsDto>>> GenerateAnalyticsReport([FromBody] GenerateAnalyticsRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var analytics = await _analyticsManager.GenerateAnalyticsReportAsync(request.FromDate, request.ToDate, cancellationToken);
            return Ok(ApiResponse<ScheduleAnalyticsDto>.Ok(analytics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating analytics report");
            return StatusCode(500, ApiResponse<ScheduleAnalyticsDto>.InternalError("An error occurred while generating analytics report."));
        }
    }

    [HttpGet("statistics")]
    public async Task<ActionResult<ApiResponse<DTOs.Scheduling.ScheduleStatisticsDto>>> GetStatistics(CancellationToken cancellationToken = default)
    {
        try
        {
            var statistics = await _analyticsManager.GetScheduleStatisticsAsync(cancellationToken);
            return Ok(ApiResponse<DTOs.Scheduling.ScheduleStatisticsDto>.Ok(statistics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting statistics");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving statistics.", "STATISTICS_FAILED"));
        }
    }

    [HttpGet("metrics")]
    public async Task<ActionResult<ApiResponse<SchedulePerformanceMetricsDto>>> GetPerformanceMetrics([FromQuery] int? jobId = null,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var metrics = await _analyticsManager.GetPerformanceMetricsAsync(jobId, cancellationToken);
            return Ok(ApiResponse<SchedulePerformanceMetricsDto>.Ok(metrics));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting performance metrics");
            return StatusCode(500, ApiResponse<SchedulePerformanceMetricsDto>.InternalError("An error occurred while retrieving performance metrics."));
        }
    }

    [HttpGet("jobs/top-performing")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetTopPerformingJobs(
        [FromQuery] int count = 10,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var jobs = await _analyticsManager.GetTopPerformingJobsAsync(count, cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(jobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting top performing jobs");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving top performing jobs."));
        }
    }

    [HttpGet("jobs/problems")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetProblemJobs(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var jobs = await _analyticsManager.GetProblemJobsAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(jobs.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting problem jobs");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving problem jobs."));
        }
    }

    [HttpGet("optimization/suggestions")]
    public async Task<ActionResult<ApiResponse<PagedResult<string>>>> GetOptimizationSuggestions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var suggestions = await _analyticsManager.GetOptimizationSuggestionsAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<string>>.Ok(suggestions.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting optimization suggestions");
            return StatusCode(500, ApiResponse<PagedResult<string>>.InternalError("An error occurred while retrieving optimization suggestions."));
        }
    }

    [HttpGet("optimization/resource-utilization")]
    public async Task<ActionResult<ApiResponse<Dictionary<string, decimal>>>> GetResourceUtilization(CancellationToken cancellationToken = default)
    {
        try
        {
            var utilization = await _analyticsManager.GetResourceUtilizationAsync(cancellationToken);
            return Ok(ApiResponse<Dictionary<string, decimal>>.Ok(utilization));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting resource utilization");
            return StatusCode(500, ApiResponse<Dictionary<string, decimal>>.InternalError("An error occurred while retrieving resource utilization."));
        }
    }

    [HttpPost("optimization/optimize")]
    public async Task<ActionResult<ApiResponse<bool>>> OptimizeSchedule([FromBody] OptimizeScheduleRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var optimized = await _optimizationManager.OptimizeScheduleAsync(request.FromDate, request.ToDate, cancellationToken);
            return Ok(ApiResponse<bool>.Ok(optimized));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error optimizing schedule");
            return StatusCode(500, ApiResponse<bool>.InternalError("An error occurred while optimizing schedule."));
        }
    }

    [HttpGet("optimization/reschedule-suggestions")]
    public async Task<ActionResult<ApiResponse<PagedResult<ScheduledJobDto>>>> GetReschedulingSuggestions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 50,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var suggestions = await _optimizationManager.GetSuggestedReschedulingAsync(cancellationToken);
            return Ok(ApiResponse<PagedResult<ScheduledJobDto>>.Ok(suggestions.ToPagedResult(page, pageSize)));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting rescheduling suggestions");
            return StatusCode(500, ApiResponse<PagedResult<ScheduledJobDto>>.InternalError("An error occurred while retrieving rescheduling suggestions."));
        }
    }

    [HttpGet("health")]
    public async Task<ActionResult<ApiResponse<ScheduleHealthStatus>>> GetScheduleHealth(CancellationToken cancellationToken = default)
    {
        try
        {
            var health = await _healthManager.GetScheduleHealthAsync(cancellationToken);
            return Ok(ApiResponse<ScheduleHealthStatus>.Ok(health));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting schedule health");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving schedule health.", "HEALTH_FAILED"));
        }
    }

    [HttpGet("dashboard")]
    public async Task<ActionResult<ApiResponse<ScheduleDashboardData>>> GetDashboard(CancellationToken cancellationToken = default)
    {
        try
        {
            var dashboard = await _healthManager.GetDashboardDataAsync(cancellationToken);
            return Ok(ApiResponse<ScheduleDashboardData>.Ok(dashboard));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting schedule dashboard");
            return StatusCode(500, ApiResponse<object>.Fail("An error occurred while retrieving dashboard data.", "DASHBOARD_FAILED"));
        }
    }

    [HttpGet("capacity")]
    public async Task<ActionResult<ApiResponse<SystemCapacityDto>>> GetSystemCapacity(CancellationToken cancellationToken = default)
    {
        try
        {
            var capacity = await _healthManager.GetSystemCapacityAsync(cancellationToken);
            return Ok(ApiResponse<SystemCapacityDto>.Ok(capacity));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting system capacity");
            return StatusCode(500, ApiResponse<SystemCapacityDto>.InternalError("An error occurred while retrieving system capacity."));
        }
    }
}
