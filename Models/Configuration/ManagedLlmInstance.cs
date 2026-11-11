namespace SailNexus.Models.Configuration;

/// <summary>
/// A llama-server instance spawned and supervised by the app through the
/// Docker Engine API. Each managed instance owns exactly one LlmServer row
/// (auto-created on spawn, cascade-deleted on removal) so the existing
/// router/health-monitor picks it up with zero changes.
/// </summary>
public class ManagedLlmInstance
{
    public int Id { get; set; }

    /// <summary>Unique admin-friendly name, used in container name and LlmServer.Name.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>FK to the auto-created LlmServer row (1:1).</summary>
    public int LlmServerId { get; set; }

    /// <summary>FK to the GGUF model file this instance serves.</summary>
    public int LlmModelFileId { get; set; }

    /// <summary>
    /// Optional FK to a companion multimodal projector file (mmproj-*.gguf).
    /// When set AND the file is Complete on disk, the orchestrator passes
    /// --mmproj to llama-server so the instance handles vision requests.
    /// When null or file is not complete, the instance runs text-only.
    /// </summary>
    public int? MmprojModelFileId { get; set; }

    /// <summary>
    /// Optional FK to a <see cref="DockerEngine"/>. Null means the default
    /// engine (usually the local host socket). Allows admins to schedule
    /// instances onto remote GPU boxes reached via tcp+TLS.
    /// </summary>
    public int? EngineId { get; set; }

    /// <summary>
    /// GPU refs to split tensors across, in the same order as <see cref="TensorSplit"/>.
    /// Values are integer indices ("0", "1") or MIG UUIDs ("MIG-abc…").
    /// Null means "auto-pick" — the orchestrator's allocation algorithm
    /// selects the GPU(s) with most free memory.
    /// </summary>
    public string? TensorSplitGpuRefs { get; set; }

    // ── Runtime config ───────────────────────────────────────────────────
    public LlmRuntimeVariant Variant { get; set; } = LlmRuntimeVariant.Cpu;

    /// <summary>Host-side port (assigned from HostPortRangeStart..End pool).</summary>
    public int HostPort { get; set; }

    /// <summary>--ctx-size (llama-server context window).</summary>
    public int ContextSize { get; set; } = 8192;

    /// <summary>-np / --parallel concurrency.</summary>
    public int Parallel { get; set; } = 2;

    /// <summary>--n-gpu-layers (0 = CPU only, 99 = all to GPU).</summary>
    public int GpuLayers { get; set; }

    /// <summary>--embedding (enables /v1/embeddings endpoint).</summary>
    public bool EmbeddingMode { get; set; }

    /// <summary>--reranking (enables reranker endpoint).</summary>
    public bool RerankerMode { get; set; }

    /// <summary>--main-gpu index; null = any/default.</summary>
    public int? MainGpuIndex { get; set; }

    /// <summary>Raw additional flags passed verbatim after core args. Power-user escape hatch.</summary>
    public string? AdditionalArgs { get; set; }

    // ── llama-server tuning flags ────────────────────────────────────────
    /// <summary>--cache-type-k: f16 (default), q8_0, q4_0, iq4_nl. Lower = less VRAM but more quality loss on long contexts.</summary>
    public KvCacheType CacheTypeK { get; set; } = KvCacheType.F16;

    /// <summary>--cache-type-v: same options as K. Must match K for flash-attention.</summary>
    public KvCacheType CacheTypeV { get; set; } = KvCacheType.F16;

    /// <summary>--flash-attn: enable Flash Attention 2. 2-4× faster on modern GPUs.</summary>
    public bool FlashAttention { get; set; }

    /// <summary>-t / --threads: CPU threads for generation. 0 = auto-detect.</summary>
    public int Threads { get; set; }

    /// <summary>-tb / --threads-batch: CPU threads for prompt processing. 0 = match Threads.</summary>
    public int ThreadsBatch { get; set; }

    /// <summary>-b / --batch-size: logical prompt batch (default 2048). Bigger = higher throughput, more memory.</summary>
    public int BatchSize { get; set; }

    /// <summary>-ub / --ubatch-size: physical ubatch (default 512). Tune for your hardware.</summary>
    public int UBatchSize { get; set; }

    /// <summary>--tensor-split: multi-GPU layer split, comma-separated (e.g., "0.5,0.5" or "3,1"). Empty = even split.</summary>
    public string? TensorSplit { get; set; }

    /// <summary>--mlock: pin model in RAM. Reduces page faults but competes with system.</summary>
    public bool UseMlock { get; set; }

    /// <summary>--no-mmap: disable memory-mapped file I/O. Forces full model load to RAM up-front.</summary>
    public bool NoMmap { get; set; }

    // ── Resource limits (passed to Docker HostConfig) ────────────────────
    /// <summary>Container memory limit in bytes; 0 = unlimited.</summary>
    public long MemoryLimitBytes { get; set; }

    /// <summary>Container CPU limit (fractional CPUs); 0 = unlimited.</summary>
    public double CpuLimit { get; set; }

    /// <summary>Flags declaring which model-type routes this instance can serve.</summary>
    public LlmModelType Capabilities { get; set; } = LlmModelType.TextGeneration;

    // ── Lifecycle state (DB mirror of docker state) ──────────────────────
    public ManagedInstanceStatus Status { get; set; } = ManagedInstanceStatus.Stopped;

    public string? ContainerId { get; set; }

    public DateTime? LastStartedAt { get; set; }
    public DateTime? LastStoppedAt { get; set; }
    public string? LastError { get; set; }
    public int RestartCount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual LlmServer LlmServer { get; set; } = null!;
    public virtual LlmModelFile LlmModelFile { get; set; } = null!;
    public virtual LlmModelFile? MmprojModelFile { get; set; }
    public virtual DockerEngine? Engine { get; set; }
    public virtual ICollection<ManagedGpuAllocation> GpuAllocations { get; set; } = new List<ManagedGpuAllocation>();
}

public enum LlmRuntimeVariant
{
    Cpu = 0,
    Cuda = 1
}

/// <summary>
/// llama-server KV cache element type. Lower precision saves VRAM (critical for
/// long-context models) at a small quality cost. See llama.cpp --cache-type-k docs.
/// </summary>
public enum KvCacheType
{
    F16 = 0,
    Q8_0 = 1,
    Q4_0 = 2,
    Iq4Nl = 3,
    F32 = 4
}

public enum ManagedInstanceStatus
{
    Stopped = 0,
    Starting = 1,
    Running = 2,
    Stopping = 3,
    Failed = 4,
    Crashed = 5
}
