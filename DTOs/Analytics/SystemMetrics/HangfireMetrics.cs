namespace SailNexus.DTOs.Analytics.SystemMetrics;

public class HangfireMetrics
{
    public long Enqueued { get; set; }
    public long Scheduled { get; set; }
    public long Processing { get; set; }
    public long Succeeded { get; set; }
    public long Failed { get; set; }
    public List<FailedJobSummary> RecentFailures { get; set; } = new();
}

public class FailedJobSummary
{
    public string JobId { get; set; } = string.Empty;
    public string Method { get; set; } = string.Empty;
    public DateTime? FailedAt { get; set; }
    public string? ExceptionType { get; set; }
    public string? ExceptionMessage { get; set; }
}
