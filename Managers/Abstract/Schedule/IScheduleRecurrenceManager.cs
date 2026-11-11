using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Recurrence configuration + cron preview/validation. Narrow split of the
/// old god <c>IScheduleManager</c> (T-0688). Every method here was previously
/// implemented in <c>Managers/Concrete/Schedule/ScheduleManager.Conflicts.cs</c>
/// (the "RECURRENCE AND SCHEDULING" section).
/// </summary>
public interface IScheduleRecurrenceManager
{
    Task<DateTime?> GetNextScheduledTimeAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task UpdateRecurrenceAsync(int scheduledJobId, RecurrenceType type, string? cronExpression = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsScheduledForDateAsync(DateTime date, CancellationToken cancellationToken = default);
    Task<bool> ValidateCronExpressionAsync(string cronExpression, CancellationToken cancellationToken = default);
    Task<IEnumerable<DateTime>> GetNextOccurrencesAsync(string cronExpression, int count, DateTime? startFrom = null, CancellationToken cancellationToken = default);
}
