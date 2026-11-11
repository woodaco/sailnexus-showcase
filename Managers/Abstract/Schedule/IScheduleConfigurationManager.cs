using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Scheduling configuration (concurrency / load-balancing strategy) and
/// realtime scheduler status snapshot. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Methods here were previously implemented
/// in <c>Managers/Concrete/Schedule/ScheduleManager.Configuration.cs</c>.
/// </summary>
public interface IScheduleConfigurationManager
{
    Task<SchedulingConfigurationDto> GetSchedulingConfigurationAsync(CancellationToken cancellationToken = default);
    Task<SchedulingConfigurationDto> UpdateSchedulingConfigurationAsync(UpdateSchedulingConfigRequest request, CancellationToken cancellationToken = default);
    Task<RealtimeSchedulingStatusDto> GetRealtimeStatusAsync(CancellationToken cancellationToken = default);
}
