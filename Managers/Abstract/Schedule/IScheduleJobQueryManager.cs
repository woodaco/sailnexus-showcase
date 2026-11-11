using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Read-only queries over the scheduled-job collection — list scrapers and
/// filtered job views. Narrow split of the old god <c>IScheduleManager</c>
/// (T-0688). Every method here was previously implemented in
/// <c>Managers/Concrete/Schedule/ScheduleManager.JobCrud.cs</c>.
/// </summary>
public interface IScheduleJobQueryManager
{
    Task<IEnumerable<ScraperConfiguration>> GetScrapersAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsByScraperAsync(int scraperConfigurationId, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsByPriorityAsync(JobPriority priority, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetRecurringJobsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetOverdueJobsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetJobsByUserAsync(int userId, CancellationToken cancellationToken = default);
}
