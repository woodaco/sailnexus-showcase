namespace SailNexus.DTOs.Semantic;

/// <summary>
/// DTO for semantic intelligence system health
/// </summary>
public class SemanticIntelligenceHealthDto
{
    public bool IsHealthy { get; set; }
    public string OverallStatus { get; set; } = "";
    public decimal HealthScore { get; set; }
    public DateTime LastHealthCheck { get; set; }

    /// <summary>
    /// Individual component health status
    /// </summary>
    public List<ComponentHealthDto> ComponentHealth { get; set; } = new();
    public ComponentHealthDto ClusteringEngine { get; set; } = new();
    public ComponentHealthDto RecommendationEngine { get; set; } = new();
    public ComponentHealthDto LearningSystem { get; set; } = new();
    public ComponentHealthDto MarketIntelligence { get; set; } = new();
    public ComponentHealthDto VectorService { get; set; } = new();
    public ComponentHealthDto PythonService { get; set; } = new();

    public PerformanceIndicatorsDto PerformanceIndicators { get; set; } = new();

    /// <summary>
    /// System alerts and issues
    /// </summary>
    public List<HealthAlertDto> Alerts { get; set; } = new();

    /// <summary>
    /// System errors
    /// </summary>
    public List<string> Errors { get; set; } = new();

    public ResourceUtilizationDto ResourceUtilization { get; set; } = new();
}

/// <summary>
/// DTO for component health status
/// </summary>
public class ComponentHealthDto
{
    public string ComponentName { get; set; } = "";
    public bool IsHealthy { get; set; }
    public string Status { get; set; } = "";
    public string? Details { get; set; }
    public double? ResponseTime { get; set; }
    public decimal HealthScore { get; set; }
    public bool IsOperational { get; set; }
    public string? ErrorMessage { get; set; }
    public DateTime LastChecked { get; set; }
    public DateTime? LastSuccessfulOperation { get; set; }
    public Dictionary<string, object> Metrics { get; set; } = new();
}

public class PerformanceIndicatorsDto
{
    public decimal AverageResponseTime { get; set; }
    public decimal ThroughputPerMinute { get; set; }
    public decimal SuccessRate { get; set; }
    public decimal ErrorRate { get; set; }
    public decimal QualityScore { get; set; }
    public decimal UserSatisfactionScore { get; set; }
}

/// <summary>
/// DTO for health alerts
/// </summary>
public class HealthAlertDto
{
    public string AlertType { get; set; } = "";
    public string Severity { get; set; } = "";
    public string Component { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime Timestamp { get; set; }
    public bool IsAcknowledged { get; set; }
    public string? RecommendedAction { get; set; }
}

public class ResourceUtilizationDto
{
    public decimal CpuUsagePercent { get; set; }
    public decimal MemoryUsagePercent { get; set; }
    public decimal DiskUsagePercent { get; set; }
    public decimal NetworkThroughputMbps { get; set; }
    public int ActiveConnections { get; set; }
    public int QueuedRequests { get; set; }
    public decimal CacheHitRate { get; set; }
}