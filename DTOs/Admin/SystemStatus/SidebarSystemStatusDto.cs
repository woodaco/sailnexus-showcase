namespace SailNexus.DTOs.Admin.SystemStatus;

/// <summary>
/// Compact, multi-source snapshot rendered in the admin sidebar
/// "System Status" widget. Every section is nullable — if the
/// underlying source throws or is unavailable, the section is null
/// and the frontend renders "—" rather than a fake zero.
/// </summary>
public sealed class SidebarSystemStatusDto
{
    public DateTime CollectedAtUtc { get; init; }
    public SystemHealthLevel Health { get; init; }
    public string? HealthReason { get; init; }
    public ScrapersSection? Scrapers { get; init; }
    public LlmSection? Llm { get; init; }
    public ManagedLlmSection? ManagedLlm { get; init; }
    public EnrichmentSection? Enrichment { get; init; }
    public HangfireSection? Hangfire { get; init; }
    public ResourcesSection? Resources { get; init; }
}

public sealed class ScrapersSection
{
    public int RunningNow { get; init; }
    public int EnabledTotal { get; init; }
    public int ErrorsLastHour { get; init; }
}

public sealed class LlmSection
{
    public int Requests5m { get; init; }
    public int Errors5m { get; init; }
    public double SuccessRate5m { get; init; }
    public double AvgDurationMs5m { get; init; }
}

public sealed class ManagedLlmSection
{
    public int Total { get; init; }
    public int Running { get; init; }
    public int Healthy { get; init; }
}

public sealed class EnrichmentSection
{
    public int Running { get; init; }
    public int FailedLastHour { get; init; }
    public int DeadLetterCount { get; init; }
}

public sealed class HangfireSection
{
    public long Enqueued { get; init; }
    public long Failed { get; init; }
}

public sealed class ResourcesSection
{
    public double BackendCpuPercent { get; init; }
    public long BackendMemoryBytes { get; init; }
    public double StackCpuPercent { get; init; }
    public long StackMemoryBytes { get; init; }
    public int? UnhealthyContainerCount { get; init; }
}

public enum SystemHealthLevel
{
    Healthy = 0,
    Degraded = 1,
    Critical = 2,
}
