using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Reporting surface for the admin reporting tab and the
/// <see cref="Services.Scheduling.SystemJobExecutorService"/>'s analytics +
/// capacity-planning system jobs. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Methods here were previously
/// implemented in <c>ScheduleManager.Reports.cs</c> and
/// <c>ScheduleManager.Health.cs</c>'s <c>GenerateScheduleAnalyticsAsync</c>.
/// </summary>
public interface IScheduleReportingManager
{
    Task<ScheduleAnalyticsDto> GenerateScheduleAnalyticsAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScraperResourceUtilizationDto>> GetResourceUtilizationReportAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<JobAlertDto>> GetScheduleAlertsAsync(int maxAlerts = 50, CancellationToken cancellationToken = default);
    Task<SchedulingSystemPerformanceDto> GetSystemPerformanceSnapshotAsync(CancellationToken cancellationToken = default);
    Task<ScheduleForecastDto> GenerateScheduleForecastAsync(TimeSpan forecastPeriod, CancellationToken cancellationToken = default);
    Task<byte[]> ExportScheduleDataAsync(DateTime startDate, DateTime endDate, string format = "csv", CancellationToken cancellationToken = default);
    Task<CapacityPlanningDto> GenerateCapacityPlanningReportAsync(DateTime planningHorizon, CancellationToken cancellationToken = default);
}
