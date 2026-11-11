namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Liveness probes + activity tracking + admin health summary for managed
/// LLM instances. Narrow slice of the former IManagedLlmOrchestrator
/// god-interface (T-0688 wave-0).
/// </summary>
public interface IManagedLlmHealthProbe
{
    /// <summary>
    /// Single-shot HTTP readiness probe — used by the reconciler during
    /// startup adoption so a zombie container (docker state=running, HTTP
    /// unresponsive) isn't silently adopted as healthy.
    /// </summary>
    Task<bool> ProbeReadyOnceAsync(
        string containerName, int hostPort, string? apiKey, TimeSpan timeout, CancellationToken ct);

    /// <summary>
    /// Stamp the per-instance "last request" timestamp in the cache so the
    /// idle reaper (<c>ManagedLlmIdleReaperHostedService</c>) knows the
    /// instance is actively serving traffic. Call this from any code path
    /// that routes an LLM request to a managed instance. Fire-and-forget
    /// safe — failures are logged at debug and never bubble to the caller.
    /// Cache key: <c>managed-llm:lastreq:{instanceId}</c>.
    /// </summary>
    Task MarkInstanceRequestAsync(int instanceId, CancellationToken ct = default);

    /// <summary>
    /// Cheap DB-only aggregate for the admin sidebar System Status widget.
    /// Reflects the reconciler-maintained ManagedInstanceStatus mirror in
    /// the database — does NOT issue per-instance HTTP probes, so it is
    /// safe to call on a 10s hot path.
    /// </summary>
    Task<ManagedLlmHealthSummary> GetHealthSummaryAsync(CancellationToken ct = default);
}

public readonly record struct ManagedLlmHealthSummary(int Total, int Running, int Healthy);
