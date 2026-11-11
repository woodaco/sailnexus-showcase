using SailNexus.Models.Scheduling;

namespace SailNexus.Services.Scheduling;
public interface ISystemJobExecutorService
{
    Task<bool> ExecuteSystemJobAsync(SystemJobType systemJobType, string? parameters = null, CancellationToken cancellationToken = default);
    string GetDefaultCronExpression(SystemJobType systemJobType);
    string GetDefaultDescription(SystemJobType systemJobType);
    string GetDefaultJobName(SystemJobType systemJobType);
    JobPriority GetDefaultPriority(SystemJobType systemJobType);
    int GetEstimatedDurationMinutes(SystemJobType systemJobType);
}
