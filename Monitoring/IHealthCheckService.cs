using SailNexus.DTOs.Analytics;

namespace SailNexus.Monitoring;

public interface IHealthCheckService
{
    Task<SystemHealthStatus> GetSystemHealthAsync(CancellationToken cancellationToken = default);

    Task<MonitoringServiceHealthStatus> GetServiceHealthAsync(string serviceName, CancellationToken cancellationToken = default);

    Task<Dictionary<string, MonitoringServiceHealthStatus>> GetAllServicesHealthAsync(CancellationToken cancellationToken = default);

    void RegisterHealthCheck(string name, Func<Task<MonitoringServiceHealthStatus>> healthCheck);

    Task<List<HealthCheckHistory>> GetHealthHistoryAsync(string serviceName, TimeSpan period, CancellationToken cancellationToken = default);
}

public class MonitoringServiceHealthStatus
{
    public string ServiceName { get; set; } = string.Empty;
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "Unknown";
    public string? ErrorMessage { get; set; }
    public DateTime CheckTime { get; set; } = DateTime.UtcNow;
    public TimeSpan ResponseTime { get; set; }
    public Dictionary<string, object> Details { get; set; } = new();
    public List<string> Dependencies { get; set; } = new();
    public ServiceHealthLevel Level { get; set; } = ServiceHealthLevel.Unknown;
}

public class HealthCheckHistory
{
    public string ServiceName { get; set; } = string.Empty;
    public DateTime CheckTime { get; set; }
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = string.Empty;
    public TimeSpan ResponseTime { get; set; }
    public string? ErrorMessage { get; set; }
}

public enum ServiceHealthLevel
{
    Unknown,
    Critical,  // System cannot function without this service
    Important, // System functionality degraded without this service
    Optional   // System can function normally without this service
}