using Microsoft.EntityFrameworkCore;
using NCrontab;
using SailNexus.Data;
using SailNexus.Models.Scheduling;
using SailNexus.Services.Scheduling;

namespace SailNexus.Infrastructure;

/// <summary>
/// Seeds default system maintenance jobs into the database.
/// These jobs are configurable through the admin UI but are seeded with sensible defaults.
/// </summary>
public class SystemJobSeeder
{
    private readonly SailboatNexusContext _context;
    private readonly ISystemJobExecutorService _systemJobExecutor;
    private readonly ILogger<SystemJobSeeder> _logger;

    public SystemJobSeeder(
        SailboatNexusContext context,
        ISystemJobExecutorService systemJobExecutor,
        ILogger<SystemJobSeeder> logger)
    {
        _context = context;
        _systemJobExecutor = systemJobExecutor;
        _logger = logger;
    }

    /// <summary>
    /// Seed all default system jobs. Only creates jobs that don't already exist.
    /// Also ensures existing jobs have valid future scheduled times on startup.
    /// </summary>
    public async Task SeedSystemJobsAsync()
    {
        _logger.LogInformation("Seeding default system jobs...");

        var systemJobTypes = new[]
        {
            SystemJobType.StaleRunCleanup,      // Critical - every 5 minutes

            SystemJobType.Geocoding,            // User-facing - every 6 hours
            SystemJobType.BatchEnrichment,      // Data quality - every 2 hours
            SystemJobType.DailyAnalytics,       // Reporting - daily
            SystemJobType.WeeklyAnalytics,      // Reporting - weekly
            SystemJobType.ScheduleCleanup,      // Maintenance - daily
            SystemJobType.OldJobCleanup,        // Maintenance - daily
            SystemJobType.StatisticsRecalc,     // Maintenance - weekly
            SystemJobType.ImageMaintenance,     // Maintenance - daily
            SystemJobType.FeedbackLearning      // Learning - hourly
        };

        var seededCount = 0;
        var skippedCount = 0;
        var updatedCount = 0;

        foreach (var jobType in systemJobTypes)
        {
            try
            {
                // Check if this system job already exists
                var existingJob = await _context.ScheduledJobs
                    .FirstOrDefaultAsync(j => j.JobType == JobType.System &&
                                   j.SystemJobType == jobType &&
                                   j.IsSystemJob);

                if (existingJob != null)
                {
                    // CRITICAL: On startup, ensure job has a valid future scheduled time
                    // This prevents jobs from running immediately after app restart
                    var minimumStartTime = DateTime.UtcNow.Add(GetMinimumStartupDelay(jobType));

                    if (existingJob.Status == JobStatus.Scheduled &&
                        existingJob.ScheduledTime < minimumStartTime)
                    {
                        var cronExpression = _systemJobExecutor.GetDefaultCronExpression(jobType);
                        var newScheduledTime = CalculateNextRunTime(cronExpression, jobType);

                        existingJob.ScheduledTime = newScheduledTime;
                        existingJob.NextScheduledTime = newScheduledTime;
                        existingJob.NextRunTime = newScheduledTime;

                        _logger.LogInformation(
                            "🔄 Updated {JobType} scheduled time from past to {NewTime} (startup delay: {Delay})",
                            jobType, newScheduledTime, GetMinimumStartupDelay(jobType));
                        updatedCount++;
                    }

                    skippedCount++;
                    continue;
                }

                // Create the system job
                var job = CreateSystemJob(jobType);
                _context.ScheduledJobs.Add(job);
                seededCount++;

                _logger.LogInformation("Created system job: {JobName} ({JobType})", job.JobName, jobType);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating system job {JobType}", jobType);
            }
        }

        if (seededCount > 0 || updatedCount > 0)
        {
            await _context.SaveChangesAsync();
        }

        if (seededCount > 0)
        {
            _logger.LogInformation("Seeded {SeededCount} new system jobs", seededCount);
        }
        if (updatedCount > 0)
        {
            _logger.LogInformation("🔄 Updated {UpdatedCount} existing system jobs with future scheduled times", updatedCount);
        }
        if (skippedCount > 0 && seededCount == 0 && updatedCount == 0)
        {
            _logger.LogInformation("All {SkippedCount} system jobs already exist with valid times", skippedCount);
        }
    }

