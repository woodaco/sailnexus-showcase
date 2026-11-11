namespace SailNexus.DTOs.Common;

/// <summary>
/// Aggregate + per-server metrics from the Python LLM router.
/// Backs the admin-UI LLM-test panel and any operator dashboard that
/// needs a real picture of queue depth, worker availability, and
/// per-server resource pressure. Values that the underlying router
/// does not expose are null — never invented.
/// </summary>
public class LlmLoadBalancerMetricsDto
{
    /// <summary>Workers currently admitting traffic (circuit closed/half-open).</summary>
    public int ActiveWorkers { get; set; }

    /// <summary>Total configured workers.</summary>
    public int TotalWorkers { get; set; }

    /// <summary>Sum of queued requests across all workers.</summary>
    public int QueueDepth { get; set; }

    /// <summary>Sum of in-flight requests across all workers.</summary>
    public int ActiveRequests { get; set; }

    /// <summary>Weighted-average request duration across workers (ms).</summary>
    public decimal AvgDurationMs { get; set; }

    /// <summary>Weighted-average success rate across workers (0-1).</summary>
    public decimal SuccessRate { get; set; }

    /// <summary>
    /// Aggregate memory utilization across workers (percent, 0-100).
    /// Null when no worker reports memory metrics.
    /// </summary>
    public decimal? MemoryPercent { get; set; }

    /// <summary>Active routing strategy (e.g. priority-failover, weighted).</summary>
    public string Strategy { get; set; } = string.Empty;

    /// <summary>Snapshot timestamp from the Python side.</summary>
    public DateTime AsOfUtc { get; set; }

    /// <summary>Per-server breakdown.</summary>
    public List<LlmServerMetricDto> Servers { get; set; } = new();
}

public class LlmServerMetricDto
{
    public int ServerId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public int QueueDepth { get; set; }
    public int Active { get; set; }
    public decimal AvgDurationMs { get; set; }
    public decimal SuccessRate { get; set; }
    public bool IsHealthy { get; set; }
    public string CircuitState { get; set; } = string.Empty;
    public decimal? CpuPercent { get; set; }
    public decimal? MemoryPercent { get; set; }
    public decimal? GpuMemoryPercent { get; set; }
}
