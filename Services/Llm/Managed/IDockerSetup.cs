using Docker.DotNet.Models;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Engine-level Docker operations: connectivity, networks, volumes, images,
/// daemon info. Narrow slice of the former IDockerRuntime god-interface
/// (T-0688 wave-0). Per-engine — the factory hands out instances bound to
/// either the default-socket runtime or a per-row remote-TLS runtime.
/// </summary>
public interface IDockerSetup
{
    /// <summary>True when the Docker socket is reachable and /version returns OK.</summary>
    Task<bool> IsAvailableAsync(CancellationToken ct = default);

    Task EnsureNetworkAsync(string name, CancellationToken ct = default);

    Task EnsureVolumeAsync(string name, CancellationToken ct = default);

    Task PullImageAsync(string image, IProgress<JSONMessage>? progress, CancellationToken ct = default);

    /// <summary>
    /// Returns true when an image with the given name:tag is already present
    /// locally. Callers use this to skip <see cref="PullImageAsync"/> when
    /// the image is cached — Docker's <c>/images/create</c> endpoint still
    /// makes a network round-trip even for already-local images, so the
    /// probe path can save ~1-2s per call.
    /// </summary>
    Task<bool> ImageExistsLocallyAsync(string image, CancellationToken ct = default);

    /// <summary>
    /// Returns true when the Docker daemon has the NVIDIA container runtime
    /// registered. CUDA-variant managed instances need this; startup logs a
    /// clear warning (not an error) when CUDA instances exist but the
    /// runtime is missing so the operator knows what to install
    /// (<c>nvidia-container-toolkit</c> + <c>systemctl restart docker</c>).
    /// </summary>
    Task<bool> HasNvidiaRuntimeAsync(CancellationToken ct = default);

    /// <summary>
    /// Total host RAM in bytes, as reported by the Docker daemon's
    /// <c>/info</c> endpoint. Used to detect "no cgroup limit" — Docker's
    /// per-container <c>memory_stats.limit</c> is set to host RAM when
    /// no explicit cap was configured, which would otherwise render a
    /// misleading 99% memory bar for unconstrained services.
    /// </summary>
    Task<ulong> GetHostMemoryBytesAsync(CancellationToken ct = default);
}