    /// <summary>
    /// Create a system job with default settings based on job type
    /// </summary>
    private ScheduledJob CreateSystemJob(SystemJobType jobType)
    {
        var cronExpression = _systemJobExecutor.GetDefaultCronExpression(jobType);
        var nextRunTime = CalculateNextRunTime(cronExpression, jobType);

        return new ScheduledJob
        {
            JobType = JobType.System,
            SystemJobType = jobType,
            IsSystemJob = true,
            JobName = _systemJobExecutor.GetDefaultJobName(jobType),
            Description = _systemJobExecutor.GetDefaultDescription(jobType),
            Priority = _systemJobExecutor.GetDefaultPriority(jobType),
            Status = JobStatus.Scheduled,
            RecurrenceType = GetRecurrenceType(cronExpression),
            CronExpression = cronExpression,
            ScheduledTime = nextRunTime,
            NextScheduledTime = nextRunTime,
            NextRunTime = nextRunTime,
            StartTime = DateTime.UtcNow,
            EndTime = DateTime.UtcNow.AddYears(10), // System jobs don't have end dates
            EstimatedDurationMinutes = _systemJobExecutor.GetEstimatedDurationMinutes(jobType),
            MaxRetries = 3,
            RetryDelayMinutes = 5,
            AllowConcurrentExecution = false,
            SendNotificationOnFailure = true,
            SendNotificationOnSuccess = false,
            Tags = "system,maintenance",
            CreatedAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            LastModifiedDate = DateTime.UtcNow,
            CreatedBy = 0 // System
        };
    }

    /// <summary>
    /// Calculate the next run time from a cron expression.
    /// Certain job types have a minimum startup delay to prevent them from running immediately
    /// when the system starts up (e.g., BatchEnrichment shouldn't overwhelm the Python service on startup).
    /// </summary>
    private static DateTime CalculateNextRunTime(string cronExpression, SystemJobType jobType)
    {
        var nextOccurrence = ComputeNextCronOccurrence(cronExpression, fallback: DateTime.UtcNow.AddHours(1));

        // Apply minimum startup delays for certain job types to prevent
        // them from running immediately when the system starts
        var minimumStartupDelay = GetMinimumStartupDelay(jobType);
        var minimumStartTime = DateTime.UtcNow.Add(minimumStartupDelay);

        // Return whichever is later: the cron's next occurrence or the minimum start time
        return nextOccurrence > minimumStartTime ? nextOccurrence : minimumStartTime;
    }

