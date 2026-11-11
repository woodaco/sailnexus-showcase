using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Execution lifecycle — start/complete/fail/retry an execution record on a
/// scheduled job. Narrow split of the old god <c>IScheduleManager</c>
/// (T-0688). Every method here was previously implemented in
/// <c>Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs</c>.
/// </summary>
public interface IScheduleJobExecutionManager
{
    Task<IEnumerable<ScheduledJobExecutionDto>> GetJobExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobExecutionDto>> GetAllExecutionsAsync(int limit = 100, CancellationToken cancellationToken = default);
    Task<ScheduledJobExecutionDto> StartJobExecutionAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task CompleteJobExecutionAsync(int executionId, string? result = null, double? dataQualityScore = null, CancellationToken cancellationToken = default);
    Task FailJobExecutionAsync(int executionId, string errorMessage, double? completionPercentage = null, CancellationToken cancellationToken = default);
    Task<bool> CanRetryJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<ScheduledJobDto> RetryJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
}
