using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Maintenance operations the admin maintenance tab and the
/// <see cref="Services.Scheduling.SystemJobExecutorService"/> dispatch — DB
/// cleanup, execution archival, integrity validation, etc. Narrow split of
/// the old god <c>IScheduleManager</c> (T-0688). Methods here were
/// previously implemented in
/// <c>Managers/Concrete/Schedule/ScheduleManager.Health.cs</c> and
/// <c>ScheduleManager.JobControl.cs</c>'s <c>CleanupCompletedJobsAsync</c>.
/// </summary>
public interface IScheduleMaintenanceManager
{
    Task<int> CleanupCompletedJobsAsync(DateTime cutoffDate, CancellationToken cancellationToken = default);
    Task<int> ArchiveOldExecutionsAsync(int maxExecutionsPerJob = 100, CancellationToken cancellationToken = default);
    Task<bool> OptimizeDatabaseAsync(CancellationToken cancellationToken = default);
    Task<ScheduleHealthStatus> CheckScheduleHealthAsync(CancellationToken cancellationToken = default);
    Task<int> RetryFailedJobsAsync(int maxRetries = 10, CancellationToken cancellationToken = default);
    Task<bool> ValidateScheduleIntegrityAsync(CancellationToken cancellationToken = default);
    Task<MaintenanceMetricsDto> GetMaintenanceMetricsAsync(CancellationToken cancellationToken = default);
}
