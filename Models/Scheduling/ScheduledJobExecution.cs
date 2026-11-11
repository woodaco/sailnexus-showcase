using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scheduling;

public class ScheduledJobExecution
{
    public int Id { get; set; }

    [Required]
    public int ScheduledJobId { get; set; }

    public ScheduledJob? ScheduledJob { get; set; }

    [Required]
    public DateTime StartedAt { get; set; }

    public DateTime? CompletedAt { get; set; }

    [Required]
    public JobStatus Status { get; set; }

    [StringLength(1000)]
    public string? Result { get; set; }

    [StringLength(2000)]
    public string? ErrorMessage { get; set; }

    [StringLength(500)]
    public string? LogFilePath { get; set; }

    // Performance metrics
    public double? DurationSeconds { get; set; }

    public double? CpuUsagePercent { get; set; }

    public double? MemoryUsageMB { get; set; }

    public double? NetworkUsageKB { get; set; }

    // Scraper-specific metrics
    public int? RecordsProcessed { get; set; }

    public int? RecordsCreated { get; set; }

    public int? RecordsUpdated { get; set; }

    public int? RecordsSkipped { get; set; }

    public int? ErrorsEncountered { get; set; }

    // Quality metrics
    public double? DataQualityScore { get; set; }

    public double? CompletionPercentage { get; set; }

    // Additional metadata
    [StringLength(1000)]
    public string? AdditionalMetrics { get; set; } // JSON object for extensible metrics

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public bool IsRunning => Status == JobStatus.Running;

    public bool IsCompleted => Status == JobStatus.Completed || Status == JobStatus.Failed || Status == JobStatus.Cancelled;

    public TimeSpan? ActualDuration => CompletedAt.HasValue ? CompletedAt.Value - StartedAt : null;
}
