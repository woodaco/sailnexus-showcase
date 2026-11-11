namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Container lifecycle for managed LLM instances: start / stop / restart /
/// delete. Narrow slice of the former IManagedLlmOrchestrator god-interface
/// (T-0688 wave-0). Holds a per-instance semaphore so concurrent start/stop
/// calls against the same instance serialise instead of racing the Docker
/// daemon. StartAsync waits up to 90s for the spawned container to pass an
/// HTTP readiness probe before flipping Status=Running.
/// </summary>
public interface IManagedLlmLifecycle
{
    Task StartAsync(int id, CancellationToken ct = default);
    Task StopAsync(int id, CancellationToken ct = default);
    Task RestartAsync(int id, CancellationToken ct = default);
    Task DeleteAsync(int id, CancellationToken ct = default);
}
