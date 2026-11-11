using SailNexus.Models.Configuration;

namespace SailNexus.Services.Llm.Managed;

/// <summary>
/// Create/update operations for managed LLM instance rows. Narrow slice of
/// the former IManagedLlmOrchestrator god-interface (T-0688 wave-0).
/// Side-effects: auto-creates the companion <see cref="LlmServer"/> +
/// <see cref="LlmServerModelConfig"/>, fires the Python config reload
/// webhook on update, writes admin-audit rows.
/// </summary>
public interface IManagedLlmInstanceManager
{
    Task<ManagedLlmInstance> CreateAsync(ManagedInstanceCreateRequest request, CancellationToken ct = default);
    Task<ManagedLlmInstance> UpdateAsync(int id, ManagedInstanceUpdateRequest request, CancellationToken ct = default);
}

public record ManagedInstanceCreateRequest(
    string Name,
    int ModelFileId,
    LlmRuntimeVariant Variant,
    int ContextSize,
    int Parallel,
    int GpuLayers,
    bool EmbeddingMode,
    bool RerankerMode,
    int? MainGpuIndex,
    string? AdditionalArgs,
    long MemoryLimitBytes,
    double CpuLimit,
    LlmModelType Capabilities,
    KvCacheType CacheTypeK = KvCacheType.F16,
    KvCacheType CacheTypeV = KvCacheType.F16,
    bool FlashAttention = false,
    int Threads = 0,
    int ThreadsBatch = 0,
    int BatchSize = 0,
    int UBatchSize = 0,
    string? TensorSplit = null,
    bool UseMlock = false,
    bool NoMmap = false);

public record ManagedInstanceUpdateRequest(
    int ContextSize,
    int Parallel,
    int GpuLayers,
    bool EmbeddingMode,
    bool RerankerMode,
    int? MainGpuIndex,
    string? AdditionalArgs,
    long MemoryLimitBytes,
    double CpuLimit,
    LlmModelType Capabilities,
    KvCacheType CacheTypeK = KvCacheType.F16,
    KvCacheType CacheTypeV = KvCacheType.F16,
    bool FlashAttention = false,
    int Threads = 0,
    int ThreadsBatch = 0,
    int BatchSize = 0,
    int UBatchSize = 0,
    string? TensorSplit = null,
    bool UseMlock = false,
    bool NoMmap = false);
