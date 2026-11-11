namespace SailNexus.Monitoring;

public class ServiceHealthStatus
{
    public string ServiceName { get; set; } = string.Empty;
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "Unknown";
    public DateTime LastCheckTime { get; set; } = DateTime.UtcNow;
    public TimeSpan? ResponseTime { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object> Metadata { get; set; } = new();
    public int ConsecutiveFailures { get; set; }
    public double HealthScore { get; set; } = 100.0;
}