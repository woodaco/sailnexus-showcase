using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.Scheduling;

public class ScheduleConflict
{
    public int Id { get; set; }

    [Required]
    public int PrimaryJobId { get; set; }

    public ScheduledJob? PrimaryJob { get; set; }

    [Required]
    public int ConflictingJobId { get; set; }

    public ScheduledJob? ConflictingJob { get; set; }

    [Required]
    public ConflictType Type { get; set; }

    [Required]
    public ConflictSeverity Severity { get; set; }

    [Required]
    public DateTime ConflictStartTime { get; set; }

    [Required]
    public DateTime ConflictEndTime { get; set; }

    [Required]
    [StringLength(500)]
    public string Message { get; set; } = string.Empty;

    [StringLength(1000)]
    public string? DetailedDescription { get; set; }

    [StringLength(2000)]
    public string? SuggestedResolutions { get; set; } // JSON array of resolution options

    // Resolution tracking
    public bool IsResolved { get; set; } = false;

    public DateTime? ResolvedDate { get; set; }

    public int? ResolvedBy { get; set; }

    [StringLength(500)]
    public string? ResolutionMethod { get; set; }

    [StringLength(1000)]
    public string? ResolutionNotes { get; set; }

    // Detection metadata
    [Required]
    public DateTime DetectedDate { get; set; } = DateTime.UtcNow;

    public int? DetectedBy { get; set; } // User ID who triggered the detection, null for system

    // Impact analysis
    public double? ImpactScore { get; set; } // 0-100 score indicating conflict severity

    public int? AffectedResourceCount { get; set; }

    [StringLength(1000)]
    public string? ImpactAnalysis { get; set; } // JSON object with detailed impact metrics

    // Auto-resolution
    public bool CanAutoResolve { get; set; } = false;

    public DateTime? AutoResolutionAttemptDate { get; set; }

    public bool AutoResolutionSucceeded { get; set; } = false;

    [StringLength(500)]
    public string? AutoResolutionMethod { get; set; }

    // Helper methods
    public TimeSpan ConflictDuration => ConflictEndTime - ConflictStartTime;

    public bool IsCurrentlyActive => DateTime.UtcNow >= ConflictStartTime && DateTime.UtcNow <= ConflictEndTime && !IsResolved;

    public void MarkResolved(string method, string? notes = null, int? resolvedBy = null)
    {
        IsResolved = true;
        ResolvedDate = DateTime.UtcNow;
        ResolutionMethod = method;
        ResolutionNotes = notes;
        ResolvedBy = resolvedBy;
    }
}
