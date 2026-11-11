using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Conflict detection + resolution for scheduled jobs. Narrow split of the
/// old god <c>IScheduleManager</c> (T-0688). Every method here was previously
/// implemented in <c>Managers/Concrete/Schedule/ScheduleManager.Conflicts.cs</c>.
/// </summary>
public interface IScheduleConflictManager
{
    Task<IEnumerable<ScheduleConflictDto>> GetConflictsAsync(bool includeResolved = false, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflictDto>> GetConflictsForJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflictDto>> DetectConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<bool> HasConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task ResolveConflictAsync(int conflictId, string resolutionMethod, string? notes = null, CancellationToken cancellationToken = default);
    Task<bool> AutoResolveConflictsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
}
