using SailNexus.DTOs.Common;
using SailNexus.DTOs.ModelLab;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Single-source Model Lab run lifecycle: start, read, list, leaderboard,
/// cancel. Batch dispatch lives on <see cref="IModelLabBatchService"/>;
/// Python → .NET callback application lives on
/// <see cref="IModelLabCallbackService"/>.
/// </summary>
public interface IModelLabRunService
{
    Task<ModelLabRunStartResponseDto> StartRunAsync(
        ModelLabRunRequestDto request,
        string? userId,
        CancellationToken ct = default);

    Task<ModelLabRunDto?> GetRunAsync(int id, CancellationToken ct = default);

    Task<ModelLabRunDto?> GetRunByGuidAsync(string runGuid, CancellationToken ct = default);

    Task<PagedResult<ModelLabRunListDto>> ListRunsAsync(
        int page,
        int pageSize,
        string? sourceType,
        string? templateKey,
        string? modelId,
        DateTime? createdAfter,
        CancellationToken ct = default);

    Task<List<ModelLabLeaderboardRowDto>> GetLeaderboardAsync(
        string? templateKey,
        int minRuns,
        CancellationToken ct = default);

    Task<bool> CancelRunAsync(int id, CancellationToken ct = default);
}
