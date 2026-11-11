using SailNexus.DTOs.ModelLab;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Multi-fixture × multi-model batch dispatch + retrieval. Each batch
/// fans out N child runs that report back through the Python callback
/// surface served by <see cref="IModelLabCallbackService"/>.
/// </summary>
public interface IModelLabBatchService
{
    Task<ModelLabBatchStartResponseDto> StartBatchAsync(
        ModelLabBatchRequestDto request,
        string? userId,
        CancellationToken ct = default);

    Task<ModelLabBatchDto?> GetBatchAsync(int batchId, CancellationToken ct = default);
}
