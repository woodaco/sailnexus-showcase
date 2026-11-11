using SailNexus.DTOs.Common;
using SailNexus.DTOs.Llm;

namespace SailNexus.Services.Integration;

/// <summary>
/// Narrow Python-LLM client for router-administration calls: status,
/// metrics, health-probe, circuit reset. Split out of the old god
/// IPythonLlmClient (T-0688 Wave C).
/// </summary>
public interface ILlmRouterClient
{
    /// <summary>
    /// Fetch a JSON snapshot of the Python router's state (workers, queues,
    /// circuit state, strategy). Backs the admin-UI "Router Status" tab.
    /// </summary>
    Task<string?> GetRouterStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Fetch typed aggregate + per-server metrics from the Python router
    /// (active/total workers, queue depth, success rate, per-server
    /// CPU/memory/GPU). Returns null when the router is unreachable so
    /// callers surface "metrics unavailable" rather than fake numbers.
    /// </summary>
    Task<LlmLoadBalancerMetricsDto?> GetLoadBalancerMetricsAsync();

    /// <summary>
    /// Aggregate-health probe of the Python router. Returns true when at
    /// least one worker is admitting traffic.
    /// </summary>
    Task<bool> PingRouterAsync(CancellationToken cancellationToken = default);

    Task<bool> ResetRouterCircuitAsync(int serverId, CancellationToken cancellationToken = default);

    Task<int> ResetAllRouterCircuitsAsync(CancellationToken cancellationToken = default);
}
