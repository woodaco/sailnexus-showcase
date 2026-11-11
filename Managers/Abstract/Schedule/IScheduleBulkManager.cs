using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Bulk operations and template-driven import / JSON export of jobs. Narrow
/// split of the old god <c>IScheduleManager</c> (T-0688). Methods here were
/// previously implemented in
/// <c>Managers/Concrete/Schedule/ScheduleManager.Dashboard.cs</c>.
/// </summary>
public interface IScheduleBulkManager
{
    Task BulkUpdateJobsAsync(IEnumerable<int> jobIds, JobStatus? status = null, JobPriority? priority = null, CancellationToken cancellationToken = default);
    Task BulkDeleteJobsAsync(IEnumerable<int> jobIds, CancellationToken cancellationToken = default);
    Task BulkRescheduleJobsAsync(IEnumerable<int> jobIds, TimeSpan offset, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> ImportJobsFromTemplateAsync(int templateId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<string> ExportScheduleAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
}
