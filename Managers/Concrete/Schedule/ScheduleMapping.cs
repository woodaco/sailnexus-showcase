using SailNexus.DTOs.Scheduling;
using SailNexus.Models.Scheduling;

namespace SailNexus.Managers.Concrete.Schedule;

/// <summary>
/// Shared mapping helpers used by every narrow ScheduleManager interface
/// implementation. Extracted from the old <c>ScheduleManager</c> god-class
/// partials as part of T-0688 — every method here was previously a
/// <c>private static</c> helper on the partial class. Behavior is byte-for-byte
/// identical to the pre-split mapping.
/// </summary>
internal static class ScheduleMapping
{
    public static ScheduledJobDto MapJobToDto(ScheduledJob job)
    {
        // For system jobs, show the system job type as the "scraper name"
        var displayName = job.JobType == JobType.System
            ? GetSystemJobDisplayName(job.SystemJobType)
            : job.ScraperConfiguration?.Name ?? "Unknown Scraper";

        return new ScheduledJobDto
        {
            // Core identifiers
            Id = job.Id,
            ScraperConfigurationId = job.ScraperConfigurationId,
            ScraperName = displayName,

            // Job type information
            JobType = job.JobType,
            SystemJobType = job.SystemJobType,
            SystemJobParameters = job.SystemJobParameters,
            IsSystemJob = job.IsSystemJob,

            // Basic scheduling
            JobName = job.JobName,
            Description = job.Description,
            StartTime = job.StartTime,
            EndTime = job.EndTime,
            Status = job.Status.ToString(),
            JobStatus = job.Status,
            Priority = job.Priority,
            ScheduledTime = job.ScheduledTime,

            // Recurrence configuration
            IsRecurring = job.IsRecurring,
            RecurrenceType = job.RecurrenceType,
            CronExpression = job.CronExpression,
            RecurrenceStartDate = job.RecurrenceStartDate,
            RecurrenceEndDate = job.RecurrenceEndDate,
            NextScheduledTime = job.NextScheduledTime,
            MaxOccurrences = job.MaxOccurrences,

            // Execution tracking
            StartedTime = job.StartedTime,
            CompletedTime = job.CompletedTime,
            EstimatedDurationMinutes = job.EstimatedDurationMinutes,
            ActualDurationMinutes = job.ActualDurationMinutes,

            // Retry configuration
            MaxRetries = job.MaxRetries,
            RetryCount = job.RetryCount,
            RetryDelayMinutes = job.RetryDelayMinutes,
            LastRetryTime = job.LastRetryTime,

            // Performance metrics
            TotalExecutions = job.TotalExecutions,
            TotalSuccessfulExecutions = job.TotalSuccessfulExecutions,
            TotalFailedExecutions = job.TotalFailedExecutions,
            SuccessRate = job.SuccessRate,
            SuccessCount = job.SuccessCount,
            FailureCount = job.FailureCount,

            // Timestamps
            LastRunTime = job.LastRunTime,
            LastSuccessTime = job.LastSuccessTime,
            LastFailureTime = job.LastFailureTime,
            CreatedAt = job.CreatedAt,
            CreatedDate = job.CreatedDate,
            LastModifiedDate = job.LastModifiedDate,

            // Template and metadata
            TemplateId = job.TemplateId,
            Tags = job.Tags,
            ConfigurationOverrides = job.ConfigurationOverrides,
            HangfireJobId = job.HangfireJobId,
            CreatedBy = job.CreatedBy,

            // Computed helper properties
            IsOverdue = job.IsOverdue,
            CanBeRetried = job.CanBeRetried,
            EstimatedRuntime = job.GetEstimatedRuntime(),
            ActualRuntime = job.GetActualRuntime(),

            // Navigation property data
            TemplateName = job.Template?.Name,
            CreatedByUserName = job.User?.DisplayName ?? job.User?.Email
        };
    }

    public static string GetSystemJobDisplayName(SystemJobType systemJobType)
    {
        return systemJobType switch
        {
            SystemJobType.None => "Unknown System Job",
            SystemJobType.Geocoding => "Geocoding Service",

            SystemJobType.DailyAnalytics => "Daily Analytics",
            SystemJobType.WeeklyAnalytics => "Weekly Analytics",
            SystemJobType.ScheduleCleanup => "Schedule Cleanup",
            SystemJobType.StatisticsRecalc => "Statistics Recalculation",
            SystemJobType.StaleRunCleanup => "Stale Run Cleanup",
            SystemJobType.OldJobCleanup => "Old Job Cleanup",
            SystemJobType.BatchEnrichment => "Batch Enrichment",
            SystemJobType.ImageMaintenance => "Image Maintenance",
            SystemJobType.ImageProcessing => "Image Processing",
            _ => $"System Job ({systemJobType})"
        };
    }

