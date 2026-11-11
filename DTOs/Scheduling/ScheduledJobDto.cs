using SailNexus.Models.Scheduling;

namespace SailNexus.DTOs.Scheduling;

public class ScheduledJobDto
{
    public int Id { get; set; }

    // Job Type - determines whether this is a scraper job or system maintenance job
    public JobType JobType { get; set; } = JobType.Scraper;
    public SystemJobType SystemJobType { get; set; } = SystemJobType.None;
    public string? SystemJobParameters { get; set; }
    public bool IsSystemJob { get; set; }

    // Scraper Configuration - nullable for system jobs
    public int? ScraperConfigurationId { get; set; }
    public string ScraperName { get; set; } = "N/A";
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public required string Status { get; set; }

    // Enhanced Properties
    public string JobName { get; set; } = string.Empty;
    public string? Description { get; set; }
    public JobStatus JobStatus { get; set; }
    public JobPriority Priority { get; set; }
    public DateTime ScheduledTime { get; set; }
    public bool IsRecurring { get; set; }
    public RecurrenceType RecurrenceType { get; set; }
    public string? CronExpression { get; set; }
    public DateTime? RecurrenceStartDate { get; set; }
    public DateTime? RecurrenceEndDate { get; set; }
    public DateTime? NextScheduledTime { get; set; }
    public int? MaxOccurrences { get; set; }
    public DateTime? StartedTime { get; set; }
    public DateTime? CompletedTime { get; set; }
    public int? EstimatedDurationMinutes { get; set; }
    public int? ActualDurationMinutes { get; set; }
    public int MaxRetries { get; set; }
    public int RetryCount { get; set; }
    public int RetryDelayMinutes { get; set; }
    public DateTime? LastRetryTime { get; set; }
    public int TotalExecutions { get; set; }
    public int TotalSuccessfulExecutions { get; set; }
    public int TotalFailedExecutions { get; set; }
    public double SuccessRate { get; set; }
    public int SuccessCount { get; set; }
    public int FailureCount { get; set; }
    public DateTime? LastRunTime { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastSuccessTime { get; set; }
    public DateTime? LastFailureTime { get; set; }
    public int CreatedBy { get; set; }
    public int? TemplateId { get; set; }
    public string? Tags { get; set; }
    public string? ConfigurationOverrides { get; set; }
    public string? HangfireJobId { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime LastModifiedDate { get; set; }

    // Helper Properties
    public bool IsOverdue { get; set; }
    public bool CanBeRetried { get; set; }
    public TimeSpan? EstimatedRuntime { get; set; }
    public TimeSpan? ActualRuntime { get; set; }

    // Template Information (for display)
    public string? TemplateName { get; set; }

    // User Information
    public string? CreatedByUserName { get; set; }
}

public class ScheduledJobCreateDto
{
    public required string JobName { get; set; }
    public string? Description { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public JobPriority? Priority { get; set; }
    public DateTime ScheduledTime { get; set; }
    public bool IsRecurring { get; set; } = false;
    public RecurrenceType RecurrenceType { get; set; } = RecurrenceType.None;
    public string? CronExpression { get; set; }
    public DateTime? RecurrenceStartDate { get; set; }
    public DateTime? RecurrenceEndDate { get; set; }
    public int? MaxOccurrences { get; set; }
    public int? EstimatedDurationMinutes { get; set; }
    public int MaxRetries { get; set; } = 3;
    public int RetryDelayMinutes { get; set; } = 5;
    public int CreatedBy { get; set; }
    public int? TemplateId { get; set; }
    public string? Tags { get; set; }
    public string? ConfigurationOverrides { get; set; }
    public bool OptimizeScheduling { get; set; } = false;
}

public class ScheduledJobUpdateDto
{
    public required string JobName { get; set; }
    public string? Description { get; set; }
    public int? ScraperConfigurationId { get; set; }
    public DateTime? StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public JobPriority? Priority { get; set; }
    public JobStatus? Status { get; set; }
    public DateTime ScheduledTime { get; set; }
    public bool IsRecurring { get; set; }
    public RecurrenceType? RecurrenceType { get; set; }
    public string? CronExpression { get; set; }
    public DateTime? RecurrenceStartDate { get; set; }
    public DateTime? RecurrenceEndDate { get; set; }
    public int? MaxOccurrences { get; set; }
    public int? EstimatedDurationMinutes { get; set; }
    public int? MaxRetries { get; set; }
    public int? RetryDelayMinutes { get; set; }
    public int? TemplateId { get; set; }
    public string? Tags { get; set; }
    public string? ConfigurationOverrides { get; set; }
}

public class ScheduledJobExecutionDto
{
    public int Id { get; set; }
    public int ScheduledJobId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public JobStatus Status { get; set; }
    public string? Result { get; set; }
    public string? ErrorMessage { get; set; }
    public double? DurationSeconds { get; set; }
    public double? CpuUsagePercent { get; set; }
    public double? MemoryUsageMB { get; set; }
    public double? NetworkUsageKB { get; set; }
    public int? RecordsProcessed { get; set; }
    public int? ItemsProcessed { get; set; }
    public double? DataQualityScore { get; set; }
    public double? CompletionPercentage { get; set; }
    public string? LogFilePath { get; set; }
    public string? AdditionalMetrics { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public TimeSpan? Duration { get; set; }
    public TimeSpan? EstimatedDuration { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime CreatedDate { get; set; }
}

public class ScheduleTemplateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? Category { get; set; }
    public JobPriority DefaultPriority { get; set; }
    public int DefaultDurationMinutes { get; set; }
    public RecurrenceType DefaultRecurrenceType { get; set; }
    public string? DefaultCronExpression { get; set; }
    public string? DefaultTags { get; set; }
    public string? ConfigurationDefaults { get; set; }
    public int? DefaultScraperConfigurationId { get; set; }
    public DateTime CreatedAt { get; set; }
    public int DefaultMaxRetries { get; set; }
    public int DefaultRetryDelayMinutes { get; set; }
    public string? ValidationRules { get; set; }
    public string? Keywords { get; set; }
    public bool IsActive { get; set; }
    public bool IsSystemTemplate { get; set; }
    public int CreatedBy { get; set; }
    public string? CreatedByUserName { get; set; }
    public int? ModifiedBy { get; set; }
    public string? ModifiedByUserName { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? ModifiedDate { get; set; }
    public DateTime? LastUsedDate { get; set; }
    public int TimesUsed { get; set; }
}

