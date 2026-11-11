namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Container lifecycle operations (create / start / stop / restart / remove).
/// Narrow slice of the former IDockerRuntime god-interface (T-0688 wave-0).
/// </summary>
public interface IDockerContainerLifecycle
{
    Task<string> CreateContainerAsync(ContainerSpec spec, CancellationToken ct = default);

    Task StartAsync(string containerId, CancellationToken ct = default);

    Task StopAsync(string containerId, int timeoutSeconds = 15, CancellationToken ct = default);

    /// <summary>
    /// Issue a Docker engine-side restart (preserves the container,
    /// network, and volume mounts — equivalent to <c>docker restart</c>).
    /// Used by the admin system-containers endpoint to bounce arbitrary
    /// stack services without recreating them.
    /// </summary>
    Task RestartAsync(string containerId, int timeoutSeconds = 15, CancellationToken ct = default);

    Task RemoveAsync(string containerId, bool force = false, CancellationToken ct = default);
}
