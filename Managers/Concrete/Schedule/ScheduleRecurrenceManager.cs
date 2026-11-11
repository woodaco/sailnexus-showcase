using SailNexus.DTOs.Scheduling;
using SailNexus.Engines.Abstract;
using SailNexus.Managers.Abstract.Schedule;
using SailNexus.Models.Scheduling;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Recurrence configuration and cron preview / validation (god-class split,
/// T-0688 — formerly the latter half of <c>ScheduleManager.Conflicts.cs</c>).
/// </summary>
public class ScheduleRecurrenceManager : IScheduleRecurrenceManager
{
    private readonly IScheduleRepository _scheduleRepository;
    private readonly IScheduleEngine _scheduleEngine;
    private readonly IScheduleService _scheduleService;
    private readonly ILogger<ScheduleRecurrenceManager> _logger;

    public ScheduleRecurrenceManager(
        IScheduleRepository scheduleRepository,
        IScheduleEngine scheduleEngine,
        IScheduleService scheduleService,
        ILogger<ScheduleRecurrenceManager> logger)
    {
        _scheduleRepository = scheduleRepository;
        _scheduleEngine = scheduleEngine;
        _scheduleService = scheduleService;
        _logger = logger;
    }

    public async Task<DateTime?> GetNextScheduledTimeAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null) return null;

        return await _scheduleEngine.CalculateNextExecutionTimeAsync(job);
    }

    public async Task UpdateRecurrenceAsync(int scheduledJobId, RecurrenceType type, string? cronExpression = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating recurrence for job {JobId} to {RecurrenceType}", scheduledJobId, type);

        var job = await _scheduleRepository.GetByIdAsync(scheduledJobId);
        if (job == null)
        {
            throw new ArgumentException("Scheduled job not found");
        }

        if (type == RecurrenceType.Custom && !string.IsNullOrEmpty(cronExpression))
        {
            var isValidCron = await _scheduleEngine.ValidateCronExpressionAsync(cronExpression);
            if (!isValidCron)
            {
                throw new ArgumentException("Invalid cron expression");
            }
        }

        job.RecurrenceType = type;
        job.CronExpression = cronExpression;

        await _scheduleRepository.UpdateAsync(job);

        // Schedule next occurrence if recurring
        if (type != RecurrenceType.None)
        {
            var nextTime = await _scheduleEngine.CalculateNextExecutionTimeAsync(job);
            if (nextTime.HasValue)
            {
                await _scheduleService.ScheduleJobAsync(job.Id, nextTime.Value);
            }
        }

        _logger.LogInformation("Updated recurrence for job {JobId}", scheduledJobId);
    }

    public async Task<IEnumerable<ScheduledJobDto>> GetJobsScheduledForDateAsync(DateTime date, CancellationToken cancellationToken = default)
    {
        var jobs = await _scheduleRepository.GetJobsScheduledForDateAsync(date);
        return jobs.Select(ScheduleMapping.MapJobToDto);
    }

    public async Task<bool> ValidateCronExpressionAsync(string cronExpression, CancellationToken cancellationToken = default)
    {
        return await _scheduleEngine.ValidateCronExpressionAsync(cronExpression);
    }

    public async Task<IEnumerable<DateTime>> GetNextOccurrencesAsync(string cronExpression, int count, DateTime? startFrom = null, CancellationToken cancellationToken = default)
    {
        return await _scheduleEngine.PreviewCronScheduleAsync(cronExpression, startFrom ?? DateTime.UtcNow, count);
    }
}
