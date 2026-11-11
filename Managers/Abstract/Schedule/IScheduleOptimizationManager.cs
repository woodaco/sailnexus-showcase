using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Engine-driven schedule optimization. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Methods here were previously implemented
/// in <c>Managers/Concrete/Schedule/ScheduleManager.Dashboard.cs</c>.
/// </summary>
public interface IScheduleOptimizationManager
{
    Task<bool> OptimizeScheduleAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetSuggestedReschedulingAsync(CancellationToken cancellationToken = default);
}
