using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scheduling;

public class ScheduledJob
{
    public int Id { get; set; }

    // Job Type - determines whether this is a scraper job or system maintenance job
    [Required]
    public JobType JobType { get; set; } = JobType.Scraper;

    // System Job Type - only used when JobType is System
    public SystemJobType SystemJobType { get; set; } = SystemJobType.None;

    // System Job Parameters - JSON configuration for system jobs (e.g., batch size, options)
    [StringLength(2000)]
    public string? SystemJobParameters { get; set; }

    // Is this a system-seeded job that shouldn't be deleted?
    public bool IsSystemJob { get; set; } = false;

    // Scraper Configuration - only required for scraper jobs (nullable for system jobs)
    public int? ScraperConfigurationId { get; set; }
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    [Required]
    public DateTime StartTime { get; set; }

    [Required]
    public DateTime EndTime { get; set; }

    [Required]
    public JobStatus Status { get; set; } = JobStatus.Draft;

    [Required]
    public JobPriority Priority { get; set; } = JobPriority.Normal;

    [StringLength(1000)]
    public string? Description { get; set; }

    // Enhanced Scheduling Properties
    [Required]
    [StringLength(200)]
    public string JobName { get; set; } = string.Empty;

    public RecurrenceType RecurrenceType { get; set; } = RecurrenceType.None;

    [StringLength(100)]
    public string? CronExpression { get; set; }

    public DateTime ScheduledTime { get; set; }
    public DateTime? StartedTime { get; set; }
    public DateTime? CompletedTime { get; set; }

    public DateTime? RecurrenceStartDate { get; set; }
    public DateTime? RecurrenceEndDate { get; set; }
    public DateTime? NextScheduledTime { get; set; }
    public int? MaxOccurrences { get; set; }

    public int RetryCount { get; set; } = 0;
    public int MaxRetries { get; set; } = 3;
    public int RetryDelayMinutes { get; set; } = 5;

    public int SuccessCount { get; set; } = 0;
    public int FailureCount { get; set; } = 0;

    public int TotalExecutions { get; set; } = 0;
    public int TotalSuccessfulExecutions { get; set; } = 0;
    public int TotalFailedExecutions { get; set; } = 0;
    public double SuccessRate => TotalExecutions > 0 ? (double)TotalSuccessfulExecutions / TotalExecutions : 0.0;

    public DateTime? LastRunTime { get; set; }
    public DateTime? NextRunTime { get; set; }
    public DateTime? LastSuccessTime { get; set; }
    public DateTime? LastFailureTime { get; set; }
    public DateTime? LastRetryTime { get; set; }

    // Performance and Quality Metrics
    public int? EstimatedDurationMinutes { get; set; }
    public TimeSpan? EstimatedDuration => EstimatedDurationMinutes.HasValue ? TimeSpan.FromMinutes(EstimatedDurationMinutes.Value) : null;
    public int? ActualDurationMinutes { get; set; }

    [Range(0.0, 1.0)]
    public double? DataQualityScore { get; set; }

    [Range(0.0, 1.0)]
    public double? PerformanceScore { get; set; }

    [Range(0.0, 1.0)]
    public double? ReliabilityScore { get; set; }

    // Configuration and Customization
    [StringLength(1000)]
    public string? ConfigurationOverrides { get; set; }

    [StringLength(500)]
    public string? Tags { get; set; }

    public int? TimeoutMinutes { get; set; } = 60;
    public bool IsRecurring => RecurrenceType != RecurrenceType.None;
    public bool AllowConcurrentExecution { get; set; } = false;
    public bool SendNotificationOnFailure { get; set; } = true;
    public bool SendNotificationOnSuccess { get; set; } = false;

    // Dependency Management
    [StringLength(1000)]
    public string? DependsOnJobIds { get; set; }

    [StringLength(1000)]
    public string? PrerequisiteConditions { get; set; }

    // Resource Management
    [Range(1, 100)]
    public int ResourceWeight { get; set; } = 1;

    [StringLength(200)]
    public string? ResourceTags { get; set; }

    // Hangfire Integration
    [StringLength(100)]
    public string? HangfireJobId { get; set; }

    // Audit Trail
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime LastModifiedDate { get; set; } = DateTime.UtcNow;
    public int? TemplateId { get; set; }
    public DateTime? UpdatedAt { get; set; }

    public int CreatedBy { get; set; }
    public int? UpdatedBy { get; set; }

    [StringLength(1000)]
    public string? LastErrorMessage { get; set; }

    public DateTime? LastErrorTime { get; set; }

    // Archive and Cleanup
    public bool IsArchived { get; set; } = false;
    public DateTime? ArchivedAt { get; set; }

    // Navigation Properties
    public virtual ICollection<ScheduledJobExecution> Executions { get; set; } = new List<ScheduledJobExecution>();
    public virtual ICollection<ScheduleConflict> PrimaryConflicts { get; set; } = new List<ScheduleConflict>();
    public virtual ICollection<ScheduleConflict> SecondaryConflicts { get; set; } = new List<ScheduleConflict>();
    public virtual ICollection<ScheduleConflict> Conflicts { get; set; } = new List<ScheduleConflict>();
    public virtual User? User { get; set; }
    public virtual ScheduleTemplate? Template { get; set; }

    // Helper Methods
    public bool IsOverdue => Status == JobStatus.Scheduled && ScheduledTime < DateTime.UtcNow;
    public bool CanBeRetried => Status == JobStatus.Failed && RetryCount < MaxRetries;
    public TimeSpan? GetEstimatedRuntime() => EstimatedDurationMinutes.HasValue ? TimeSpan.FromMinutes(EstimatedDurationMinutes.Value) : null;
    public TimeSpan? GetActualRuntime() => StartedTime.HasValue && CompletedTime.HasValue ? CompletedTime.Value - StartedTime.Value : null;
}
