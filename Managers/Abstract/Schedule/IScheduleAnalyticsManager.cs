using SailNexus.DTOs.Scheduling;

namespace SailNexus.Managers.Abstract.Schedule;

/// <summary>
/// Analytics, performance metrics, and optimization suggestions over the
/// scheduled-job population. Narrow split of the old god
/// <c>IScheduleManager</c> (T-0688). Every method here was previously
/// implemented in <c>Managers/Concrete/Schedule/ScheduleManager.Analytics.cs</c>.
/// </summary>
public interface IScheduleAnalyticsManager
{
    Task<ScheduleAnalyticsDto> GetAnalyticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<ScheduleAnalyticsDto> GenerateAnalyticsReportAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);
    Task<ScheduleStatisticsDto> GetScheduleStatisticsAsync(CancellationToken cancellationToken = default);
    Task<SchedulePerformanceMetricsDto> GetPerformanceMetricsAsync(int? scheduledJobId = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetTopPerformingJobsAsync(int count = 10, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobDto>> GetProblemJobsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<string>> GetOptimizationSuggestionsAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, decimal>> GetResourceUtilizationAsync(CancellationToken cancellationToken = default);
}
