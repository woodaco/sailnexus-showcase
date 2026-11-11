using SailNexus.DTOs.Scheduling;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Read-only queries over the scheduled-job collection (god-class split,
/// T-0688 — formerly the latter half of <c>ScheduleManager.JobCrud.cs</c>).
/// </summary>
public class ScheduleJobQueryManager : IScheduleJobQueryManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly ILogger<ScheduleJobQueryManager> _logger;

    public ScheduleJobQueryManager(
        IScheduleRepository scheduleRepository,
        ILogger<ScheduleJobQueryManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _logger = logger;
    }

    public async Task<IEnumerable<ScraperConfiguration>> GetScrapersAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting active scrapers");
        return await _scheduleRepository.GetActiveScrapersAsync();
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsByScraperAsync(int scraperConfigurationId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting jobs for scraper {ScraperId}", scraperConfigurationId);
        var jobs = await _scheduleRepository.GetJobsByScraperAsync(scraperConfigurationId);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting jobs in date range {StartDate} to {EndDate}", startDate, endDate);
        var jobs = await _scheduleRepository.GetJobsByDateRangeAsync(startDate, endDate);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting jobs with status {Status}", status);
        var jobs = await _scheduleRepository.GetJobsByStatusAsync(status);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsByPriorityAsync(JobPriority priority, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting jobs with priority {Priority}", priority);
        var jobs = await _scheduleRepository.GetJobsByPriorityAsync(priority);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetRecurringJobsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting recurring jobs");
        var jobs = await _scheduleRepository.GetRecurringJobsAsync();
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetOverdueJobsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting overdue jobs");
        var jobs = await _scheduleRepository.GetOverdueJobsAsync();
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsByUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting jobs for user {UserId}", userId);
        var jobs = await _scheduleRepository.GetJobsByUserAsync(userId);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }
}
