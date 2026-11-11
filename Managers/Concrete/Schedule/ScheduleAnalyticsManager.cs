using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Analytics, performance metrics, and optimization suggestions over the
/// scheduled-job population (god-class split, T-0688 — formerly
/// <c>ScheduleManager.Analytics.cs</c>).
/// </summary>
public class ScheduleAnalyticsManager : IScheduleAnalyticsManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly ILogger<ScheduleAnalyticsManager> _logger;

    public ScheduleAnalyticsManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        ILogger<ScheduleAnalyticsManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _logger = logger;
    }

    public async Task<ScheduleAnalyticsDto> GetAnalyticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting schedule analytics from {FromDate} to {ToDate}", fromDate, toDate);

        var analytics = await _scheduleRepository.GetLatestAnalyticsAsync(fromDate, toDate);
        if (analytics != null)
        {
            return ScheduleMapping.MapAnalyticsToDto(analytics);
        }

        // Generate new analytics if none exist
        return await GenerateAnalyticsReportAsync(
            fromDate ?? DateTime.UtcNow.AddDays(-30),
            toDate ?? DateTime.UtcNow,
            cancellationToken);
    }

    public async Task<ScheduleAnalyticsDto> GenerateAnalyticsReportAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Generating analytics report from {FromDate} to {ToDate}", fromDate, toDate);

        var jobs = await _scheduleRepository.GetJobsByDateRangeAsync(fromDate, toDate);
        var executions = new List<ScheduledJobExecution>();
        var conflicts = await _scheduleRepository.GetConflictsAsync(true);

        // Gather all executions for the period
        foreach (var job in jobs)
        {
            var jobExecutions = await _scheduleRepository.GetJobExecutionsAsync(job.Id);
            executions.AddRange(jobExecutions.Where(e =>
                e.StartedAt >= fromDate && e.StartedAt <= toDate));
        }

        // Use engine to generate analytics
        var analytics = await _scheduleEngine.GenerateScheduleAnalyticsAsync(
            jobs, executions, conflicts.Where(c => c.DetectedDate >= fromDate && c.DetectedDate <= toDate),
            fromDate, toDate);

        // Store the analytics
        await _scheduleRepository.CreateAnalyticsAsync(analytics);

        _logger.LogInformation("Generated analytics report with {JobCount} jobs and {ExecutionCount} executions",
            jobs.Count(), executions.Count);

        return ScheduleMapping.MapAnalyticsToDto(analytics);
    }

    public async Task<ScheduleStatisticsDto> GetScheduleStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await GetAllActiveJobsAsync();
        return await _scheduleEngine.CalculateScheduleStatisticsAsync(jobs);
    }

    public async Task<SchedulePerformanceMetricsDto> GetPerformanceMetricsAsync(int? scheduledJobId = null, CancellationToken cancellationToken = default)
    {
        IEnumerable<ScheduledJob> jobs;
        IEnumerable<ScheduledJobExecution> executions = new List<ScheduledJobExecution>();

        if (scheduledJobId.HasValue)
        {
            var job = await _scheduleRepository.GetByIdAsync(scheduledJobId.Value);
            if (job == null) return new SchedulePerformanceMetricsDto();

            jobs = new[] { job };
            executions = await _scheduleRepository.GetJobExecutionsAsync(scheduledJobId.Value);
        }
        else
        {
            jobs = await GetAllActiveJobsAsync();
            foreach (var job in jobs)
            {
                var jobExecutions = await _scheduleRepository.GetJobExecutionsAsync(job.Id);
                executions = executions.Concat(jobExecutions);
            }
        }

        var metrics = await _scheduleEngine.CalculatePerformanceMetricsAsync(jobs, executions);
        return new SchedulePerformanceMetricsDto
        {
            OverallSuccessRate = metrics.GetValueOrDefault("OverallSuccessRate", 0),
            AverageExecutionTime = metrics.GetValueOrDefault("AverageExecutionTime", 0),
            TotalExecutions = metrics.GetValueOrDefault("TotalExecutions", 0),
            SuccessfulExecutions = metrics.GetValueOrDefault("SuccessfulExecutions", 0),
            FailedExecutions = metrics.GetValueOrDefault("FailedExecutions", 0),
            AverageDuration = metrics.GetValueOrDefault("AverageDuration", 0),
            MinDuration = metrics.GetValueOrDefault("MinDuration", 0),
            MaxDuration = metrics.GetValueOrDefault("MaxDuration", 0),
            MedianDuration = metrics.GetValueOrDefault("MedianDuration", 0),
            StandardDeviation = metrics.GetValueOrDefault("StandardDeviation", 0)
        };
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetTopPerformingJobsAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        var jobs = await _scheduleRepository.GetTopPerformingJobsAsync(count);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetProblemJobsAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _scheduleRepository.GetProblemJobsAsync();
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<string>> GetOptimizationSuggestionsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting optimization suggestions");

        var jobs = await GetAllActiveJobsAsync();
        var executions = new List<ScheduledJobExecution>();

        foreach (var job in jobs.Take(100)) // Limit for performance
        {
            var jobExecutions = await _scheduleRepository.GetJobExecutionsAsync(job.Id);
            executions.AddRange(jobExecutions.Take(50)); // Recent executions only
        }

        return await _scheduleEngine.GenerateOptimizationSuggestionsAsync(jobs, executions);
    }

    public async Task<Dictionary<string, decimal>> GetResourceUtilizationAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await GetAllActiveJobsAsync();
        var utilizationData = await _scheduleEngine.CalculateScraperResourceUtilizationAsync(jobs);

        return utilizationData.ToDictionary(
            kvp => kvp.Key.ToString(),
            kvp => (decimal)kvp.Value);
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
