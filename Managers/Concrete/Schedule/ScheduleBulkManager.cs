using System.Security.Claims;
using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Bulk job mutation + template-driven import + JSON export (god-class
/// split, T-0688 — formerly the latter half of
/// <c>ScheduleManager.Dashboard.cs</c>). Delegates back to
/// <see cref="IScheduleJobCrudManager"/> for per-job materialization so
/// validation/conflict checks aren't skipped — same control flow the god
/// class had.
/// </summary>
public class ScheduleBulkManager : IScheduleBulkManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleService _scheduleService;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleJobCrudManager _jobCrudManager;
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IUserService _userService;
    private readonly ILogger<ScheduleBulkManager> _logger;

    public ScheduleBulkManager(
        IScheduleRepository scheduleRepository,
        IScheduleService scheduleService,
        IScheduleEngine scheduleEngine,
        IScheduleJobCrudManager jobCrudManager,
        IHttpContextAccessor httpContextAccessor,
        IUserService userService,
        ILogger<ScheduleBulkManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleService = scheduleService;
        _scheduleEngine = scheduleEngine;
        _jobCrudManager = jobCrudManager;
        _httpContextAccessor = httpContextAccessor;
        _userService = userService;
        _logger = logger;
    }

    public async Task BulkUpdateJobsAsync(IEnumerable<int> jobIds, JobStatus? status = null, JobPriority? priority = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Bulk updating {JobCount} jobs", jobIds.Count());

        var jobIdsList = jobIds.ToList();

        if (status.HasValue)
        {
            await _scheduleRepository.BulkUpdateJobStatusAsync(jobIdsList, status.Value);
        }

        if (priority.HasValue)
        {
            await _scheduleRepository.BulkUpdateJobPriorityAsync(jobIdsList, priority.Value);
        }

        // Update service scheduling for affected jobs
        foreach (var jobId in jobIdsList)
        {
            var job = await _scheduleRepository.GetByIdAsync(jobId);
            if (job != null)
            {
                await _scheduleService.RescheduleJobAsync(jobId, job.StartTime, job.HangfireJobId);
            }
        }

        _logger.LogInformation("Completed bulk update of {JobCount} jobs", jobIdsList.Count);
    }

    public async Task BulkDeleteJobsAsync(IEnumerable<int> jobIds, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Bulk deleting {JobCount} jobs", jobIds.Count());

        var jobIdsList = jobIds.ToList();

        // Cancel all jobs in service first using their stored Hangfire job IDs
        foreach (var jobId in jobIdsList)
        {
            var job = await _scheduleRepository.GetByIdAsync(jobId);
            if (job != null)
            {
                await _scheduleService.CancelScheduledJobAsync(job.HangfireJobId);
            }
        }

        await _scheduleRepository.BulkDeleteJobsAsync(jobIdsList);

        _logger.LogInformation("Completed bulk deletion of {JobCount} jobs", jobIdsList.Count);
    }

    public async Task BulkRescheduleJobsAsync(IEnumerable<int> jobIds, TimeSpan offset, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Bulk rescheduling {JobCount} jobs by {Offset}", jobIds.Count(), offset);

        var jobIdsList = jobIds.ToList();
        await _scheduleRepository.BulkRescheduleJobsAsync(jobIdsList, offset);

        // Update service scheduling for affected jobs
        foreach (var jobId in jobIdsList)
        {
            var job = await _scheduleRepository.GetByIdAsync(jobId);
            if (job != null)
            {
                await _scheduleService.RescheduleJobAsync(jobId, job.StartTime, job.HangfireJobId);
            }
        }

        _logger.LogInformation("Completed bulk rescheduling of {JobCount} jobs", jobIdsList.Count);
    }

    public async Task<IEnumerable<ScheduledJobDto>> ImportJobsFromTemplateAsync(int templateId, DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Importing jobs from template {TemplateId} for period {StartDate} to {EndDate}",
            templateId, startDate, endDate);

        var template = await _scheduleRepository.GetTemplateAsync(templateId);
        if (template == null)
        {
            throw new ArgumentException("Template not found");
        }

        var currentUserId = await GetCurrentUserIdAsync();
        var jobs = await _scheduleEngine.GenerateJobsFromTemplateAsync(template, startDate, endDate, currentUserId);
        var createdJobs = new List<ScheduledJob>();

        foreach (var job in jobs)
        {
            try
            {
                var createdJob = await _jobCrudManager.CreateScheduledJobAsync(job, cancellationToken);
                createdJobs.Add(createdJob);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to create job from template for time {StartTime}", job.StartTime);
            }
        }

        _logger.LogInformation("Successfully imported {CreatedCount} of {TotalCount} jobs from template {TemplateId}",
            createdJobs.Count, jobs.Count(), templateId);

        return createdJobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<string> ExportScheduleAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Exporting schedule data from {FromDate} to {ToDate}", fromDate, toDate);

        var jobs = fromDate.HasValue || toDate.HasValue
            ? await _scheduleRepository.GetJobsByDateRangeAsync(fromDate ?? DateTime.MinValue, toDate ?? DateTime.MaxValue)
            : await GetAllActiveJobsAsync();

        // Create a simplified export format (could be JSON, CSV, etc.)
        var exportData = jobs.Select(j => new
        {
            j.Id,
            j.JobName,
            j.JobType,
            j.SystemJobType,
            j.IsSystemJob,
            j.ScraperConfigurationId,
            ScraperName = j.JobType == JobType.System
                ? ScheduleMapping.GetSystemJobDisplayName(j.SystemJobType)
                : j.ScraperConfiguration?.Name ?? "Unknown Scraper",
            j.StartTime,
            j.EndTime,
            j.Status,
            j.Priority,
            j.RecurrenceType,
            j.CronExpression,
            j.Description
        });

        var json = System.Text.Json.JsonSerializer.Serialize(exportData, new System.Text.Json.JsonSerializerOptions
        {
            WriteIndented = true
        });

        _logger.LogInformation("Exported {JobCount} jobs", jobs.Count());
        return json;
    }

    private async Task<int> GetCurrentUserIdAsync()
    {
        var aspNetUserId = _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(aspNetUserId))
        {
            return 0;
        }
        return await _userService.GetUserIdAsync(aspNetUserId);
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