    public static ScheduledJobExecutionDto MapExecutionToDto(ScheduledJobExecution execution)
    {
        return new ScheduledJobExecutionDto
        {
            Id = execution.Id,
            ScheduledJobId = execution.ScheduledJobId,
            Status = execution.Status,

            // Primary DateTime fields (used by frontend)
            StartedAt = execution.StartedAt,
            CompletedAt = execution.CompletedAt,
            DurationSeconds = execution.DurationSeconds,
            CreatedDate = execution.CreatedDate,

            StartTime = execution.StartedAt,
            EndTime = execution.CompletedAt,
            Duration = execution.ActualDuration,
            EstimatedDuration = execution.DurationSeconds.HasValue ? TimeSpan.FromSeconds(execution.DurationSeconds.Value) : null,
            CreatedAt = execution.CreatedDate,

            // Performance and quality metrics
            CpuUsagePercent = execution.CpuUsagePercent,
            MemoryUsageMB = execution.MemoryUsageMB,
            NetworkUsageKB = execution.NetworkUsageKB,
            RecordsProcessed = execution.RecordsProcessed,
            ItemsProcessed = execution.RecordsProcessed, // Alias

            // Result data
            Result = execution.Result,
            ErrorMessage = execution.ErrorMessage,
            CompletionPercentage = execution.CompletionPercentage,
            DataQualityScore = execution.DataQualityScore,
            LogFilePath = execution.LogFilePath,
            AdditionalMetrics = execution.AdditionalMetrics
        };
    }

    public static ScheduleTemplateDto MapTemplateToDto(ScheduleTemplate template)
    {
        return new ScheduleTemplateDto
        {
            Id = template.Id,
            Name = template.Name,
            Description = template.Description,
            Category = template.Category,
            IsSystemTemplate = template.IsSystemTemplate,
            DefaultScraperConfigurationId = template.DefaultScraperConfigurationId,
            DefaultPriority = template.DefaultPriority,
            DefaultRecurrenceType = template.DefaultRecurrenceType,
            DefaultCronExpression = template.DefaultCronExpression,
            CreatedAt = template.CreatedAt,
            CreatedBy = template.CreatedBy
        };
    }

    public static ScheduleConflictDto MapConflictToDto(ScheduleConflict conflict)
    {
        // Parse suggested resolutions from JSON string
        var suggestions = new List<string>();
        if (!string.IsNullOrEmpty(conflict.SuggestedResolutions))
        {
            try
            {
                suggestions = System.Text.Json.JsonSerializer.Deserialize<List<string>>(conflict.SuggestedResolutions) ?? new List<string>();
            }
            catch
            {
                // If not valid JSON, treat as single suggestion
                suggestions = new List<string> { conflict.SuggestedResolutions };
            }
        }

        return new ScheduleConflictDto
        {
            // Core identifiers
            Id = conflict.Id,
            PrimaryJobId = conflict.PrimaryJobId,
            ConflictingJobId = conflict.ConflictingJobId,
            PrimaryJobName = conflict.PrimaryJob?.JobName,
            ConflictingJobName = conflict.ConflictingJob?.JobName,

            // Conflict type and severity
            ConflictType = conflict.Type,
            Type = conflict.Type,
            Severity = conflict.Severity,

            // Timing information
            ConflictTime = conflict.ConflictStartTime,
            ConflictStartTime = conflict.ConflictStartTime,
            ConflictEndTime = conflict.ConflictEndTime,

            // Description and messaging
            Message = conflict.Message,
            Description = conflict.DetailedDescription ?? conflict.Message,
            DetailedDescription = conflict.DetailedDescription,

            // Resolution status
            IsResolved = conflict.IsResolved,
            ResolvedAt = conflict.ResolvedDate,
            ResolvedDate = conflict.ResolvedDate,
            ResolutionMethod = conflict.ResolutionMethod,
            ResolutionNotes = conflict.ResolutionNotes,

            // Detection tracking
            DetectedAt = conflict.DetectedDate,
            DetectedDate = conflict.DetectedDate,

            // Impact analysis
            ImpactScore = conflict.ImpactScore ?? 0.0,
            ImpactAnalysis = conflict.ImpactAnalysis,

            // Auto-resolution
            CanAutoResolve = conflict.CanAutoResolve,
            AutoResolutionMethod = conflict.AutoResolutionMethod,
            AutoResolutionSucceeded = conflict.AutoResolutionSucceeded,

            // Suggestions
            Suggestions = suggestions,
            SuggestedResolutions = suggestions
        };
    }

