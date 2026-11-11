using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Scheduling;

public class ScheduleRequest
{
    [Required]
    public string CronExpression { get; set; } = string.Empty;

    public string? TimeZone { get; set; }

    public int MaxConcurrentRuns { get; set; } = 1;

    public int PriorityLevel { get; set; } = 5; // 1-10 scale

    public bool EnableConflictDetection { get; set; } = true;

    public bool EnableLoadBalancing { get; set; } = true;

    public int MaxRetryAttempts { get; set; } = 3;

    public int RetryDelayMinutes { get; set; } = 5;

    public List<string> ExcludedDates { get; set; } = new(); // ISO date strings

    public List<TimeWindowDto> MaintenanceWindows { get; set; } = new();

    public ResourceLimitsDto ResourceLimits { get; set; } = new();
}

public class TimeWindowDto
{
    public string StartTime { get; set; } = string.Empty; // HH:mm format
    public string EndTime { get; set; } = string.Empty; // HH:mm format
    public List<DayOfWeek> DaysOfWeek { get; set; } = new();
    public string? Description { get; set; }
}

public class ResourceLimitsDto
{
    public int MaxMemoryMB { get; set; } = 0; // 0 = no limit
    public int MaxCpuPercentage { get; set; } = 0; // 0 = no limit
    public int MaxDurationMinutes { get; set; } = 60; // Default 1 hour timeout
}