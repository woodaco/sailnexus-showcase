namespace SailNexus.DTOs.Common;

/// <summary>
/// Response from LLM connectivity test. Returns real, attributed metrics
/// from the Python router. Every metric is nullable so the UI can render
/// "—" when the router is unreachable instead of forcing a fake zero.
/// </summary>
public class LlmTestResponse
{
    /// <summary>The LLM's generated response text.</summary>
    public string Response { get; set; } = string.Empty;

    /// <summary>Whether the LLM service is healthy and responding.</summary>
    public bool IsHealthy { get; set; }

    /// <summary>Timestamp the test was issued.</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;

    /// <summary>Wall-clock round trip including queue + dispatch + inference (ms).</summary>
    public long ResponseTimeMs { get; set; }

    /// <summary>
    /// Inference time of the probe itself (ms). Currently equal to
    /// ResponseTimeMs — the router does not yet split queue vs execute on
    /// the response envelope; when it does this will become the
    /// execute-only portion.
    /// </summary>
    public int? InferenceTimeMs { get; set; }

    /// <summary>
    /// Aggregate memory utilization across LLM workers (percent, 0-100).
    /// Sourced from the Python router's per-server health monitor.
    /// Null when the router is unreachable or no workers report memory.
    /// Note: surfaced as percent because the LLM servers (LM Studio /
    /// Ollama / llama.cpp) only expose memory utilization, not absolute MB.
    /// </summary>
    public decimal? MemoryPercent { get; set; }

    /// <summary>Total queued requests across all workers.</summary>
    public int? QueueDepth { get; set; }

    /// <summary>
    /// Aggregate router success rate (0-1) over the recent window.
    /// </summary>
    public decimal? SuccessRate { get; set; }

    /// <summary>Workers currently admitting traffic (circuit closed/half-open).</summary>
    public int? ActiveWorkers { get; set; }

    /// <summary>Total configured workers.</summary>
    public int? TotalWorkers { get; set; }

    /// <summary>UTC timestamp the metrics snapshot was taken on the Python side.</summary>
    public DateTime? AsOfUtc { get; set; }
}
