namespace SailNexus.Models.Configuration;

/// <summary>
/// Periodic snapshots of LLM server health for trend analysis
/// </summary>
public class LlmServerHealthLog
{
    public long Id { get; set; }

    public int ServerId { get; set; }

    public DateTime Timestamp { get; set; }

    public LlmServerHealthStatus HealthStatus { get; set; }

    // Resource metrics
    public double? CpuPercent { get; set; }
    public double? MemoryPercent { get; set; }
    public double? GpuMemoryPercent { get; set; }

    // Load metrics
    public int QueueDepth { get; set; }
    public int ActiveRequests { get; set; }
    public double LoadScore { get; set; }

    // Performance metrics
    public double ResponseTimeMs { get; set; }
    public double SuccessRate { get; set; }

    // Model info
    /// <summary>
    /// JSON array of loaded model names
    /// </summary>
    public string? LoadedModels { get; set; }

    public bool IsModelLoading { get; set; }

    // Navigation
    public LlmServer Server { get; set; } = null!;
}
