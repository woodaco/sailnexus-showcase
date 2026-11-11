using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Repositories.Concrete;

public class ScheduleRepository : GenericRepository<ScheduledJob>, IScheduleRepository
{
    public ScheduleRepository(SailboatNexusContext context) : base(context)
    {
    }

    public async Task<IEnumerable<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScraperConfigurations
            .Where(s => s.IsActive)
            .ToListAsync(cancellationToken);
    }


    public async Task<bool> ScheduledJobExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet.AnyAsync(e => e.Id == id, cancellationToken);
    }

    public async Task<bool> HasConflictAsync(ScheduledJob job, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .AnyAsync(j => j.Id != job.Id &&
                           j.ScraperConfigurationId == job.ScraperConfigurationId &&
                           j.StartTime < job.EndTime &&
                           j.EndTime > job.StartTime, cancellationToken);
    }

    public async Task<List<ScheduledJob>> GetActiveSchedulesAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(j => j.ScraperConfiguration)
            .Where(j => j.Status == JobStatus.Running || j.Status == JobStatus.Pending)
            .ToListAsync(cancellationToken);
    }

    // Enhanced Job Queries
    public async Task<IEnumerable<ScheduledJob>> GetJobsWithDetailsAsync(int? userId = null, JobStatus? status = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _dbSet
            .Include(j => j.ScraperConfiguration)
            .Include(j => j.Template)
            .Include(j => j.User)
            .AsQueryable();

        if (userId.HasValue)
            query = query.Where(j => j.CreatedBy == userId.Value);
        if (status.HasValue)
            query = query.Where(j => j.Status == status.Value);
        if (fromDate.HasValue)
            query = query.Where(j => j.StartTime >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(j => j.EndTime <= toDate.Value);

        return await query.ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByScraperAsync(int scraperConfigurationId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.ScraperConfigurationId == scraperConfigurationId).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.StartTime >= startDate && j.EndTime <= endDate).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.Status == status).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByPriorityAsync(JobPriority priority, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.Priority == priority).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetRecurringJobsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.RecurrenceType != RecurrenceType.None).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetOverdueJobsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.Status == JobStatus.Pending && j.ScheduledTime < DateTime.UtcNow).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByUserAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await _dbSet.Where(j => j.CreatedBy == userId).ToListAsync(cancellationToken);
    }

    public async Task<ScheduledJob?> GetJobWithFullDetailsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Include(j => j.ScraperConfiguration)
            .Include(j => j.Executions)
            .FirstOrDefaultAsync(j => j.Id == id, cancellationToken);
    }

    // JOB EXECUTION METHODS

    public async Task<IEnumerable<ScheduledJobExecution>> GetJobExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduledJobExecutions
            .Where(e => e.ScheduledJobId == scheduledJobId)
            .OrderByDescending(e => e.StartedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<ScheduledJobExecution?> GetJobExecutionAsync(int executionId, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduledJobExecutions.FindAsync(new object[] { executionId }, cancellationToken);
    }

    public async Task<ScheduledJobExecution> CreateJobExecutionAsync(ScheduledJobExecution execution, CancellationToken cancellationToken = default)
    {
        execution.CreatedDate = DateTime.UtcNow;
        _context.ScheduledJobExecutions.Add(execution);
        await _context.SaveChangesAsync(cancellationToken);
        return execution;
    }

    public async Task<ScheduledJobExecution> UpdateJobExecutionAsync(ScheduledJobExecution execution, CancellationToken cancellationToken = default)
    {
        _context.ScheduledJobExecutions.Update(execution);
        await _context.SaveChangesAsync(cancellationToken);
        return execution;
    }

    public async Task<IEnumerable<ScheduledJobExecution>> GetExecutionsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduledJobExecutions
            .Where(e => e.Status == status)
            .OrderByDescending(e => e.StartedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJobExecution>> GetExecutionsByDateRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduledJobExecutions
            .Where(e => e.StartedAt >= fromDate && e.StartedAt <= toDate)
            .OrderByDescending(e => e.StartedAt)
            .ToListAsync(cancellationToken);
    }

    // TEMPLATE METHODS

    public async Task<IEnumerable<ScheduleTemplate>> GetTemplatesAsync(bool includeInactive = false, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduleTemplates.AsQueryable();
        if (!includeInactive)
            query = query.Where(t => t.IsActive);
        return await query.OrderBy(t => t.Name).ToListAsync(cancellationToken);
    }

    public async Task<ScheduleTemplate?> GetTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates.FindAsync(new object[] { id }, cancellationToken);
    }

    public async Task<ScheduleTemplate> CreateTemplateAsync(ScheduleTemplate template, CancellationToken cancellationToken = default)
    {
        template.CreatedAt = DateTime.UtcNow;
        _context.ScheduleTemplates.Add(template);
        await _context.SaveChangesAsync(cancellationToken);
        return template;
    }

    public async Task<ScheduleTemplate> UpdateTemplateAsync(ScheduleTemplate template, CancellationToken cancellationToken = default)
    {
        template.ModifiedDate = DateTime.UtcNow;
        _context.ScheduleTemplates.Update(template);
        await _context.SaveChangesAsync(cancellationToken);
        return template;
    }

    public async Task<bool> DeleteTemplateAsync(int id, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScheduleTemplates.FindAsync(new object[] { id }, cancellationToken);
        if (template == null) return false;
        _context.ScheduleTemplates.Remove(template);
        await _context.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<IEnumerable<ScheduleTemplate>> GetTemplatesByCategoryAsync(string category, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates
            .Where(t => t.Category == category && t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduleTemplate>> GetSystemTemplatesAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates
            .Where(t => t.IsSystemTemplate && t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduleTemplate>> GetUserTemplatesAsync(int userId, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates
            .Where(t => t.CreatedBy == userId && !t.IsSystemTemplate && t.IsActive)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> TemplateExistsAsync(int id, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates.AnyAsync(t => t.Id == id, cancellationToken);
    }

    public async Task<bool> TemplateNameExistsAsync(string name, int? excludeId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduleTemplates.Where(t => t.Name == name);
        if (excludeId.HasValue)
            query = query.Where(t => t.Id != excludeId.Value);
        return await query.AnyAsync(cancellationToken);
    }

    // CONFLICT METHODS

    public async Task<IEnumerable<ScheduleConflict>> GetConflictsAsync(bool includeResolved = false, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduleConflicts
            .Include(c => c.PrimaryJob)
            .Include(c => c.ConflictingJob)
            .AsQueryable();
        if (!includeResolved)
            query = query.Where(c => !c.IsResolved);
        return await query.OrderByDescending(c => c.DetectedDate).ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduleConflict>> GetConflictsForJobAsync(int scheduledJobId, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleConflicts
            .Include(c => c.PrimaryJob)
            .Include(c => c.ConflictingJob)
            .Where(c => c.PrimaryJobId == scheduledJobId || c.ConflictingJobId == scheduledJobId)
            .OrderByDescending(c => c.DetectedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<int>> DetectJobConflictsAsync(ScheduledJob job, CancellationToken cancellationToken = default)
    {
        // Find jobs that overlap with this job's time window
        var conflictingJobs = await _dbSet
            .Where(j => j.Id != job.Id &&
                       j.ScraperConfigurationId == job.ScraperConfigurationId &&
                       j.StartTime < job.EndTime &&
                       j.EndTime > job.StartTime &&
                       j.Status != JobStatus.Cancelled &&
                       j.Status != JobStatus.Completed)
            .Select(j => j.Id)
            .ToListAsync(cancellationToken);
        return conflictingJobs;
    }

    public async Task<ScheduleConflict> CreateConflictAsync(ScheduleConflict conflict, CancellationToken cancellationToken = default)
    {
        conflict.DetectedDate = DateTime.UtcNow;
        _context.ScheduleConflicts.Add(conflict);
        await _context.SaveChangesAsync(cancellationToken);
        return conflict;
    }

    public async Task<ScheduleConflict> UpdateConflictAsync(ScheduleConflict conflict, CancellationToken cancellationToken = default)
    {
        _context.ScheduleConflicts.Update(conflict);
        await _context.SaveChangesAsync(cancellationToken);
        return conflict;
    }

    public async Task<IEnumerable<ScheduleConflict>> GetUnresolvedConflictsAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleConflicts
            .Include(c => c.PrimaryJob)
            .Include(c => c.ConflictingJob)
            .Where(c => !c.IsResolved)
            .OrderByDescending(c => c.Severity)
            .ThenByDescending(c => c.DetectedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduleConflict>> GetConflictsByTypeAsync(ConflictType type, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleConflicts
            .Include(c => c.PrimaryJob)
            .Include(c => c.ConflictingJob)
            .Where(c => c.Type == type)
            .OrderByDescending(c => c.DetectedDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduleConflict>> GetConflictsBySeverityAsync(ConflictSeverity severity, CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleConflicts
            .Include(c => c.PrimaryJob)
            .Include(c => c.ConflictingJob)
            .Where(c => c.Severity == severity)
            .OrderByDescending(c => c.DetectedDate)
            .ToListAsync(cancellationToken);
    }

    // ANALYTICS METHODS

    public async Task<ScheduleAnalytics?> GetLatestAnalyticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduleAnalytics.AsQueryable();
        if (fromDate.HasValue)
            query = query.Where(a => a.PeriodStart >= fromDate.Value);
        if (toDate.HasValue)
            query = query.Where(a => a.PeriodEnd <= toDate.Value);
        return await query.OrderByDescending(a => a.AnalysisDate).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ScheduleAnalytics> CreateAnalyticsAsync(ScheduleAnalytics analytics, CancellationToken cancellationToken = default)
    {
        analytics.CreatedAt = DateTime.UtcNow;
        _context.ScheduleAnalytics.Add(analytics);
        await _context.SaveChangesAsync(cancellationToken);
        return analytics;
    }

    public async Task<IEnumerable<ScheduleAnalytics>> GetAnalyticsHistoryAsync(int days = 30, CancellationToken cancellationToken = default)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-days);
        return await _context.ScheduleAnalytics
            .Where(a => a.AnalysisDate >= cutoffDate)
            .OrderByDescending(a => a.AnalysisDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<Dictionary<string, int>> GetJobCountsByStatusAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.ToListAsync(cancellationToken);
        return jobs
            .GroupBy(j => j.Status.ToString())
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, int>> GetJobCountsByPriorityAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.ToListAsync(cancellationToken);
        return jobs
            .GroupBy(j => j.Priority.ToString())
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<int, int>> GetJobCountsByScraperAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => j.ScraperConfigurationId.HasValue).ToListAsync(cancellationToken);
        return jobs
            .GroupBy(j => j.ScraperConfigurationId!.Value)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, double>> GetExecutionMetricsAsync(int? jobId = null, CancellationToken cancellationToken = default)
    {
        var query = _context.ScheduledJobExecutions.AsQueryable();
        if (jobId.HasValue)
            query = query.Where(e => e.ScheduledJobId == jobId.Value);

        var executions = await query.ToListAsync(cancellationToken);
        if (!executions.Any())
            return new Dictionary<string, double>();

        var completedExecutions = executions.Where(e => e.Status == JobStatus.Completed).ToList();
        var failedExecutions = executions.Where(e => e.Status == JobStatus.Failed).ToList();

        return new Dictionary<string, double>
        {
            ["TotalExecutions"] = executions.Count,
            ["CompletedExecutions"] = completedExecutions.Count,
            ["FailedExecutions"] = failedExecutions.Count,
            ["SuccessRate"] = executions.Count > 0 ? (double)completedExecutions.Count / executions.Count * 100 : 0,
            ["AverageExecutionTimeMinutes"] = completedExecutions.Any()
                ? completedExecutions.Where(e => e.ActualDuration.HasValue).Average(e => e.ActualDuration!.Value.TotalMinutes)
                : 0
        };
    }

    public async Task<IEnumerable<ScheduledJob>> GetTopPerformingJobsAsync(int count = 10, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(j => j.SuccessCount + j.FailureCount > 0)
            .OrderByDescending(j => (double)j.SuccessCount / (j.SuccessCount + j.FailureCount))
            .ThenByDescending(j => j.SuccessCount)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetProblemJobsAsync(CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(j => j.Status == JobStatus.Failed ||
                       j.RetryCount >= j.MaxRetries ||
                       (j.SuccessCount + j.FailureCount > 3 &&
                        (double)j.FailureCount / (j.SuccessCount + j.FailureCount) > 0.3))
            .OrderByDescending(j => j.FailureCount)
            .ToListAsync(cancellationToken);
    }

    // COUNT METHODS

    public async Task<int> GetTotalJobCountAsync(CancellationToken cancellationToken = default) => await _dbSet.CountAsync(cancellationToken);
    public async Task<int> GetActiveJobCountAsync(CancellationToken cancellationToken = default) => await _dbSet.CountAsync(j => j.Status == JobStatus.Running || j.Status == JobStatus.Pending, cancellationToken);
    public async Task<int> GetCompletedJobCountAsync(CancellationToken cancellationToken = default) => await _dbSet.CountAsync(j => j.Status == JobStatus.Completed, cancellationToken);
    public async Task<int> GetFailedJobCountAsync(CancellationToken cancellationToken = default) => await _dbSet.CountAsync(j => j.Status == JobStatus.Failed, cancellationToken);
    public async Task<double> GetOverallSuccessRateAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet
            .Where(j => j.SuccessCount + j.FailureCount > 0)
            .ToListAsync(cancellationToken);
        if (!jobs.Any()) return 0;
        var total = jobs.Sum(j => j.SuccessCount + j.FailureCount);
        var success = jobs.Sum(j => j.SuccessCount);
        return total > 0 ? (double)success / total : 0;
    }

    public async Task<double> GetAverageExecutionTimeAsync(CancellationToken cancellationToken = default)
    {
        var executions = await _context.ScheduledJobExecutions
            .Where(e => e.Status == JobStatus.Completed && e.ActualDuration.HasValue)
            .ToListAsync(cancellationToken);
        if (!executions.Any()) return 0;
        return executions.Average(e => e.ActualDuration!.Value.TotalMinutes);
    }

    public async Task<int> GetUnresolvedConflictCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleConflicts.CountAsync(c => !c.IsResolved, cancellationToken);
    }

    public async Task<int> GetActiveTemplateCountAsync(CancellationToken cancellationToken = default)
    {
        return await _context.ScheduleTemplates.CountAsync(t => t.IsActive, cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsScheduledForDateAsync(DateTime date, CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.ScheduledTime.Date == date.Date).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetJobsDueForExecutionAsync(DateTime cutoffTime, CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.ScheduledTime <= cutoffTime && j.Status == JobStatus.Pending).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetRecurringJobsDueAsync(CancellationToken cancellationToken = default) => await GetRecurringJobsAsync(cancellationToken);
    public async Task<DateTime?> GetLastExecutionTimeAsync(int jobId, CancellationToken cancellationToken = default) => (await _dbSet.FindAsync(new object[] { jobId }, cancellationToken))?.LastRunTime;
    public async Task<DateTime?> GetNextScheduledTimeAsync(int jobId, CancellationToken cancellationToken = default) => (await _dbSet.FindAsync(new object[] { jobId }, cancellationToken))?.NextRunTime;
    public async Task<int> BulkUpdateJobStatusAsync(IEnumerable<int> jobIds, JobStatus status, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => jobIds.Contains(j.Id)).ToListAsync(cancellationToken);
        foreach (var job in jobs) job.Status = status;
        await _context.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<int> BulkUpdateJobPriorityAsync(IEnumerable<int> jobIds, JobPriority priority, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => jobIds.Contains(j.Id)).ToListAsync(cancellationToken);
        foreach (var job in jobs) job.Priority = priority;
        await _context.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<int> BulkDeleteJobsAsync(IEnumerable<int> jobIds, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => jobIds.Contains(j.Id)).ToListAsync(cancellationToken);
        _dbSet.RemoveRange(jobs);
        await _context.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<int> BulkRescheduleJobsAsync(IEnumerable<int> jobIds, TimeSpan offset, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => jobIds.Contains(j.Id)).ToListAsync(cancellationToken);
        foreach (var job in jobs)
        {
            job.StartTime = job.StartTime.Add(offset);
            job.EndTime = job.EndTime.Add(offset);
            job.ScheduledTime = job.ScheduledTime.Add(offset);
        }
        await _context.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<IEnumerable<ScheduledJob>> CreateJobsFromTemplateAsync(int templateId, DateTime startDate, DateTime endDate, int createdBy, CancellationToken cancellationToken = default)
    {
        var template = await _context.ScheduleTemplates.FindAsync(new object[] { templateId }, cancellationToken);
        if (template == null) return new List<ScheduledJob>();

        var jobs = new List<ScheduledJob>();
        var currentDate = startDate;

        // Generate jobs based on template recurrence
        while (currentDate <= endDate)
        {
            var job = new ScheduledJob
            {
                JobName = $"{template.Name} - {currentDate:yyyy-MM-dd HH:mm}",
                Description = template.Description,
                ScraperConfigurationId = template.DefaultScraperConfigurationId ?? 0,
                StartTime = currentDate,
                EndTime = currentDate.AddMinutes(template.DefaultDurationMinutes),
                ScheduledTime = currentDate,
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
                Tags = template.DefaultTags
            };

            _dbSet.Add(job);
            jobs.Add(job);

            // Move to next occurrence based on recurrence type
            currentDate = template.DefaultRecurrenceType switch
            {
                RecurrenceType.Daily => currentDate.AddDays(1),
                RecurrenceType.Weekly => currentDate.AddDays(7),
                RecurrenceType.Monthly => currentDate.AddMonths(1),
                RecurrenceType.Yearly => currentDate.AddYears(1),
                RecurrenceType.Hourly => currentDate.AddHours(1),
                RecurrenceType.Minutely => currentDate.AddMinutes(15), // 15-minute intervals
                _ => endDate.AddDays(1) // Exit loop for non-recurring
            };
        }

        if (jobs.Any())
            await _context.SaveChangesAsync(cancellationToken);

        // Update template usage stats
        template.TimesUsed++;
        template.LastUsedDate = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);

        return jobs;
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsRequiringAttentionAsync(CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.Status == JobStatus.Failed || (j.RetryCount >= j.MaxRetries)).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetStaleJobsAsync(TimeSpan threshold, CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.LastRunTime < DateTime.UtcNow.Subtract(threshold)).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetJobsWithHighRetryCountAsync(int threshold = 3, CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.RetryCount >= threshold).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetJobsWithLowSuccessRateAsync(double threshold = 0.8, CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.SuccessCount / Math.Max(1.0, j.SuccessCount + j.FailureCount) < threshold).ToListAsync(cancellationToken);
    public async Task<int> CleanupCompletedJobsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Where(j => j.Status == JobStatus.Completed && j.CompletedTime < beforeDate).ToListAsync(cancellationToken);
        _dbSet.RemoveRange(jobs);
        await _context.SaveChangesAsync(cancellationToken);
        return jobs.Count;
    }

    public async Task<int> CleanupOldExecutionsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        var executions = await _context.ScheduledJobExecutions
            .Where(e => e.CompletedAt < beforeDate && e.Status == JobStatus.Completed)
            .ToListAsync(cancellationToken);
        _context.ScheduledJobExecutions.RemoveRange(executions);
        await _context.SaveChangesAsync(cancellationToken);
        return executions.Count;
    }

    public async Task<int> CleanupResolvedConflictsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        // Use ResolvedDate (the actual mapped property) instead of ResolvedAt (computed alias)
        var conflicts = await _context.ScheduleConflicts
            .Where(c => c.IsResolved && c.ResolvedDate < beforeDate)
            .ToListAsync(cancellationToken);
        _context.ScheduleConflicts.RemoveRange(conflicts);
        await _context.SaveChangesAsync(cancellationToken);
        return conflicts.Count;
    }

    public async Task<int> ArchiveOldAnalyticsAsync(DateTime beforeDate, CancellationToken cancellationToken = default)
    {
        // Keep only recent analytics, remove old entries
        var oldAnalytics = await _context.ScheduleAnalytics
            .Where(a => a.AnalysisDate < beforeDate)
            .ToListAsync(cancellationToken);
        _context.ScheduleAnalytics.RemoveRange(oldAnalytics);
        await _context.SaveChangesAsync(cancellationToken);
        return oldAnalytics.Count;
    }

    public async Task RecalculateJobStatisticsAsync(CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet.Include(j => j.Executions).ToListAsync(cancellationToken);
        foreach (var job in jobs)
        {
            var executions = job.Executions ?? new List<ScheduledJobExecution>();
            job.SuccessCount = executions.Count(e => e.Status == JobStatus.Completed);
            job.FailureCount = executions.Count(e => e.Status == JobStatus.Failed);
            job.TotalExecutions = executions.Count;
            job.TotalSuccessfulExecutions = job.SuccessCount;
            job.TotalFailedExecutions = job.FailureCount;
            job.LastRunTime = executions.Count > 0 ? executions.MaxBy(e => e.StartedAt)?.StartedAt : null;
            job.LastSuccessTime = executions.Where(e => e.Status == JobStatus.Completed)
                .MaxBy(e => e.CompletedAt)?.CompletedAt;
            job.LastFailureTime = executions.Where(e => e.Status == JobStatus.Failed)
                .MaxBy(e => e.CompletedAt)?.CompletedAt;
            // SuccessRate is computed from TotalSuccessfulExecutions/TotalExecutions
        }
        await _context.SaveChangesAsync(cancellationToken);
    }

    public async Task<int> CleanupOrphanedExecutionsAsync(CancellationToken cancellationToken = default)
    {
        // Find executions that reference non-existent jobs
        var validJobIds = await _dbSet.Select(j => j.Id).ToListAsync(cancellationToken);
        var orphanedExecutions = await _context.ScheduledJobExecutions
            .Where(e => !validJobIds.Contains(e.ScheduledJobId))
            .ToListAsync(cancellationToken);
        _context.ScheduledJobExecutions.RemoveRange(orphanedExecutions);
        await _context.SaveChangesAsync(cancellationToken);
        return orphanedExecutions.Count;
    }

    public async Task<IEnumerable<ScheduledJob>> SearchJobsAsync(string searchTerm, CancellationToken cancellationToken = default)
    {
        return await _dbSet
            .Where(j => (j.JobName != null && j.JobName.Contains(searchTerm)) ||
                       (j.Description != null && j.Description.Contains(searchTerm)) ||
                       (j.Tags != null && j.Tags.Contains(searchTerm)))
            .ToListAsync(cancellationToken);
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsByTagsAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default)
    {
        var tagList = tags.ToList();
        if (!tagList.Any()) return new List<ScheduledJob>();

        // Jobs where Tags field contains any of the requested tags
        var jobs = await _dbSet
            .Where(j => !string.IsNullOrEmpty(j.Tags))
            .ToListAsync(cancellationToken);

        return jobs.Where(j =>
        {
            var jobTags = j.Tags?.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(t => t.Trim().ToLowerInvariant()) ?? Enumerable.Empty<string>();
            return tagList.Any(t => jobTags.Contains(t.ToLowerInvariant()));
        }).ToList();
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsWithConfigurationOverridesAsync(CancellationToken cancellationToken = default) => await _dbSet.Where(j => !string.IsNullOrEmpty(j.ConfigurationOverrides)).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetJobsByExecutionTimeRangeAsync(TimeSpan minDuration, TimeSpan maxDuration, CancellationToken cancellationToken = default)
    {
        var jobs = await _dbSet
            .Include(j => j.Executions)
            .ToListAsync(cancellationToken);

        return jobs.Where(j =>
        {
            var executions = j.Executions?.Where(e => e.ActualDuration.HasValue).ToList();
            if (executions == null || !executions.Any()) return false;

            var avgDuration = TimeSpan.FromTicks((long)executions.Average(e => e.ActualDuration!.Value.Ticks));
            return avgDuration >= minDuration && avgDuration <= maxDuration;
        }).ToList();
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsForOptimizationAsync(CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.Status == JobStatus.Failed || j.RetryCount > 1).ToListAsync(cancellationToken);
    public async Task<IEnumerable<ScheduledJob>> GetJobsWithResourceContentionAsync(CancellationToken cancellationToken = default)
    {
        // Find jobs that overlap with other jobs for the same scraper
        var pendingJobs = await _dbSet
            .Where(j => j.Status == JobStatus.Pending || j.Status == JobStatus.Running)
            .ToListAsync(cancellationToken);

        var contentionJobs = new List<ScheduledJob>();
        foreach (var job in pendingJobs)
        {
            var overlapping = pendingJobs.Where(j =>
                j.Id != job.Id &&
                j.ScraperConfigurationId == job.ScraperConfigurationId &&
                j.StartTime < job.EndTime &&
                j.EndTime > job.StartTime);

            if (overlapping.Any())
                contentionJobs.Add(job);
        }

        return contentionJobs.DistinctBy(j => j.Id).ToList();
    }

    public async Task<Dictionary<int, TimeSpan>> GetOptimalSchedulingTimesAsync(CancellationToken cancellationToken = default)
    {
        // Analyze historical execution data to find optimal scheduling times for each scraper
        var result = new Dictionary<int, TimeSpan>();

        var scrapers = await _context.ScraperConfigurations.Where(s => s.IsActive).ToListAsync(cancellationToken);
        var executions = await _context.ScheduledJobExecutions
            .Where(e => e.Status == JobStatus.Completed && e.ActualDuration.HasValue)
            .Include(e => e.ScheduledJob)
            .ToListAsync(cancellationToken);

        foreach (var scraper in scrapers)
        {
            var scraperExecutions = executions
                .Where(e => e.ScheduledJob?.ScraperConfigurationId == scraper.Id)
                .ToList();

            if (!scraperExecutions.Any())
            {
                // Default to early morning for new scrapers
                result[scraper.Id] = TimeSpan.FromHours(3);
                continue;
            }

            // Find the hour with best average success and fastest execution
            var hourlyStats = scraperExecutions
                .GroupBy(e => e.StartedAt.Hour)
                .Select(g => new
                {
                    Hour = g.Key,
                    AvgDuration = g.Average(e => e.ActualDuration!.Value.TotalMinutes),
                    Count = g.Count()
                })
                .OrderBy(h => h.AvgDuration)
                .FirstOrDefault();

            result[scraper.Id] = TimeSpan.FromHours(hourlyStats?.Hour ?? 3);
        }

        return result;
    }

    public async Task<IEnumerable<ScheduledJob>> GetJobsForLoadBalancingAsync(CancellationToken cancellationToken = default) => await _dbSet.Where(j => j.Status == JobStatus.Pending).ToListAsync(cancellationToken);}