    public static ScheduleAnalyticsDto MapAnalyticsToDto(ScheduleAnalytics analytics)
    {
        return new ScheduleAnalyticsDto
        {
            // Core identifiers
            Id = analytics.Id,
            ReportDate = analytics.AnalysisDate,
            AnalysisDate = analytics.AnalysisDate,

            // Period information
            PeriodStart = analytics.PeriodStart,
            PeriodStartDate = analytics.PeriodStartDate,
            PeriodEnd = analytics.PeriodEnd,
            PeriodEndDate = analytics.PeriodEndDate,

            // Job counts
            TotalJobs = analytics.TotalJobs,
            CompletedJobs = analytics.CompletedJobs,
            FailedJobs = analytics.FailedJobs,
            RunningJobs = analytics.RunningJobs,
            PendingJobs = analytics.PendingJobs,

            // Success metrics
            SuccessRate = analytics.SuccessRate,
            OverallSuccessRate = analytics.OverallSuccessRate,

            // Execution time metrics
            AverageExecutionTime = analytics.AverageExecutionTime,
            TotalExecutionTime = analytics.TotalExecutionTime,
            AverageExecutionTimeMinutes = analytics.AverageExecutionTimeMinutes,
            MedianExecutionTimeMinutes = analytics.MedianExecutionTimeMinutes,

            // Conflict tracking
            ConflictCount = analytics.ConflictCount,
            ResolvedConflictCount = analytics.ResolvedConflictCount,
            ConflictResolutionRate = analytics.ConflictResolutionRate,

            // Resource utilization
            ResourceUtilization = analytics.ResourceUtilization,
            AverageCpuUtilization = analytics.AverageCpuUtilization,
            PeakCpuUtilization = analytics.PeakCpuUtilization,
            AverageMemoryUtilizationMB = analytics.AverageMemoryUtilizationMB,
            PeakMemoryUtilizationMB = analytics.PeakMemoryUtilizationMB,
            AverageNetworkUtilizationKB = analytics.AverageNetworkUtilizationKB,
            PeakNetworkUtilizationKB = analytics.PeakNetworkUtilizationKB,

            // Efficiency metrics
            ScheduleUtilizationRate = analytics.ScheduleUtilizationRate,
            LoadBalancingScore = analytics.LoadBalancingScore,
            PerformanceTrendScore = analytics.PerformanceTrendScore,
            ReliabilityScore = analytics.ReliabilityScore,
            EfficiencyScore = analytics.EfficiencyScore,
            AverageDataQualityScore = analytics.AverageDataQualityScore,

            // Cost metrics
            EstimatedResourceCostUSD = analytics.EstimatedResourceCostUSD,
            CostPerCompletedJob = analytics.CostPerCompletedJob,
            CostEfficiencyScore = analytics.CostEfficiencyScore,

            // Health status
            OverallHealthStatus = analytics.OverallHealthStatus,
            HealthStatusReason = analytics.HealthStatusReason,

            // Optimization insights (JSON strings)
            OptimizationOpportunities = analytics.OptimizationOpportunities,
            PerformanceBottlenecks = analytics.PerformanceBottlenecks,
            RecommendedActions = analytics.RecommendedActions,

            // Distribution data (JSON strings)
            HourlyDistribution = analytics.HourlyDistribution,
            DailyDistribution = analytics.DailyDistribution,
            ScraperPerformance = analytics.ScraperPerformance,
            PriorityDistribution = analytics.PriorityDistribution,

            // Forecasting (JSON strings)
            CapacityForecast = analytics.CapacityForecast,
            FailurePredictions = analytics.FailurePredictions,
            OptimalSchedulingSuggestions = analytics.OptimalSchedulingSuggestions,

            // Timestamps
            CreatedAt = analytics.CreatedAt
        };
    }

