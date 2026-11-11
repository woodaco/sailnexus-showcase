namespace SailNexus.DTOs.Analytics.SystemMetrics;

public class ContainerMetric
{
    public string Name { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public double CpuPercent { get; set; }
    public ulong MemoryBytes { get; set; }

    /// <summary>
    /// Null when the container has no explicit cgroup memory cap — Docker
    /// reports host RAM in that case, which renders a misleading 99% bar
    /// for unconstrained services like sqlserver. Frontend hides the bar
    /// and shows raw bytes when this is null.
    /// </summary>
    public ulong? MemoryLimitBytes { get; set; }

    public double MemoryPercent { get; set; }
    public ulong NetworkRxBytes { get; set; }
    public ulong NetworkTxBytes { get; set; }

    /// <summary>
    /// Visual grouping for the dashboard — backend renders sections
    /// (Application / Infrastructure / Managed LLM / Other) so the panel
    /// stays organised regardless of how Docker orders its API response.
    /// </summary>
    public ContainerCategory Category { get; set; } = ContainerCategory.Other;

    /// <summary>Compose project label (com.docker.compose.project), if any.</summary>
    public string? ComposeProject { get; set; }

    /// <summary>Compose service label (com.docker.compose.service), if any.</summary>
    public string? ComposeService { get; set; }

    /// <summary>
    /// True when the container is the backend's own host container — the
    /// dashboard hides Stop/Restart for this entry to prevent a self-DoS
    /// where stopping the backend kills the very page rendering the button.
    /// </summary>
    public bool IsSelf { get; set; }
}

public enum ContainerCategory
{
    Application,
    Infrastructure,
    ManagedLlm,
    Other,
}
