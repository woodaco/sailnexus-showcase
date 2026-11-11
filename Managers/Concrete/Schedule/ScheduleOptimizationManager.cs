using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Engine-driven schedule optimization (god-class split, T-0688 — formerly
/// the top of <c>ScheduleManager.Dashboard.cs</c>).
/// </summary>
public class ScheduleOptimizationManager : IScheduleOptimizationManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleService _scheduleService;
    private readonly ILogger<ScheduleOptimizationManager> _logger;

    public ScheduleOptimizationManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleService scheduleService,
        ILogger<ScheduleOptimizationManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _scheduleService = scheduleService;
        _logger = logger;
    }

    public async Task<bool> OptimizeScheduleAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Optimizing schedule from {FromDate} to {ToDate}", fromDate, toDate);

        var jobs = await _scheduleRepository.GetJobsByDateRangeAsync(fromDate, toDate);
        var jobsList = jobs.Where(j => j.Status != JobStatus.Completed).ToList();

        if (!jobsList.Any()) return false;

        var optimizedJobs = await _scheduleEngine.OptimizeScheduleBatchAsync(jobsList);

        var updatedCount = 0;
        foreach (var optimizedJob in optimizedJobs)
        {
            var originalJob = jobsList.FirstOrDefault(j => j.Id == optimizedJob.Id);
            if (originalJob != null &&
                (originalJob.StartTime != optimizedJob.StartTime || originalJob.EndTime != optimizedJob.EndTime))
            {
                await _scheduleRepository.UpdateAsync(optimizedJob);
                await _scheduleService.RescheduleJobAsync(optimizedJob.Id, optimizedJob.StartTime, optimizedJob.HangfireJobId);
                updatedCount++;
            }
        }

        _logger.LogInformation("Optimized {UpdatedCount} of {TotalCount} jobs", updatedCount, jobsList.Count);
        return updatedCount > 0;
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetSuggestedReschedulingAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await GetAllActiveJobsAsync();
        var suggestedJobs = await _scheduleEngine.SuggestJobReschedulingAsync(jobs);
        return suggestedJobs.Select(ScheduleMapping.MapJobToDto);
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
