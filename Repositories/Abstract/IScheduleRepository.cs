using SailNexus.Models.Scheduling;
using SailNexus.Models.Scrapers;

namespace SailNexus.Repositories.Abstract;

public interface IScheduleRepository : IGenericRepository<ScheduledJob>
{
    // Core Repository Methods
    Task<List<ScheduledJob>> GetActiveSchedulesAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScraperConfiguration>> GetActiveScrapersAsync(CancellationToken cancellationToken = default);
    Task<bool> HasConflictAsync(ScheduledJob job, CancellationToken cancellationToken = default);
    Task<bool> ScheduledJobExistsAsync(int id, CancellationToken cancellationToken = default);

    // Enhanced Job Queries
    Task<IEnumerable<ScheduledJob>> GetJobsWithDetailsAsync(int? userId = null, JobStatus? status = null, DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByScraperAsync(int scraperConfigurationId, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByDateRangeAsync(DateTime startDate, DateTime endDate, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByPriorityAsync(JobPriority priority, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetRecurringJobsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetOverdueJobsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByUserAsync(int userId, CancellationToken cancellationToken = default);
    Task<ScheduledJob?> GetJobWithFullDetailsAsync(int id, CancellationToken cancellationToken = default);

    // Job Execution Queries
    Task<IEnumerable<ScheduledJobExecution>> GetJobExecutionsAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<ScheduledJobExecution?> GetJobExecutionAsync(int executionId, CancellationToken cancellationToken = default);
    Task<ScheduledJobExecution> CreateJobExecutionAsync(ScheduledJobExecution execution, CancellationToken cancellationToken = default);
    Task<ScheduledJobExecution> UpdateJobExecutionAsync(ScheduledJobExecution execution, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobExecution>> GetExecutionsByStatusAsync(JobStatus status, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJobExecution>> GetExecutionsByDateRangeAsync(DateTime fromDate, DateTime toDate, CancellationToken cancellationToken = default);

    // Template Management
    Task<IEnumerable<ScheduleTemplate>> GetTemplatesAsync(bool includeInactive = false, CancellationToken cancellationToken = default);
    Task<ScheduleTemplate?> GetTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<ScheduleTemplate> CreateTemplateAsync(ScheduleTemplate template, CancellationToken cancellationToken = default);
    Task<ScheduleTemplate> UpdateTemplateAsync(ScheduleTemplate template, CancellationToken cancellationToken = default);
    Task<bool> DeleteTemplateAsync(int id, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleTemplate>> GetTemplatesByCategoryAsync(string category, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleTemplate>> GetSystemTemplatesAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleTemplate>> GetUserTemplatesAsync(int userId, CancellationToken cancellationToken = default);
    Task<bool> TemplateExistsAsync(int id, CancellationToken cancellationToken = default);
    Task<bool> TemplateNameExistsAsync(string name, int? excludeId = null, CancellationToken cancellationToken = default);

    // Conflict Detection and Management
    Task<IEnumerable<ScheduleConflict>> GetConflictsAsync(bool includeResolved = false, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflict>> GetConflictsForJobAsync(int scheduledJobId, CancellationToken cancellationToken = default);
    Task<IEnumerable<int>> DetectJobConflictsAsync(ScheduledJob job, CancellationToken cancellationToken = default);
    Task<ScheduleConflict> CreateConflictAsync(ScheduleConflict conflict, CancellationToken cancellationToken = default);
    Task<ScheduleConflict> UpdateConflictAsync(ScheduleConflict conflict, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflict>> GetUnresolvedConflictsAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflict>> GetConflictsByTypeAsync(ConflictType type, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleConflict>> GetConflictsBySeverityAsync(ConflictSeverity severity, CancellationToken cancellationToken = default);

    // Analytics and Reporting Queries
    Task<ScheduleAnalytics?> GetLatestAnalyticsAsync(DateTime? fromDate = null, DateTime? toDate = null, CancellationToken cancellationToken = default);
    Task<ScheduleAnalytics> CreateAnalyticsAsync(ScheduleAnalytics analytics, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduleAnalytics>> GetAnalyticsHistoryAsync(int days = 30, CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetJobCountsByStatusAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, int>> GetJobCountsByPriorityAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<int, int>> GetJobCountsByScraperAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<string, double>> GetExecutionMetricsAsync(int? jobId = null, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetTopPerformingJobsAsync(int count = 10, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetProblemJobsAsync(CancellationToken cancellationToken = default);

    // Performance and Statistics
    Task<int> GetTotalJobCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetActiveJobCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetCompletedJobCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetFailedJobCountAsync(CancellationToken cancellationToken = default);
    Task<double> GetOverallSuccessRateAsync(CancellationToken cancellationToken = default);
    Task<double> GetAverageExecutionTimeAsync(CancellationToken cancellationToken = default);
    Task<int> GetUnresolvedConflictCountAsync(CancellationToken cancellationToken = default);
    Task<int> GetActiveTemplateCountAsync(CancellationToken cancellationToken = default);

    // Recurrence and Scheduling Support
    Task<IEnumerable<ScheduledJob>> GetJobsScheduledForDateAsync(DateTime date, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsDueForExecutionAsync(DateTime cutoffTime, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetRecurringJobsDueAsync(CancellationToken cancellationToken = default);
    Task<DateTime?> GetLastExecutionTimeAsync(int jobId, CancellationToken cancellationToken = default);
    Task<DateTime?> GetNextScheduledTimeAsync(int jobId, CancellationToken cancellationToken = default);

    // Bulk Operations
    Task<int> BulkUpdateJobStatusAsync(IEnumerable<int> jobIds, JobStatus status, CancellationToken cancellationToken = default);
    Task<int> BulkUpdateJobPriorityAsync(IEnumerable<int> jobIds, JobPriority priority, CancellationToken cancellationToken = default);
    Task<int> BulkDeleteJobsAsync(IEnumerable<int> jobIds, CancellationToken cancellationToken = default);
    Task<int> BulkRescheduleJobsAsync(IEnumerable<int> jobIds, TimeSpan offset, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> CreateJobsFromTemplateAsync(int templateId, DateTime startDate, DateTime endDate, int createdBy, CancellationToken cancellationToken = default);

    // Health and Monitoring
    Task<IEnumerable<ScheduledJob>> GetJobsRequiringAttentionAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetStaleJobsAsync(TimeSpan threshold, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsWithHighRetryCountAsync(int threshold = 3, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsWithLowSuccessRateAsync(double threshold = 0.8, CancellationToken cancellationToken = default);

    // Cleanup and Maintenance
    Task<int> CleanupCompletedJobsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
    Task<int> CleanupOldExecutionsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
    Task<int> CleanupResolvedConflictsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
    Task<int> ArchiveOldAnalyticsAsync(DateTime beforeDate, CancellationToken cancellationToken = default);
    Task RecalculateJobStatisticsAsync(CancellationToken cancellationToken = default);
    Task<int> CleanupOrphanedExecutionsAsync(CancellationToken cancellationToken = default);

    // Advanced Search and Filtering
    Task<IEnumerable<ScheduledJob>> SearchJobsAsync(string searchTerm, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByTagsAsync(IEnumerable<string> tags, CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsWithConfigurationOverridesAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsByExecutionTimeRangeAsync(TimeSpan minDuration, TimeSpan maxDuration, CancellationToken cancellationToken = default);

    // Optimization and Recommendations
    Task<IEnumerable<ScheduledJob>> GetJobsForOptimizationAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsWithResourceContentionAsync(CancellationToken cancellationToken = default);
    Task<Dictionary<int, TimeSpan>> GetOptimalSchedulingTimesAsync(CancellationToken cancellationToken = default);
    Task<IEnumerable<ScheduledJob>> GetJobsForLoadBalancingAsync(CancellationToken cancellationToken = default);
}
