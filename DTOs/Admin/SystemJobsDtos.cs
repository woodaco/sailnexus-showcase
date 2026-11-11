namespace SailNexus.DTOs.Admin;

/// <summary>
/// DTO for a Hangfire system job
/// </summary>
public class SystemJobDto
{
    public string JobId { get; set; } = null!;
    public string JobType { get; set; } = null!;
    public string Method { get; set; } = null!;
    public string Status { get; set; } = null!; // Enqueued, Processing, Scheduled, Succeeded, Failed, Deleted
    public int FailureCount { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? ScheduledFor { get; set; }
    public DateTime? StartedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? ExceptionType { get; set; }
    public string? ExceptionMessage { get; set; }
    public string? Queue { get; set; }
}

/// <summary>
/// DTO for a Hangfire recurring job
/// </summary>
public class SystemRecurringJobDto
{
    public string Id { get; set; } = null!;
    public string Method { get; set; } = null!;
    public string CronExpression { get; set; } = null!;
    public string? TimeZone { get; set; }
    public DateTime? LastExecution { get; set; }
    public DateTime? NextExecution { get; set; }
    public string? LastJobStatus { get; set; }
    public int TotalExecutions { get; set; }
    public int SuccessfulExecutions { get; set; }
    public int FailedExecutions { get; set; }
    public string? Queue { get; set; }
}

/// <summary>
/// DTO for system jobs summary
/// </summary>
public class SystemJobsSummaryDto
{
    public int Enqueued { get; set; }
    public int Processing { get; set; }
    public int Scheduled { get; set; }
    public int Succeeded { get; set; }
    public int Failed { get; set; }
    public List<SystemJobDto> RecentJobs { get; set; } = new();
    public List<SystemRecurringJobDto> RecurringJobs { get; set; } = new();
}

/// <summary>
/// Request to trigger a job immediately
/// </summary>
public class TriggerJobRequest
{
    public string JobId { get; set; } = null!;
}

