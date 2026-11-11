namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Pause/resume/cancel/stop/reset controls on running jobs and executions,
/// plus the global success-rate recalc. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Methods here were previously implemented
/// in <c>ScheduleManager.JobControl.cs</c> and
/// <c>ScheduleManager.Maintenance.cs</c>'s <c>RecalculateSuccessRatesAsync</c>.
/// </summary>
public interface IScheduleJobControlManager
{
    Task<bool> PauseJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<bool> ResumeJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<bool> CancelJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<bool> StopJobExecutionAsync(int executionId, string? reason = null, CancellationToken cancellationToken = default);
    Task<int> ClearStaleExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<int> ResetAllStuckJobsAsync(CancellationToken cancellationToken = default);
    Task RecalculateSuccessRatesAsync(CancellationToken cancellationToken = default);
}
