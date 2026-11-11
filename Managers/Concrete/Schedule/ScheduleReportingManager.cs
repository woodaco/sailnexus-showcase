using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Reporting surface for the admin reporting tab and
/// <see cref="SystemJobExecutorService"/>'s analytics + capacity-planning
/// system jobs (god-class split, T-0688 — formerly
/// <c>ScheduleManager.Reports.cs</c> and
/// <c>ScheduleManager.Health.cs</c>'s <c>GenerateScheduleAnalyticsAsync</c>).
/// Manager handles I/O, delegates calculation to
/// <see cref="IScheduleReportingService"/>.
/// </summary>
public class ScheduleReportingManager : IScheduleReportingManager
{
    private readonly SailboatNexusContext _context;
    private readonly IScheduleReportingService _scheduleReportingService;
    private readonly ILogger<ScheduleReportingManager> _logger;

    public ScheduleReportingManager(
        SailboatNexusContext context,
        IScheduleReportingService scheduleReportingService,
        ILogger<ScheduleReportingManager> logger)
    {
        _context = context;
        _scheduleReportingService = scheduleReportingService;
        _logger = logger;
    }

    public async Task<ScheduleAnalyticsDto> GenerateScheduleAnalyticsAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating schedule analytics from {StartDate} to {EndDate}", startDate, endDate);

        // Get executions from database
        var executions = await _context.ScheduledJobExecutions
            .Where(e => e.StartedAt >= startDate && e.StartedAt <= endDate)
            .ToListAsync(cancellationToken);

        // Get conflict counts
        var conflictCount = await _context.ScheduleConflicts
            .Where(c => c.DetectedDate >= startDate && c.DetectedDate <= endDate)
            .CountAsync(cancellationToken);

        var resolvedConflictCount = await _context.ScheduleConflicts
            .Where(c => c.DetectedDate >= startDate && c.DetectedDate <= endDate && c.IsResolved)
            .CountAsync(cancellationToken);

        // Use pure reporting service for analytics generation
        return _scheduleReportingService.GenerateScheduleAnalytics(executions, conflictCount, resolvedConflictCount, startDate, endDate);
    }

    public async Task<IEnumerable<ScraperResourceUtilizationDto>> GetResourceUtilizationReportAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting resource utilization report from {StartDate} to {EndDate}", startDate, endDate);

        // Get executions from database
        var executions = await _context.ScheduledJobExecutions
            .Include(e => e.ScheduledJob)
            .ThenInclude(j => j!.ScraperConfiguration)
            .Where(e => e.StartedAt >= startDate && e.StartedAt <= endDate)
            .ToListAsync(cancellationToken);

        // Use pure reporting service for utilization report
        return _scheduleReportingService.GenerateResourceUtilizationReport(executions, startDate, endDate);
    }

    public async Task<IEnumerable<JobAlertDto>> GetScheduleAlertsAsync(int maxAlerts = 50, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting schedule alerts (max {MaxAlerts})", maxAlerts);

        // Get failed jobs from database
        var failedJobs = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Failed)
            .OrderByDescending(j => j.LastFailureTime)
            .Take(maxAlerts / 2)
            .ToListAsync(cancellationToken);

        // Get overdue jobs from database
        var overdueJobs = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Scheduled && j.ScheduledTime < DateTime.UtcNow)
            .OrderBy(j => j.ScheduledTime)
            .Take(maxAlerts / 2)
            .ToListAsync(cancellationToken);

        // Use pure reporting service to generate alerts
        return _scheduleReportingService.GetScheduleAlerts(failedJobs, overdueJobs, maxAlerts);
    }

    public async Task<SchedulingSystemPerformanceDto> GetSystemPerformanceSnapshotAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting system performance snapshot");

        // Get counts from database
        var runningJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Running)
            .CountAsync(cancellationToken);

        var queuedJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Scheduled)
            .CountAsync(cancellationToken);

        // Get recent executions
        var recentExecutions = await _context.ScheduledJobExecutions
            .Where(e => e.StartedAt >= DateTime.UtcNow.AddHours(-1))
            .ToListAsync(cancellationToken);

        // Use pure reporting service to generate snapshot
        return _scheduleReportingService.GenerateSystemPerformanceSnapshot(runningJobCount, queuedJobCount, recentExecutions);
    }

    public async Task<ScheduleForecastDto> GenerateScheduleForecastAsync(TimeSpan forecastPeriod, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating schedule forecast for {ForecastDays} days", forecastPeriod.TotalDays);

        // Get historical jobs from database
        var historicalJobs = await _context.ScheduledJobs
            .Where(j => !j.IsArchived)
            .ToListAsync(cancellationToken);

        // Use pure reporting service to generate forecast
        return _scheduleReportingService.GenerateScheduleForecast(historicalJobs, forecastPeriod);
    }

    public async Task<byte[]> ExportScheduleDataAsync(DateTime startDate, DateTime endDate, string format = "csv", CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Exporting schedule data from {StartDate} to {EndDate} as {Format}", startDate, endDate, format);

        // Get jobs from database
        var jobs = await _context.ScheduledJobs
            .Where(j => j.CreatedAt >= startDate && j.CreatedAt <= endDate)
            .ToListAsync(cancellationToken);

        // Use pure reporting service to export data
        return _scheduleReportingService.ExportScheduleData(jobs, format);
    }

    public async Task<CapacityPlanningDto> GenerateCapacityPlanningReportAsync(DateTime planningHorizon, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Generating capacity planning report for horizon {PlanningHorizon}", planningHorizon);

        // Get job counts from database
        var currentJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived && j.Status == JobStatus.Running)
            .CountAsync(cancellationToken);

        var totalJobCount = await _context.ScheduledJobs
            .Where(j => !j.IsArchived)
            .CountAsync(cancellationToken);

        // Use pure reporting service to generate capacity planning report
        return _scheduleReportingService.GenerateCapacityPlanningReport(currentJobCount, totalJobCount, planningHorizon);
    }
}
