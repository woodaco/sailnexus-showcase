using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;

/// <summary>
/// Pure service for schedule reporting and analytics calculations.
/// No DbContext dependencies - receives all data as parameters.
/// Database operations are handled by ScheduleManager.
/// </summary>
public interface IScheduleReportingService
{
    /// <summary>
    /// Generates schedule analytics from provided data.
    /// </summary>
    ScheduleAnalyticsDto GenerateScheduleAnalytics(
        IEnumerable<ScheduledJobExecution> executions,
        int conflictCount,
        int resolvedConflictCount,
        DateTime startDate,
        DateTime endDate);

    /// <summary>
    /// Generates resource utilization report from provided executions.
    /// </summary>
    IEnumerable<ScraperResourceUtilizationDto> GenerateResourceUtilizationReport(
        IEnumerable<ScheduledJobExecution> executions,
        DateTime startDate,
        DateTime endDate);
    IEnumerable<JobAlertDto> GetScheduleAlerts(
        IEnumerable<ScheduledJob> failedJobs,
        IEnumerable<ScheduledJob> overdueJobs,
        int maxAlerts = 50);

    /// <summary>
    /// Generates system performance snapshot from provided data.
    /// </summary>
    SchedulingSystemPerformanceDto GenerateSystemPerformanceSnapshot(
        int runningJobCount,
        int queuedJobCount,
        IEnumerable<ScheduledJobExecution> recentExecutions);

    /// <summary>
    /// Generates schedule forecast from historical data.
    /// </summary>
    ScheduleForecastDto GenerateScheduleForecast(
        IEnumerable<ScheduledJob> historicalJobs,
        TimeSpan forecastPeriod);

    /// <summary>
    /// Exports schedule data to bytes (CSV format).
    /// </summary>
    byte[] ExportScheduleData(
        IEnumerable<ScheduledJob> jobs,
        string format = "csv");

    double CalculateResourceUtilization(
        IEnumerable<ScheduledJobExecution> executions,
        DateTime startDate,
        DateTime endDate);

    /// <summary>
    /// Generates capacity planning report from provided data.
    /// </summary>
    CapacityPlanningDto GenerateCapacityPlanningReport(
        int currentJobCount,
        int totalJobCount,
        DateTime planningHorizon);
}