    /// <summary>
    /// Parse a cron expression and return the next occurrence after now.
    /// Returns <paramref name="fallback"/> if the expression is null/empty or unparseable.
    /// Shared by <see cref="CalculateNextRunTime"/> and <see cref="RollForwardOverdueScheduledJobsAsync"/>.
    /// </summary>
    private static DateTime ComputeNextCronOccurrence(string? cronExpression, DateTime fallback)
    {
        if (string.IsNullOrWhiteSpace(cronExpression))
            return fallback;
        try
        {
            return CrontabSchedule.Parse(cronExpression).GetNextOccurrence(DateTime.UtcNow);
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>
    /// Get the minimum startup delay for a job type.
    /// This prevents certain resource-intensive jobs from running immediately on startup.
    /// </summary>
    private static TimeSpan GetMinimumStartupDelay(SystemJobType jobType)
    {
        return jobType switch
        {
            // BatchEnrichment calls Python service which may not be ready immediately
            // and we don't want to overwhelm it on startup. Wait at least 2 hours.
            SystemJobType.BatchEnrichment => TimeSpan.FromHours(2),

            // Geocoding also calls external services, give it 30 minutes
            SystemJobType.Geocoding => TimeSpan.FromMinutes(30),

            // Analytics jobs can be heavy, wait at least 10 minutes
            SystemJobType.DailyAnalytics => TimeSpan.FromMinutes(10),
            SystemJobType.WeeklyAnalytics => TimeSpan.FromMinutes(10),

            // Maintenance jobs can run after a short delay (5 minutes)
            SystemJobType.ScheduleCleanup => TimeSpan.FromMinutes(5),
            SystemJobType.OldJobCleanup => TimeSpan.FromMinutes(5),
            SystemJobType.ImageMaintenance => TimeSpan.FromMinutes(5),

            // StaleRunCleanup is critical for system health, run after 2 minutes
            SystemJobType.StaleRunCleanup => TimeSpan.FromMinutes(2),

            // FeedbackLearning can run after 10 minutes (needs services ready)
            SystemJobType.FeedbackLearning => TimeSpan.FromMinutes(10),

            // Other jobs get a 5 minute default delay
            _ => TimeSpan.FromMinutes(5)
        };
    }

    /// <summary>
    /// Determine recurrence type from cron expression
    /// </summary>
    private static RecurrenceType GetRecurrenceType(string cronExpression)
    {
        // Simple heuristics based on common patterns
        if (cronExpression.StartsWith("*/"))
            return RecurrenceType.Custom; // Interval-based

        var parts = cronExpression.Split(' ');
        if (parts.Length < 5)
            return RecurrenceType.Custom;

        // Check minute field for hourly
        if (parts[0] == "0" && parts[1] == "*")
            return RecurrenceType.Hourly;

        // Check for daily (specific hour, any day)
        if (parts[0] == "0" && parts[2] == "*" && parts[3] == "*" && parts[4] == "*")
            return RecurrenceType.Daily;

        // Check for weekly (specific day of week)
        if (parts[4] != "*")
            return RecurrenceType.Weekly;

        return RecurrenceType.Custom;
    }

    /// <summary>
    /// Roll forward any recurring ScheduledJobs whose ScheduledTime is in the past.
    /// Called after SeedSystemJobsAsync on boot so operators don't return to a queue
    /// of jobs that will all fire the moment the scheduler ticks.
    /// </summary>
    public async Task RollForwardOverdueScheduledJobsAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var staleRows = await _context.ScheduledJobs
            .Where(j => j.Status == JobStatus.Scheduled
                        && j.ScheduledTime < now
                        && j.RecurrenceType != RecurrenceType.None
                        && !j.IsArchived)
            .ToListAsync(cancellationToken);

        if (staleRows.Count == 0)
        {
            return;
        }

        _logger.LogInformation("Rolling forward {Count} overdue recurring ScheduledJobs rows", staleRows.Count);

        foreach (var row in staleRows)
        {
            var nextTime = ComputeNextCronOccurrence(row.CronExpression, fallback: DateTime.UtcNow.AddMinutes(5));
            row.ScheduledTime = nextTime;
            row.NextScheduledTime = nextTime;
            row.NextRunTime = nextTime;
        }

        await _context.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rolled forward {Count} overdue ScheduledJobs", staleRows.Count);
    }

    /// <summary>
    /// Update existing system jobs with latest defaults (preserves user modifications)
    /// Only updates jobs that haven't been modified by users
    /// </summary>
    public async Task UpdateSystemJobDefaultsAsync()
    {
        _logger.LogInformation("Checking system jobs for updates...");

        var systemJobs = await _context.ScheduledJobs
            .Where(j => j.JobType == JobType.System && j.IsSystemJob)
            .ToListAsync();

        var updatedCount = 0;

        foreach (var job in systemJobs)
        {
            // Only update if the job hasn't been modified by a user
            if (job.UpdatedBy == null || job.UpdatedBy == 0)
            {
                var defaultDescription = _systemJobExecutor.GetDefaultDescription(job.SystemJobType);
                var defaultCron = _systemJobExecutor.GetDefaultCronExpression(job.SystemJobType);

                // Update description if it matches old default (allows for improved descriptions)
                if (job.Description != defaultDescription)
                {
                    job.Description = defaultDescription;
                    updatedCount++;
                }

                // Update cron if not customized
                if (string.IsNullOrEmpty(job.CronExpression))
                {
                    job.CronExpression = defaultCron;
                    job.NextRunTime = CalculateNextRunTime(defaultCron, job.SystemJobType);
                    job.NextScheduledTime = job.NextRunTime;
                    updatedCount++;
                }
            }
        }

        if (updatedCount > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogInformation("Updated {Count} system job defaults", updatedCount);
        }
    }
}