    public static ScheduledJob MapCreateDtoToJob(ScheduledJobCreateDto dto)
    {
        var estimatedDuration = dto.EstimatedDurationMinutes.HasValue
            ? TimeSpan.FromMinutes(dto.EstimatedDurationMinutes.Value)
            : TimeSpan.FromHours(1);

        return new ScheduledJob
        {
            // Core identification
            JobName = dto.JobName,
            Description = dto.Description ?? string.Empty,
            ScraperConfigurationId = dto.ScraperConfigurationId ?? 0,

            // Scheduling times
            StartTime = dto.StartTime,
            EndTime = dto.EndTime ?? dto.StartTime.Add(estimatedDuration),
            ScheduledTime = dto.ScheduledTime != default ? dto.ScheduledTime : dto.StartTime,

            // Priority and status
            Priority = dto.Priority ?? JobPriority.Normal,
            Status = JobStatus.Pending,

            // Recurrence configuration - IsRecurring is computed from RecurrenceType
            RecurrenceType = dto.IsRecurring && dto.RecurrenceType == RecurrenceType.None
                ? RecurrenceType.Daily  // Default to Daily if IsRecurring but no type specified
                : dto.RecurrenceType,
            CronExpression = dto.CronExpression,
            RecurrenceStartDate = dto.RecurrenceStartDate,
            RecurrenceEndDate = dto.RecurrenceEndDate,
            MaxOccurrences = dto.MaxOccurrences,

            // Execution settings
            EstimatedDurationMinutes = dto.EstimatedDurationMinutes ?? 60,
            MaxRetries = dto.MaxRetries,
            RetryDelayMinutes = dto.RetryDelayMinutes,

            // Metadata
            TemplateId = dto.TemplateId,
            Tags = dto.Tags,
            ConfigurationOverrides = dto.ConfigurationOverrides,

            // Audit fields
            CreatedAt = DateTime.UtcNow,
            CreatedDate = DateTime.UtcNow,
            CreatedBy = dto.CreatedBy
        };
    }

    public static void ApplyUpdateDtoToJob(ScheduledJob job, ScheduledJobUpdateDto dto)
    {
        // Core fields
        job.JobName = dto.JobName;
        if (!string.IsNullOrEmpty(dto.Description)) job.Description = dto.Description;
        if (dto.ScraperConfigurationId > 0) job.ScraperConfigurationId = dto.ScraperConfigurationId;

        // Scheduling times
        if (dto.StartTime.HasValue) job.StartTime = dto.StartTime.Value;
        if (dto.EndTime.HasValue) job.EndTime = dto.EndTime.Value;
        if (dto.ScheduledTime != default) job.ScheduledTime = dto.ScheduledTime;

        // Priority and status
        if (dto.Priority.HasValue) job.Priority = dto.Priority.Value;
        if (dto.Status.HasValue) job.Status = dto.Status.Value;

        // Recurrence configuration - IsRecurring is computed from RecurrenceType
        if (dto.RecurrenceType.HasValue)
        {
            job.RecurrenceType = dto.RecurrenceType.Value;
        }
        else if (dto.IsRecurring && job.RecurrenceType == RecurrenceType.None)
        {
            job.RecurrenceType = RecurrenceType.Daily; // Default to Daily if IsRecurring but no type
        }
        else if (!dto.IsRecurring)
        {
            job.RecurrenceType = RecurrenceType.None;
        }
        if (!string.IsNullOrEmpty(dto.CronExpression)) job.CronExpression = dto.CronExpression;
        if (dto.RecurrenceStartDate.HasValue) job.RecurrenceStartDate = dto.RecurrenceStartDate.Value;
        if (dto.RecurrenceEndDate.HasValue) job.RecurrenceEndDate = dto.RecurrenceEndDate.Value;
        if (dto.MaxOccurrences.HasValue) job.MaxOccurrences = dto.MaxOccurrences.Value;

        // Execution settings
        if (dto.EstimatedDurationMinutes.HasValue) job.EstimatedDurationMinutes = dto.EstimatedDurationMinutes.Value;
        if (dto.MaxRetries.HasValue) job.MaxRetries = dto.MaxRetries.Value;
        if (dto.RetryDelayMinutes.HasValue) job.RetryDelayMinutes = dto.RetryDelayMinutes.Value;

        // Metadata
        if (!string.IsNullOrEmpty(dto.Tags)) job.Tags = dto.Tags;
        if (!string.IsNullOrEmpty(dto.ConfigurationOverrides)) job.ConfigurationOverrides = dto.ConfigurationOverrides;

        // Update modified date
        job.LastModifiedDate = DateTime.UtcNow;
    }

    public static ScheduleTemplate MapDtoToTemplate(ScheduleTemplateDto dto)
    {
        return new ScheduleTemplate
        {
            Id = dto.Id,
            Name = dto.Name,
            Description = dto.Description,
            Category = dto.Category,
            IsSystemTemplate = dto.IsSystemTemplate,
            DefaultScraperConfigurationId = dto.DefaultScraperConfigurationId,
            DefaultPriority = dto.DefaultPriority,
            DefaultRecurrenceType = dto.DefaultRecurrenceType,
            DefaultCronExpression = dto.DefaultCronExpression,
            CreatedBy = dto.CreatedBy
        };
    }
}
