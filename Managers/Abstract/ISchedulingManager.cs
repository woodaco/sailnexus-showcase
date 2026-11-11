using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract;

public interface ISchedulingManager
{
    Task<ScheduleValidationResultDto> ValidateScheduleAsync(int scraperId, string cronExpression, string? timeZone = null);
    Task<List<ScheduleConflictDto>> DetectConflictsAsync(int scraperId, string cronExpression, string? timeZone = null, CancellationToken cancellationToken = default);
    Task<List<DateTime>> GetNextExecutionTimesAsync(string cronExpression, string? timeZone = null, int count = 10);
    Task<List<ScheduledExecutionDto>> GetScheduledExecutionsAsync(DateTime startDate, DateTime endDate, string? timeZone = null, CancellationToken cancellationToken = default);
    Task<bool> UpdateScheduleAsync(int scraperId, ScheduleRequest request, CancellationToken cancellationToken = default);
    Task<ScheduleOptimizationSuggestionDto> GetOptimizationSuggestionsAsync(List<int> scraperIds, CancellationToken cancellationToken = default);
}
