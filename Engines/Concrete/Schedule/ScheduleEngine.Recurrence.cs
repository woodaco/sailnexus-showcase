using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    #region Recurrence and Timing Calculations

    public Task<DateTime?> CalculateNextExecutionTimeAsync(ScheduledJob job)
    {
        if (!job.IsRecurring || string.IsNullOrEmpty(job.CronExpression))
            return Task.FromResult<DateTime?>(null);

        try
        {
            var schedule = CrontabSchedule.Parse(job.CronExpression);
            var baseTime = job.LastSuccessTime ?? DateTime.UtcNow;
            return Task.FromResult<DateTime?>(schedule.GetNextOccurrence(baseTime));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate next execution time for job {JobId} with cron '{CronExpression}'",
                job.Id, job.CronExpression);
            return Task.FromResult<DateTime?>(null);
        }
    }

    public Task<IEnumerable<DateTime>> CalculateRecurrenceScheduleAsync(ScheduledJob job, DateTime startDate, DateTime endDate, int maxOccurrences = 100)
    {
        if (!job.IsRecurring || string.IsNullOrEmpty(job.CronExpression))
            return Task.FromResult<IEnumerable<DateTime>>(new List<DateTime> { job.ScheduledTime });

        try
        {
            var schedule = CrontabSchedule.Parse(job.CronExpression);
            var occurrences = schedule.GetNextOccurrences(startDate, endDate);
            return Task.FromResult(occurrences.Take(maxOccurrences));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to calculate recurrence schedule for job {JobId}", job.Id);
            return Task.FromResult<IEnumerable<DateTime>>(new List<DateTime>());
        }
    }

    public Task<bool> ValidateCronExpressionAsync(string cronExpression)
    {
        try
        {
            CrontabSchedule.Parse(cronExpression);
            return Task.FromResult(true);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    public Task<IEnumerable<DateTime>> PreviewCronScheduleAsync(string cronExpression, DateTime fromDate, int previewCount = 10)
    {
        try
        {
            var schedule = CrontabSchedule.Parse(cronExpression);
            var endDate = fromDate.AddMonths(3); // Limit preview to 3 months
            return Task.FromResult(schedule.GetNextOccurrences(fromDate, endDate).Take(previewCount));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to preview cron schedule for expression '{CronExpression}'", cronExpression);
            return Task.FromResult<IEnumerable<DateTime>>(new List<DateTime>());
        }
    }

    public Task<TimeSpan> EstimateJobDurationAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions)
    {
        if (job.EstimatedDurationMinutes.HasValue)
            return Task.FromResult(TimeSpan.FromMinutes(job.EstimatedDurationMinutes.Value));

        var completedExecutions = historicalExecutions
            .Where(e => e.Status == JobStatus.Completed && e.DurationSeconds.HasValue)
            .ToList();

        if (!completedExecutions.Any())
            return Task.FromResult(TimeSpan.FromMinutes(60)); // Default duration

        var avgDurationSeconds = completedExecutions.Average(e => e.DurationSeconds.GetValueOrDefault());
        return Task.FromResult(TimeSpan.FromSeconds(avgDurationSeconds));
    }

    public Task<DateTime> CalculateJobCompletionTimeAsync(ScheduledJob job)
    {
        var estimatedDuration = job.EstimatedDurationMinutes ?? 60;
        return Task.FromResult(job.ScheduledTime.AddMinutes(estimatedDuration));
    }

    #endregion

}
