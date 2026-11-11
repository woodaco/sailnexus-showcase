using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Engines.Abstract;

public interface IScheduleEngine
{
    // Conflict Detection and Resolution
    Task<IEnumerable<ScheduleConflict>> DetectConflictsAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs);
    Task<ScheduleConflict?> AnalyzeConflictAsync(ScheduledJob primaryJob, ScheduledJob conflictingJob);
    Task<ConflictSeverity> CalculateConflictSeverityAsync(ScheduleConflict conflict);
    Task<double> CalculateConflictImpactScoreAsync(ScheduleConflict conflict);
    Task<IEnumerable<string>> GenerateConflictResolutionSuggestionsAsync(ScheduleConflict conflict);
    Task<bool> CanAutoResolveConflictAsync(ScheduleConflict conflict);
    Task<string> AutoResolveConflictAsync(ScheduleConflict conflict, IEnumerable<ScheduledJob> allJobs);

    // Scheduling Intelligence and Optimization
    Task<DateTime> OptimizeJobSchedulingTimeAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs);
    Task<IEnumerable<ScheduledJob>> OptimizeScheduleBatchAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<int, DateTime>> CalculateOptimalSchedulingTimesAsync(IEnumerable<ScheduledJob> jobs);
    Task<double> CalculateScheduleEfficiencyScoreAsync(IEnumerable<ScheduledJob> jobs);
    Task<double> CalculateLoadBalancingScoreAsync(IEnumerable<ScheduledJob> jobs);
    Task<IEnumerable<ScheduledJob>> RebalanceScheduleAsync(IEnumerable<ScheduledJob> jobs);
    Task<TimeSpan> CalculateOptimalJobSpacingAsync(int scraperConfigurationId, IEnumerable<ScheduledJob> existingJobs);

    // Recurrence and Timing Calculations
    Task<DateTime?> CalculateNextExecutionTimeAsync(ScheduledJob job);
    Task<IEnumerable<DateTime>> CalculateRecurrenceScheduleAsync(ScheduledJob job, DateTime startDate, DateTime endDate, int maxOccurrences = 100);
    Task<bool> ValidateCronExpressionAsync(string cronExpression);
    Task<IEnumerable<DateTime>> PreviewCronScheduleAsync(string cronExpression, DateTime fromDate, int previewCount = 10);
    Task<TimeSpan> EstimateJobDurationAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions);
    Task<DateTime> CalculateJobCompletionTimeAsync(ScheduledJob job);

    // Performance Analysis and Prediction
    Task<double> CalculateJobSuccessRateAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> executions);
    Task<ScheduleHealthStatus> AssessScheduleHealthAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> conflicts);
    Task<double> CalculateSystemCapacityUtilizationAsync(IEnumerable<ScheduledJob> jobs, DateTime fromDate, DateTime toDate);
    Task<IEnumerable<ScheduledJob>> PredictProblematicJobsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<Dictionary<string, double>> CalculatePerformanceMetricsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<double> PredictJobFailureProbabilityAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions);

    // Resource Management and Capacity Planning
    Task<Dictionary<int, double>> CalculateScraperResourceUtilizationAsync(IEnumerable<ScheduledJob> jobs);
    Task<bool> HasSufficientResourceCapacityAsync(ScheduledJob job, IEnumerable<ScheduledJob> runningJobs);
    Task<int> CalculateMaxConcurrentJobsAsync(int scraperConfigurationId, IEnumerable<ScheduledJobExecution> historicalExecutions);
    Task<Dictionary<DateTime, int>> GenerateCapacityForecastAsync(IEnumerable<ScheduledJob> jobs, int forecastDays = 7);
    Task<IEnumerable<ScheduledJob>> IdentifyResourceContentionAsync(IEnumerable<ScheduledJob> jobs);

    // Template Processing and Validation
    Task<bool> ValidateTemplateConfigurationAsync(ScheduleTemplate template);
    Task<IEnumerable<ScheduledJob>> GenerateJobsFromTemplateAsync(ScheduleTemplate template, DateTime startDate, DateTime endDate, int createdBy);
    Task<ScheduledJob> ApplyTemplateToJobAsync(ScheduleTemplate template, ScheduledJob job);
    Task<Dictionary<string, object>> ValidateTemplateParametersAsync(ScheduleTemplate template);
    Task<IEnumerable<string>> GetTemplateValidationErrorsAsync(ScheduleTemplate template);

    // Analytics and Reporting Engine
    Task<ScheduleAnalytics> GenerateScheduleAnalyticsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions, IEnumerable<ScheduleConflict> conflicts, DateTime fromDate, DateTime toDate);
    Task<ScheduleStatisticsDto> CalculateScheduleStatisticsAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<int, Dictionary<string, double>>> GenerateScraperPerformanceReportAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<Dictionary<int, int>> CalculateHourlyDistributionAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<DayOfWeek, int>> CalculateDailyDistributionAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<JobPriority, int>> CalculatePriorityDistributionAsync(IEnumerable<ScheduledJob> jobs);

    // Optimization Recommendations
    Task<IEnumerable<string>> GenerateOptimizationSuggestionsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<IEnumerable<string>> IdentifyPerformanceBottlenecksAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<IEnumerable<string>> GenerateScheduleRecommendationsAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<int, string>> GenerateJobSpecificRecommendationsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<IEnumerable<ScheduledJob>> SuggestJobReschedulingAsync(IEnumerable<ScheduledJob> jobs);

    // Health Monitoring and Alerting
    Task<IEnumerable<ScheduledJob>> IdentifyJobsRequiringAttentionAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<IEnumerable<ScheduledJob>> DetectStaleJobsAsync(IEnumerable<ScheduledJob> jobs, TimeSpan threshold);
    Task<IEnumerable<ScheduledJob>> DetectUnderperformingJobsAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduledJobExecution> executions);
    Task<bool> ShouldTriggerScheduleAlertAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> unresolvedConflicts);
    Task<ScheduleHealthStatus> CalculateOverallHealthStatusAsync(IEnumerable<ScheduledJob> jobs, IEnumerable<ScheduleConflict> conflicts, IEnumerable<ScheduledJobExecution> recentExecutions);

    // Advanced Scheduling Algorithms
    Task<IEnumerable<ScheduledJob>> ImplementFirstFitSchedulingAsync(IEnumerable<ScheduledJob> jobs);
    Task<IEnumerable<ScheduledJob>> ImplementBestFitSchedulingAsync(IEnumerable<ScheduledJob> jobs);
    Task<IEnumerable<ScheduledJob>> ImplementPrioritySchedulingAsync(IEnumerable<ScheduledJob> jobs);
    Task<IEnumerable<ScheduledJob>> ImplementRoundRobinSchedulingAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<int, IEnumerable<ScheduledJob>>> DistributeJobsAcrossScrapersAsync(IEnumerable<ScheduledJob> jobs);

    // Retry and Recovery Logic
    Task<bool> ShouldRetryJobAsync(ScheduledJob job, ScheduledJobExecution failedExecution);
    Task<DateTime> CalculateRetryTimeAsync(ScheduledJob job, int retryAttempt);
    Task<TimeSpan> CalculateBackoffDelayAsync(int retryAttempt, TimeSpan baseDelay);
    Task<double> CalculateRetrySuccessProbabilityAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions);
    Task<int> CalculateOptimalMaxRetriesAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions);

    // Data Quality and Validation
    Task<bool> ValidateJobConfigurationAsync(ScheduledJob job);
    Task<IEnumerable<string>> ValidateSchedulingConstraintsAsync(ScheduledJob job, IEnumerable<ScheduledJob> existingJobs);
    Task<double> CalculateExpectedDataQualityScoreAsync(ScheduledJob job, IEnumerable<ScheduledJobExecution> historicalExecutions);
    Task<bool> IsScheduleViableAsync(IEnumerable<ScheduledJob> jobs);
    Task<Dictionary<int, IEnumerable<string>>> ValidateBatchScheduleAsync(IEnumerable<ScheduledJob> jobs);
}