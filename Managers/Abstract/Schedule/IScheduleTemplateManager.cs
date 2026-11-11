using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Schedule template CRUD + job instantiation. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Every method here was previously
/// implemented in <c>Managers/Concrete/Schedule/ScheduleManager.Templates.cs</c>.
/// </summary>
public interface IScheduleTemplateManager
{
    Task<IEnumerable<ScheduleTemplateDto>> GetTemplatesAsync(bool includeSystem = true, CancellationToken cancellationToken = default);
    Task<ScheduleTemplateDto> GetTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<ScheduleTemplateDto> CreateTemplateAsync(ScheduleTemplateDto template, CancellationToken cancellationToken = default);
    Task UpdateTemplateAsync(int id, ScheduleTemplateDto template, CancellationToken cancellationToken = default);
    Task DeleteTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<ScheduledJobDto> CreateJobFromTemplateAsync(int templateId, ScheduledJobCreateDto overrides, CancellationToken cancellationToken = default);
}
