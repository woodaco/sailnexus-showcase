using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scheduling;

public class ScheduleTemplate
{
    public int Id { get; set; }

    [Required]
    [StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [Required]
    public JobPriority DefaultPriority { get; set; } = JobPriority.Normal;

    [Required]
    public RecurrenceType DefaultRecurrenceType { get; set; } = RecurrenceType.None;

    [StringLength(100)]
    public string? DefaultCronExpression { get; set; }

    [Required]
    public int DefaultDurationMinutes { get; set; } = 60;

    public int DefaultMaxRetries { get; set; } = 3;

    public int DefaultRetryDelayMinutes { get; set; } = 5;

    [StringLength(1000)]
    public string? DefaultTags { get; set; } // JSON array

    [StringLength(1000)]
    public string? ConfigurationDefaults { get; set; } // JSON object with default settings

    public int? DefaultScraperConfigurationId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Template metadata
    [Required]
    public int CreatedBy { get; set; }

    public User? CreatedByUser { get; set; }

    [Required]
    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime? ModifiedDate { get; set; }

    public int? ModifiedBy { get; set; }

    public User? ModifiedByUser { get; set; }

    // Usage tracking
    public int TimesUsed { get; set; } = 0;

    public DateTime? LastUsedDate { get; set; }

    public bool IsActive { get; set; } = true;

    public bool IsSystemTemplate { get; set; } = false;

    // Category and organization
    [StringLength(50)]
    public string? Category { get; set; }

    [StringLength(1000)]
    public string? Keywords { get; set; } // JSON array for searchability

    // Validation and constraints
    [StringLength(1000)]
    public string? ValidationRules { get; set; } // JSON object with validation constraints

    // Navigation properties
    public List<ScheduledJob> ScheduledJobs { get; set; } = new();

    // Helper methods
    public void IncrementUsage()
    {
        TimesUsed++;
        LastUsedDate = DateTime.UtcNow;
    }

    public ScheduledJob CreateJobFromTemplate(int scraperConfigurationId, DateTime startTime, int createdBy)
    {
        var endTime = startTime.AddMinutes(DefaultDurationMinutes);

        return new ScheduledJob
        {
            ScraperConfigurationId = scraperConfigurationId,
            StartTime = startTime,
            EndTime = endTime,
            Priority = DefaultPriority,
            RecurrenceType = DefaultRecurrenceType,
            CronExpression = DefaultCronExpression,
            MaxRetries = DefaultMaxRetries,
            RetryDelayMinutes = DefaultRetryDelayMinutes,
            Tags = DefaultTags,
            CreatedBy = createdBy,
            TemplateId = Id,
            Status = JobStatus.Draft,
            EstimatedDurationMinutes = DefaultDurationMinutes
        };
    }
}
