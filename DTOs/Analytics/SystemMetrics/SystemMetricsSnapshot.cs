namespace SailNexus.DTOs.Analytics.SystemMetrics;

/// <summary>
/// Multi-source operator snapshot: Docker container stats, Hangfire queue
/// depth, Redis server info, SQL Server DMV counters, and in-process GC/CPU.
/// Each section is independently nullable — one source's failure must not
/// take the others down.
/// </summary>
public class SystemMetricsSnapshot
{
    public DateTime CollectedAt { get; set; }
    public ContainerMetrics? Containers { get; set; }
    public HangfireMetrics? Hangfire { get; set; }
    public RedisMetrics? Redis { get; set; }
    public SqlMetrics? Sql { get; set; }
    public ProcessMetrics? Process { get; set; }
}

public class ContainerMetrics
{
    public bool Available { get; set; }
    public List<ContainerMetric> Items { get; set; } = new();

    /// <summary>
    /// Compose project this backend is scoped to (the value of
    /// <c>ManagedLlm:ComposeProjectLabel</c>). Surfaced so the dashboard
    /// can label the panel — visually unambiguous which stack the
    /// admin is looking at when dev / e2e overlap during a transition.
    /// </summary>
    public string? Scope { get; set; }

    /// <summary>
    /// True when the admin Start / Stop / Restart endpoints are
    /// enabled. Driven by <c>ManagedLlm:AllowContainerActions</c> on
    /// the backend; the dashboard hides the buttons when false.
    /// </summary>
    public bool ActionsEnabled { get; set; }
}
