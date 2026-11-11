namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// One-shot worker container (e.g., llama-quantize). Differs from
/// <see cref="ContainerSpec"/> in that no port is published, no GPU is
/// requested, and the container auto-removes on exit.
/// </summary>
public record QuantizationJobSpec
{
    public required string Name { get; init; }
    public required string Image { get; init; }
    public required string[] Args { get; init; }
    public required string ModelsVolumeName { get; init; }
    public string? ModelsHostPath { get; init; }

    /// <summary>Bytes; 0 = use DockerRuntime default (16 GB).</summary>
    public long MemoryLimitBytes { get; init; }

    /// <summary>Fractional CPUs; 0 = use DockerRuntime default (4 cores).</summary>
    public double CpuLimit { get; init; }

    /// <summary>
    /// Override the image's ENTRYPOINT. Required for
    /// <c>ghcr.io/ggml-org/llama.cpp:full</c> — its default entrypoint is
    /// <c>/app/tools.sh</c>, a shell dispatcher that only recognizes 8
    /// specific flags (<c>--quantize</c>, <c>--convert</c>, etc.) and
    /// prints a help message + exits 0 with no output file for anything
    /// else. Override to <c>["/app/llama-quantize"]</c> so Args become
    /// positional arguments to the quantize binary directly.
    /// </summary>
    public string[]? Entrypoint { get; init; }
}

/// <summary>Fully-qualified container specification for spawning a llama-server.</summary>
public record ContainerSpec
{
    public required string Name { get; init; }
    public required string Image { get; init; }
    public required string[] Args { get; init; }
    public required string NetworkName { get; init; }
    public required string ModelsVolumeName { get; init; }

    /// <summary>
    /// When set, bind-mount this host path into the container at <c>/models</c>.
    /// Used when the backend runs natively (dotnet run) and downloads GGUFs to
    /// its own on-host folder. When null, fall back to the Docker named volume
    /// (used when backend is itself containerized).
    /// </summary>
    public string? ModelsHostPath { get; init; }

    /// <summary>
    /// Host-side publish of the container's 8080. <c>null</c> = not
    /// published (the default for managed instances — everything reaches
    /// them by container DNS); <c>0</c> = Docker-assigned ephemeral port,
    /// which can never collide with another stack. There is deliberately
    /// no fixed-port mode.
    /// </summary>
    public int? HostPort { get; init; }

    /// <summary>Bytes; 0 = unlimited.</summary>
    public long MemoryLimitBytes { get; init; }

    /// <summary>Fractional CPUs; 0 = unlimited.</summary>
    public double CpuLimit { get; init; }

    /// <summary>When true, request NVIDIA GPU access via Docker device requests.</summary>
    public bool RequestGpu { get; init; }

    /// <summary>When set, request only this specific GPU by index.</summary>
    public int? GpuIndex { get; init; }

    /// <summary>
    /// Explicit GPU refs (integer indices or MIG UUIDs). When non-empty
    /// this OVERRIDES <see cref="GpuIndex"/> — the device request is
    /// built with <c>DeviceIDs = GpuRefs</c> and the refs flow straight
    /// through to the NVIDIA runtime. Used by <see cref="IGpuScheduler"/>
    /// output for multi-GPU / tensor-split / MIG scheduling.
    /// </summary>
    public IReadOnlyList<string>? GpuRefs { get; init; }

    public IReadOnlyDictionary<string, string> Labels { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Override the image's ENTRYPOINT. Needed when running a binary
    /// OTHER than the image's default — e.g., the GPU probe uses
    /// <c>ghcr.io/ggml-org/llama.cpp:server-cuda</c> but wants to run
    /// <c>nvidia-smi</c>. Without overriding, the image's llama-server
    /// ENTRYPOINT consumes our <see cref="Args"/> and exits 1. Pass
    /// <c>["" ]</c> (empty string) to completely bypass the default
    /// ENTRYPOINT so <see cref="Args"/> runs as-is via PATH.
    /// </summary>
    public string[]? Entrypoint { get; init; }
}

public record LogEntry(string Line, string Stream);
