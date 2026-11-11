using Microsoft.Extensions.Diagnostics.HealthChecks;
using SailNexus.Monitoring;

namespace SailNexus.DTOs.Analytics;

/// <summary>
/// DTO for system health status with metrics
/// </summary>
public class SystemHealthStatus
{
    public DateTime CheckTime { get; set; } = DateTime.UtcNow;
    public HealthStatus OverallStatus { get; set; } = HealthStatus.Healthy;
    public bool IsHealthy { get; set; } = true;
    public double HealthPercentage { get; set; } = 100.0;
    public TimeSpan ResponseTime { get; set; }
    public string? ErrorMessage { get; set; }
    public Dictionary<string, MonitoringServiceHealthStatus> ServiceStatuses { get; set; } = new();
    public Dictionary<string, object> SystemMetrics { get; set; } = new();
}

/// <summary>
/// DTO for health check results
/// </summary>
public class HealthCheckResult
{
    public bool IsHealthy { get; set; }
    public HealthStatus Status { get; set; } = HealthStatus.Healthy;
    public string? ErrorMessage { get; set; }
    public Dictionary<string, object>? Details { get; set; }
}

/// <summary>
/// DTO for health trends over time
/// </summary>
public class HealthTrends
{
    public TimeSpan Period { get; set; }
    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public Dictionary<string, ServiceHealthTrend> ServiceTrends { get; set; } = new();
}

public class ServiceHealthTrend
{
    public string ServiceName { get; set; } = string.Empty;
    public int TotalChecks { get; set; }
    public int SuccessfulChecks { get; set; }
    public int FailedChecks { get; set; }
    public TimeSpan AverageResponseTime { get; set; }
    public double UptimePercentage { get; set; }
    public List<HealthPoint> HealthPoints { get; set; } = new();
}

/// <summary>
/// DTO for individual health check point in time
/// </summary>
public class HealthPoint
{
    public DateTime Timestamp { get; set; }
    public bool IsHealthy { get; set; }
    public TimeSpan ResponseTime { get; set; }
}

public class DegradationStatus
{
    public string ServiceName { get; set; } = string.Empty;
    public bool IsInDegradedMode { get; set; }
    public string Reason { get; set; } = string.Empty;
    public DateTime StartedAt { get; set; }
    public TimeSpan? TimeRemaining { get; set; }
    public DateTime? EstimatedRecovery { get; set; }
}

public enum CircuitBreakerStatus
{
    Closed,
    Open,
    HalfOpen,
    ForcedOpen
}

public class ResilienceOptions
{
    public int MaxRetries { get; set; } = 3;
    public TimeSpan BaseDelay { get; set; } = TimeSpan.FromMilliseconds(100);
    public TimeSpan MaxDelay { get; set; } = TimeSpan.FromSeconds(30);
    public TimeSpan Timeout { get; set; } = TimeSpan.FromSeconds(30);
    public int CircuitBreakerThreshold { get; set; } = 5;
    public TimeSpan CircuitBreakerTimeout { get; set; } = TimeSpan.FromMinutes(1);
    public bool EnableJitter { get; set; } = true;

    public static ResilienceOptions DatabaseDefault => new()
    {
        MaxRetries = 3,
        BaseDelay = TimeSpan.FromMilliseconds(100),
        MaxDelay = TimeSpan.FromSeconds(5),
        Timeout = TimeSpan.FromSeconds(30),
        CircuitBreakerThreshold = 5,
        CircuitBreakerTimeout = TimeSpan.FromMinutes(2)
    };

    public static ResilienceOptions ExternalServiceDefault => new()
    {
        MaxRetries = 2,
        BaseDelay = TimeSpan.FromMilliseconds(200),
        MaxDelay = TimeSpan.FromSeconds(10),
        Timeout = TimeSpan.FromSeconds(15),
        CircuitBreakerThreshold = 3,
        CircuitBreakerTimeout = TimeSpan.FromMinutes(1)
    };

    public static ResilienceOptions Default => ExternalServiceDefault;
}