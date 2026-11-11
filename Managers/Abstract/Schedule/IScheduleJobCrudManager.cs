using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Core CRUD for <see cref="ScheduledJob"/> rows. Narrow split of the old
/// god <c>IScheduleManager</c> (T-0688) — every method here was previously
/// implemented in <c>Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs</c>.
/// </summary>
public interface IScheduleJobCrudManager
{
    Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsAsync(CancellationToken cancellationToken = default);
    Task<ScheduledJobDto> GetScheduledJobAsync(int id, CancellationToken cancellationToken = default);
    Task<ScheduledJob> CreateScheduledJobAsync(ScheduledJob scheduledJob, CancellationToken cancellationToken = default);
    Task UpdateScheduledJobAsync(int id, ScheduledJob scheduledJob, CancellationToken cancellationToken = default);
    Task DeleteScheduledJobAsync(int id, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsAsync(int? userId = null, JobStatus? status = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<ScheduledJobDto> CreateScheduledJobAsync(ScheduledJobCreateDto createDto, CancellationToken cancellationToken = default);
    Task UpdateScheduledJobAsync(int id, ScheduledJobUpdateDto updateDto, CancellationToken cancellationToken = default);
}
