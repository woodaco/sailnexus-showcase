namespace SailNexus.DTOs.Scheduling;

/// <summary>
/// Request DTO for cleanup operations that remove old completed jobs.
/// </summary>
public class CleanupRequest
{
    /// <summary>
    /// Number of days of completed job history to retain.
    /// Jobs older than this will be removed. Default: 30 days.
    /// </summary>
    public int DaysToKeep { get; set; } = 30;
}

/// <summary>
/// Request DTO for archiving old job executions.
/// </summary>
public class ArchiveExecutionsRequest
{
    /// <summary>
    /// Maximum number of execution records to keep per job.
    /// Older executions beyond this limit will be archived. Default: 100.
    /// </summary>
    public int MaxExecutionsPerJob { get; set; } = 100;
}

/// <summary>
/// Request DTO for retrying failed jobs.
/// </summary>
public class RetryFailedRequest
{
    /// <summary>
    /// Maximum number of retry attempts per failed job.
    /// Jobs that have already exceeded this will not be retried. Default: 3.
    /// </summary>
    public int MaxRetries { get; set; } = 3;
}

/// <summary>
/// Request DTO for analytics report generation.
/// </summary>
public class AnalyticsRequest
{
    /// <summary>
    /// Start date for the analytics period.
    /// </summary>
    public DateTime StartDate { get; set; }

    /// <summary>
    /// End date for the analytics period.
    /// </summary>
    public DateTime EndDate { get; set; }
}

/// <summary>
/// Request DTO for schedule forecast generation.
/// </summary>
public class ForecastRequest
{
    /// <summary>
    /// Number of days to forecast into the future. Default: 7 days.
    /// </summary>
    public int ForecastDays { get; set; } = 7;
}

/// <summary>
/// Request DTO for capacity planning report.
/// </summary>
public class CapacityPlanningRequest
{
    /// <summary>
    /// Planning horizon date - how far into the future to plan.
    /// Default: 30 days from now.
    /// </summary>
    public DateTime? PlanningHorizon { get; set; }
}

/// <summary>
/// Response DTO for maintenance health check results.
/// </summary>
public class MaintenanceHealthDto
{
    /// <summary>
    /// Whether the scheduling system is healthy.
    /// </summary>
    public bool IsHealthy { get; set; }

    /// <summary>
    /// The current health status.
    /// </summary>
    public string Status { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable description of the health status.
    /// </summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp of the health check.
    /// </summary>
    public DateTime CheckedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Any warnings or issues detected during the health check.
    /// </summary>
    public List<string> Warnings { get; set; } = new();
}

/// <summary>
/// Response DTO for maintenance operation results.
/// </summary>
public class MaintenanceResultDto
{
    /// <summary>
    /// Whether the maintenance operation succeeded.
    /// </summary>
    public bool Success { get; set; }

    /// <summary>
    /// Number of items affected by the operation.
    /// </summary>
    public int AffectedCount { get; set; }

    /// <summary>
    /// Human-readable message describing the result.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Timestamp when the operation completed.
    /// </summary>
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
