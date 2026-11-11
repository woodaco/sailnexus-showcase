using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scheduling;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleConflictDto
{
    public int Id { get; set; }
    public int PrimaryJobId { get; set; }
    public int ConflictingJobId { get; set; }
    public string? PrimaryJobName { get; set; }
    public string? ConflictingJobName { get; set; }
    public ConflictType ConflictType { get; set; }
    public ConflictType Type { get; set; }
    public string Message { get; set; } = string.Empty;
    public DateTime ConflictTime { get; set; }
    public DateTime ConflictStartTime { get; set; }
    public DateTime ConflictEndTime { get; set; }
    public string Description { get; set; } = string.Empty;
    public string? DetailedDescription { get; set; }
    public bool IsResolved { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ResolvedDate { get; set; }
    public string? ResolutionMethod { get; set; }
    public string? ResolutionNotes { get; set; }
    public DateTime DetectedAt { get; set; }
    public DateTime DetectedDate { get; set; }
    public double ImpactScore { get; set; }
    public string? ImpactAnalysis { get; set; }
    public bool CanAutoResolve { get; set; }
    public string? AutoResolutionMethod { get; set; }
    public bool AutoResolutionSucceeded { get; set; }
    public List<ConflictingScraperDto> ConflictingScrapers { get; set; } = new();
    public ConflictSeverity Severity { get; set; }
    public List<string> Suggestions { get; set; } = new();
    public List<string> SuggestedResolutions { get; set; } = new();
    public List<ConflictingJobDto>? ConflictingJobs { get; set; }
}

public class ConflictingJobDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateTime ScheduledStart { get; set; }
    public DateTime ScheduledEnd { get; set; }
    public string Status { get; set; } = string.Empty;
}