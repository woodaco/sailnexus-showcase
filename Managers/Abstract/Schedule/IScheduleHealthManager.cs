using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Schedule-wide health, system capacity, and the admin-dashboard
/// composite. Narrow split of the old god <c>IScheduleManager</c> (T-0688).
/// Every method here was previously implemented in
/// <c>Managers/Concrete/Schedule/ScheduleManager.Dashboard.cs</c>.
/// </summary>
public interface IScheduleHealthManager
{
    Task<ScheduleHealthStatus> GetScheduleHealthAsync(CancellationToken cancellationToken = default);
    Task<SystemCapacityDto> GetSystemCapacityAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsRequiringAttentionAsync(CancellationToken cancellationToken = default);
    Task<ScheduleDashboardData> GetDashboardDataAsync(CancellationToken cancellationToken = default);
}
