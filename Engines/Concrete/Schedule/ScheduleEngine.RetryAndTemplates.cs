using NCrontab;
using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Concrete;

public partial class ScheduleEngine
{

    public Task<bool> ShouldRetryJobAsync(ScheduledJob job, ScheduledJobExecution failedExecution) => Task.FromResult(job.RetryCount < job.MaxRetries);
    public Task<DateTime> CalculateRetryTimeAsync(ScheduledJob job, int retryAttempt) => Task.FromResult(DateTime.UtcNow.AddMinutes(job.RetryDelayMinutes * retryAttempt));
    public Task<TimeSpan> CalculateBackoffDelayAsync(int retryAttempt, TimeSpan baseDelay) => Task.FromResult(TimeSpan.FromMilliseconds(baseDelay.TotalMilliseconds * Math.Pow(2, retryAttempt)));
    public Task<double> CalculateRetrySuccessProbabilityAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions) => Task.FromResult(Math.Max(0.1, 1.0 - (job.RetryCount * 0.2)));
    public Task<int> CalculateOptimalMaxRetriesAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions) => Task.FromResult(3);

    // Template processing
    public async Task<bool> ValidateTemplateConfigurationAsync(ScheduleTemplate template)
    {
        if (string.IsNullOrEmpty(template.Name)) return false;
        if (template.DefaultDurationMinutes <= 0) return false;
        if (template.DefaultMaxRetries < 0) return false;
        if (template.DefaultRetryDelayMinutes < 0) return false;

        // Validate cron expression if provided
        if (!string.IsNullOrEmpty(template.DefaultCronExpression))
        {
            var isValidCron = await ValidateCronExpressionAsync(template.DefaultCronExpression);
            if (!isValidCron) return false;
        }

        return true;
    }

    public async Task<IEnumerable<ScheduledJob>> GenerateJobsFromTemplateAsync(ScheduleTemplate template, DateTime startDate, DateTime endDate, int createdBy)
    {
        var jobs = new List<ScheduledJob>();

        if (!await ValidateTemplateConfigurationAsync(template))
            return jobs;

        // If template has cron expression, use it to generate occurrences
        if (!string.IsNullOrEmpty(template.DefaultCronExpression) && template.DefaultRecurrenceType != RecurrenceType.None)
        {
            var occurrences = await PreviewCronScheduleAsync(
                template.DefaultCronExpression,
                startDate,
                (int)((endDate - startDate).TotalDays) + 1);

            foreach (var occurrence in occurrences.Where(o => o >= startDate && o <= endDate))
            {
                var job = CreateJobFromTemplate(template, occurrence, createdBy);
                jobs.Add(job);
            }
        }
        else if (template.DefaultRecurrenceType != RecurrenceType.None)
        {
            // Generate based on recurrence type without cron expression
            var currentDate = startDate;
            while (currentDate <= endDate)
            {
                var job = CreateJobFromTemplate(template, currentDate, createdBy);
                jobs.Add(job);

                currentDate = template.DefaultRecurrenceType switch
                {
                    RecurrenceType.Daily => currentDate.AddDays(1),
                    RecurrenceType.Weekly => currentDate.AddDays(7),
                    RecurrenceType.Monthly => currentDate.AddMonths(1),
                    RecurrenceType.Yearly => currentDate.AddYears(1),
                    RecurrenceType.Hourly => currentDate.AddHours(1),
                    RecurrenceType.Minutely => currentDate.AddMinutes(15),
                    _ => endDate.AddDays(1) // Exit loop
                };
            }
        }
        else
        {
            // Single job from template
            var job = CreateJobFromTemplate(template, startDate, createdBy);
            jobs.Add(job);
        }

        return jobs;
    }

    private ScheduledJob CreateJobFromTemplate(ScheduleTemplate template, DateTime scheduledTime, int createdBy)
    {
        return new ScheduledJob
        {
            JobName = $"{template.Name} - {scheduledTime:yyyy-MM-dd HH:mm}",
            Description = template.Description,
            ScraperConfigurationId = template.DefaultScraperConfigurationId ?? 0,
            StartTime = scheduledTime,
            EndTime = scheduledTime.AddMinutes(template.DefaultDurationMinutes),
            ScheduledTime = scheduledTime,
            Priority = template.DefaultPriority,
            RecurrenceType = template.DefaultRecurrenceType,
            CronExpression = template.DefaultCronExpression,
            MaxRetries = template.DefaultMaxRetries,
            RetryDelayMinutes = template.DefaultRetryDelayMinutes,
            EstimatedDurationMinutes = template.DefaultDurationMinutes,
            Status = JobStatus.Pending,
            CreatedBy = createdBy,
            CreatedAt = DateTime.UtcNow,
            TemplateId = template.Id,
            Tags = template.DefaultTags,
            ConfigurationOverrides = template.ConfigurationDefaults
        };
    }

    public Task<ScheduledJob> ApplyTemplateToJobAsync(ScheduleTemplate template, ScheduledJob job)
    {
        job.Priority = template.DefaultPriority;
        job.RecurrenceType = template.DefaultRecurrenceType;
        job.CronExpression = template.DefaultCronExpression;
        job.MaxRetries = template.DefaultMaxRetries;
        job.RetryDelayMinutes = template.DefaultRetryDelayMinutes;
        job.EstimatedDurationMinutes = template.DefaultDurationMinutes;
        job.EndTime = job.StartTime.AddMinutes(template.DefaultDurationMinutes);
        job.TemplateId = template.Id;

        if (string.IsNullOrEmpty(job.Tags))
            job.Tags = template.DefaultTags;
        if (string.IsNullOrEmpty(job.ConfigurationOverrides))
            job.ConfigurationOverrides = template.ConfigurationDefaults;
        if (template.DefaultScraperConfigurationId.HasValue && job.ScraperConfigurationId == 0)
            job.ScraperConfigurationId = template.DefaultScraperConfigurationId.Value;

        return Task.FromResult(job);
    }

    public Task<Dictionary<string, object>> ValidateTemplateParametersAsync(ScheduleTemplate template)
    {
        var validationResults = new Dictionary<string, object>
        {
            ["IsValid"] = true,
            ["Name"] = !string.IsNullOrEmpty(template.Name),
            ["Duration"] = template.DefaultDurationMinutes > 0,
            ["MaxRetries"] = template.DefaultMaxRetries >= 0 && template.DefaultMaxRetries <= 10,
            ["RetryDelay"] = template.DefaultRetryDelayMinutes >= 0,
            ["Priority"] = Enum.IsDefined(typeof(JobPriority), template.DefaultPriority),
            ["RecurrenceType"] = Enum.IsDefined(typeof(RecurrenceType), template.DefaultRecurrenceType)
        };

        validationResults["IsValid"] = validationResults.Values
            .OfType<bool>()
            .All(v => v);

        return Task.FromResult(validationResults);
    }

    public async Task<IEnumerable<string>> GetTemplateValidationErrorsAsync(ScheduleTemplate template)
    {
        var errors = new List<string>();

        if (string.IsNullOrEmpty(template.Name))
            errors.Add("Template name is required");
        if (template.DefaultDurationMinutes <= 0)
            errors.Add("Duration must be greater than 0 minutes");
        if (template.DefaultMaxRetries < 0)
            errors.Add("Max retries cannot be negative");
        if (template.DefaultMaxRetries > 10)
            errors.Add("Max retries cannot exceed 10");
        if (template.DefaultRetryDelayMinutes < 0)
            errors.Add("Retry delay cannot be negative");
        if (!string.IsNullOrEmpty(template.DefaultCronExpression))
        {
            var isValidCron = await ValidateCronExpressionAsync(template.DefaultCronExpression);
            if (!isValidCron)
                errors.Add($"Invalid cron expression: {template.DefaultCronExpression}");
        }

        return errors;
    }

    // Resource management
    public Task<Dictionary<int, double>> CalculateScraperResourceUtilizationAsync(IEnumerable<ScheduledJob> jobs)
    {
        var result = new Dictionary<int, double>();
        var jobsList = jobs.ToList();

        if (!jobsList.Any()) return Task.FromResult(result);

        // Only calculate utilization for scraper jobs (exclude system jobs which have null ScraperConfigurationId)
        var scraperGroups = jobsList
            .Where(j => j.ScraperConfigurationId.HasValue)
            .GroupBy(j => j.ScraperConfigurationId!.Value);

        foreach (var group in scraperGroups)
        {
            var scraperJobs = group.ToList();
            var totalScheduledMinutes = scraperJobs.Sum(j => j.EstimatedDurationMinutes ?? 60);

            // Calculate time window span
            var earliestJob = scraperJobs.Min(j => j.StartTime);
            var latestJob = scraperJobs.Max(j => j.EndTime);
            var timeWindowMinutes = (latestJob - earliestJob).TotalMinutes;

            // Utilization = scheduled time / available time (capped at 100%)
            var utilization = timeWindowMinutes > 0
                ? Math.Min(100.0, (totalScheduledMinutes / timeWindowMinutes) * 100)
                : 0;

            result[group.Key] = utilization;
        }

        return Task.FromResult(result);
    }

    public Task<bool> HasSufficientResourceCapacityAsync(ScheduledJob job, IEnumerable<ScheduledJob> runningJobs)
    {
        var runningJobsList = runningJobs.ToList();

        // Check if there are already too many concurrent jobs for this scraper
        var sameScraperJobs = runningJobsList.Count(j =>
            j.ScraperConfigurationId == job.ScraperConfigurationId &&
            j.Status == JobStatus.Running);

        // Default max concurrent jobs per scraper is 3
        if (sameScraperJobs >= 3)
            return Task.FromResult(false);

        // Check total system load - if more than 10 concurrent jobs, capacity may be exceeded
        if (runningJobsList.Count(j => j.Status == JobStatus.Running) >= 10)
            return Task.FromResult(false);

        // Check for time overlap conflicts
        var overlappingJobs = runningJobsList.Where(j =>
            j.ScraperConfigurationId == job.ScraperConfigurationId &&
            j.StartTime < job.EndTime &&
            j.EndTime > job.StartTime);

        return Task.FromResult(!overlappingJobs.Any());
    }

    public Task<int> CalculateMaxConcurrentJobsAsync(int scraperConfigurationId, IEnumerable<ScheduledJobExecution> historicalExecutions)
    {
        var executionsList = historicalExecutions.ToList();

        if (!executionsList.Any())
            return Task.FromResult(3); // Default

        // Analyze historical performance to determine optimal concurrency
        var scraperExecutions = executionsList
            .Where(e => e.ScheduledJob?.ScraperConfigurationId == scraperConfigurationId)
            .ToList();

        if (!scraperExecutions.Any())
            return Task.FromResult(3);

        // Calculate based on success rate - lower success rate = fewer concurrent jobs
        var successRate = scraperExecutions.Count(e => e.Status == JobStatus.Completed) / (double)scraperExecutions.Count;

        // Calculate based on average resource usage if available
        var avgCpuUsage = scraperExecutions
            .Where(e => e.CpuUsagePercent.HasValue)
            .Select(e => e.CpuUsagePercent!.Value)
            .DefaultIfEmpty(50)
            .Average();

        // High CPU usage = fewer concurrent jobs
        if (avgCpuUsage > 80) return Task.FromResult(1);
        if (avgCpuUsage > 60) return Task.FromResult(2);
        if (successRate < 0.7) return Task.FromResult(2);
        if (successRate < 0.9) return Task.FromResult(3);

        return Task.FromResult(4); // Good success rate allows more concurrency
    }

    public Task<Dictionary<DateTime, int>> GenerateCapacityForecastAsync(IEnumerable<ScheduledJob> jobs, int forecastDays = 7)
    {
        var forecast = new Dictionary<DateTime, int>();
        var jobsList = jobs.ToList();
        var startDate = DateTime.UtcNow.Date;

        for (int day = 0; day < forecastDays; day++)
        {
            var targetDate = startDate.AddDays(day);

            // Count scheduled jobs for this day
            var jobsOnDay = jobsList.Count(j => j.ScheduledTime.Date == targetDate);

            // Also count recurring jobs that would run on this day
            var recurringJobsOnDay = jobsList
                .Where(j => j.IsRecurring && !string.IsNullOrEmpty(j.CronExpression))
                .Count(j =>
                {
                    try
                    {
                        var schedule = CrontabSchedule.Parse(j.CronExpression);
                        var occurrences = schedule.GetNextOccurrences(targetDate, targetDate.AddDays(1));
                        return occurrences.Any();
                    }
                    catch
                    {
                        return false;
                    }
                });

            forecast[targetDate] = jobsOnDay + recurringJobsOnDay;
        }

        return Task.FromResult(forecast);
    }

}
