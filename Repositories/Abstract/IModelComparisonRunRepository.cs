using SailNexus.Models.ModelLab;

namespace SailNexus.Repositories.Abstract;

public interface IModelComparisonRunRepository
{
    Task<ModelComparisonRun> CreateAsync(ModelComparisonRun run, CancellationToken ct = default);
    Task<ModelComparisonRun?> GetByIdAsync(int id, CancellationToken ct = default);
    Task<ModelComparisonRun?> GetByGuidAsync(string runGuid, CancellationToken ct = default);
    Task<ModelComparisonRun?> GetByIdWithResultsAsync(int id, CancellationToken ct = default);
    Task<ModelComparisonRun?> GetByGuidWithResultsAsync(string runGuid, CancellationToken ct = default);
    Task<(List<ModelComparisonRun> Items, int Total)> ListAsync(
        int page,
        int pageSize,
        string? sourceType = null,
        string? templateKey = null,
        string? modelId = null,
        DateTime? createdAfter = null,
        CancellationToken ct = default);
    Task UpdateStatusAsync(int id, ModelComparisonRunStatus status, int? durationMs = null, CancellationToken ct = default);
    Task SaveResultsAsync(
        int runId,
        IEnumerable<ModelComparisonResult> results,
        string? warningsJson = null,
        string? winnersJson = null,
        CancellationToken ct = default);
    Task<List<(string ModelId, int? ProviderId, int RunCount, decimal AvgAccuracy, decimal AvgCriticalAccuracy, decimal AvgCompleteness, decimal AvgLatencyMs, decimal AvgCostUsd)>>
        GetLeaderboardAsync(string? templateKey = null, int minRuns = 1, CancellationToken ct = default);
}
