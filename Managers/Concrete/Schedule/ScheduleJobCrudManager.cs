using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Data;
using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Core CRUD over the scheduled-job collection (god-class split, T-0688 —
/// formerly the public surface of <c>ScheduleManager.JobCrud.cs</c>).
/// Behavior is byte-for-byte identical to the pre-split manager: same
/// validation order, same conflict precedence, same SignalR + Hangfire +
/// repo side-effects.
/// </summary>
public class ScheduleJobCrudManager : IScheduleJobCrudManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleService _scheduleService;
    private readonly SailboatNexusContext _context;
    private readonly ILogger<ScheduleJobCrudManager> _logger;

    public ScheduleJobCrudManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleService scheduleService,
        SailboatNexusContext context,
        ILogger<ScheduleJobCrudManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _scheduleService = scheduleService;
        _context = context;
        _logger = logger;
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting all scheduled jobs");
        var jobs = await _scheduleRepository.GetAllAsync();
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<ScheduledJobDto> GetScheduledJobAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting scheduled job {JobId}", id);
        var job = await _scheduleRepository.GetJobWithFullDetailsAsync(id);
        if (job == null)
        {
            _logger.LogWarning("Scheduled job {JobId} not found", id);
            throw new ArgumentException("Scheduled job not found");
        }

        return ScheduleMapping.MapJobToDto(job);
    }

    public async Task<ScheduledJob> CreateScheduledJobAsync(ScheduledJob scheduledJob, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating scheduled job for scraper {ScraperId}", scheduledJob.ScraperConfigurationId);

        // Use engine for advanced validation
        var validationErrors = await _scheduleEngine.ValidateSchedulingConstraintsAsync(scheduledJob, await GetAllActiveJobsAsync());
        if (validationErrors.Any())
        {
            _logger.LogWarning("Job creation failed validation: {Errors}", string.Join(", ", validationErrors));
            throw new ArgumentException($"Validation failed: {string.Join(", ", validationErrors)}");
        }

        // Check for conflicts using engine
        var existingJobs = await GetAllActiveJobsAsync();
        var conflicts = await _scheduleEngine.DetectConflictsAsync(scheduledJob, existingJobs);
        if (conflicts.Any())
        {
            _logger.LogWarning("Job creation blocked by conflicts: {ConflictCount} conflicts detected", conflicts.Count());
            throw new InvalidOperationException("The scheduled job conflicts with existing jobs.");
        }

        var createdJob = await _scheduleRepository.AddAsync(scheduledJob);

        // Trigger schedule service to handle job scheduling
        await _scheduleService.ScheduleJobAsync(createdJob.Id, createdJob.StartTime);

        _logger.LogInformation("Successfully created scheduled job {JobId}", createdJob.Id);
        return createdJob;
    }

    public async Task UpdateScheduledJobAsync(int id, ScheduledJob scheduledJob, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating scheduled job {JobId}", id);

        if (id != scheduledJob.Id)
        {
            throw new ArgumentException("ID mismatch.");
        }

        if (!await _scheduleRepository.ScheduledJobExistsAsync(id))
        {
            _logger.LogWarning("Attempt to update non-existent job {JobId}", id);
            throw new ArgumentException("Scheduled job not found.");
        }

        // Use engine for advanced validation
        var allJobs = (await GetAllActiveJobsAsync()).Where(j => j.Id != id);
        var validationErrors = await _scheduleEngine.ValidateSchedulingConstraintsAsync(scheduledJob, allJobs);
        if (validationErrors.Any())
        {
            _logger.LogWarning("Job update failed validation: {Errors}", string.Join(", ", validationErrors));
            throw new ArgumentException($"Validation failed: {string.Join(", ", validationErrors)}");
        }

        // Check for conflicts
        var conflicts = await _scheduleEngine.DetectConflictsAsync(scheduledJob, allJobs);
        if (conflicts.Any())
        {
            _logger.LogWarning("Job update blocked by conflicts: {ConflictCount} conflicts detected", conflicts.Count());
            throw new InvalidOperationException("The updated schedule conflicts with existing jobs.");
        }

        try
        {
            await _scheduleRepository.UpdateAsync(scheduledJob);

            // Update the scheduled job in the service
            await _scheduleService.RescheduleJobAsync(scheduledJob.Id, scheduledJob.StartTime, scheduledJob.HangfireJobId);

            _logger.LogInformation("Successfully updated scheduled job {JobId}", id);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (!await _scheduleRepository.ScheduledJobExistsAsync(id))
            {
                _logger.LogError("Concurrency conflict: job {JobId} was deleted during update", id);
                throw new ArgumentException("Scheduled job not found.");
            }
            else
            {
                _logger.LogError("Concurrency conflict updating job {JobId}", id);
                throw;
            }
        }
    }

    public async Task DeleteScheduledJobAsync(int id, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Deleting scheduled job {JobId}", id);

        var job = await _scheduleRepository.GetByIdAsync(id);
        if (job == null)
        {
            _logger.LogWarning("Attempt to delete non-existent job {JobId}", id);
            throw new ArgumentException("Scheduled job not found.");
        }

        // Prevent deletion of system jobs
        if (job.IsSystemJob)
        {
            _logger.LogWarning("Attempt to delete system job {JobId} ({JobName}) - denied", id, job.JobName);
            throw new InvalidOperationException("System jobs cannot be deleted. You can disable them instead.");
        }

        // Cancel the job in the service first
        await _scheduleService.CancelScheduledJobAsync(job.HangfireJobId);

        // Then delete from repository
        await _scheduleRepository.DeleteByIdAsync(id);

        _logger.LogInformation("Successfully deleted scheduled job {JobId}", id);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetScheduledJobsAsync(int? userId = null, JobStatus? status = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        _logger.LogDebug("Getting scheduled jobs with filters: UserId={UserId}, Status={Status}, FromDate={FromDate}, ToDate={ToDate}",
            userId, status, fromDate, toDate);

        var jobs = await _scheduleRepository.GetJobsWithDetailsAsync(userId, status, fromDate, toDate);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<ScheduledJobDto> CreateScheduledJobAsync(ScheduledJobCreateDto createDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Creating scheduled job from DTO for scraper {ScraperId}", createDto.ScraperConfigurationId);

        var scheduledJob = ScheduleMapping.MapCreateDtoToJob(createDto);

        // Use engine to optimize scheduling time if requested
        if (createDto.OptimizeScheduling)
        {
            var existingJobs = await GetAllActiveJobsAsync();
            var optimizedTime = await _scheduleEngine.OptimizeJobSchedulingTimeAsync(scheduledJob, existingJobs);
            scheduledJob.StartTime = optimizedTime;
            scheduledJob.EndTime = optimizedTime.Add(scheduledJob.EstimatedDuration ?? TimeSpan.FromHours(1));

            _logger.LogDebug("Optimized job scheduling time to {StartTime}", optimizedTime);
        }

        var createdJob = await CreateScheduledJobAsync(scheduledJob, cancellationToken);
        return ScheduleMapping.MapJobToDto(createdJob);
    }

    public async Task UpdateScheduledJobAsync(int id, ScheduledJobUpdateDto updateDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating scheduled job {JobId} from DTO", id);

        var existingJob = await _scheduleRepository.GetByIdAsync(id);
        if (existingJob == null)
        {
            throw new ArgumentException("Scheduled job not found");
        }

        ScheduleMapping.ApplyUpdateDtoToJob(existingJob, updateDto);
        await UpdateScheduledJobAsync(id, existingJob, cancellationToken);
    }

    private async Task<IEnumerable<ScheduledJob>> GetAllActiveJobsAsync()
    {
        return await _scheduleRepository.GetJobsWithDetailsAsync(
            status: null,
            fromDate: null,
            toDate: null);
    }
}
