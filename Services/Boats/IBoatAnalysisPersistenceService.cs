using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Boats.Analysis;

namespace SailNexus.Services.Boats;

public interface IBoatAnalysisPersistenceService
{
    Task<AIAnalysisBundle?> GetStoredAnalysisAsync(int listingId, CancellationToken ct = default);

    /// <summary>
    /// Batch variant of <see cref="GetStoredAnalysisAsync"/>. Hydrates every requested
    /// listing's stored AI bundle in a single round-trip and returns a map keyed by
    /// listing id. Listings without any stored component analysis are omitted from
    /// the map (consumers should treat a missing key as "no analysis yet"). Callers
    /// rendering recommendation/deal pages MUST use this batch path — the per-id
    /// variant inside a foreach pushes /api/recommendations/personalized into N+1
    /// territory and was a primary contributor to the 50s load that motivated T-0460.
    /// </summary>
    Task<IReadOnlyDictionary<int, AIAnalysisBundle>> GetStoredAnalysesAsync(
        IReadOnlyCollection<int> listingIds,
        CancellationToken ct = default);

    Task<StatusTransition> SaveComponentResultAsync(
        int listingId, Guid batchId, AnalysisComponent component,
        object result, CancellationToken ct = default);

    Task<StatusTransition> SaveComponentFailureAsync(
        int listingId, Guid batchId, AnalysisComponent component,
        string errorMessage, CancellationToken ct = default);

    Task<(AnalysisStatus Status, Guid? BatchId)> OpenBatchAsync(
        int listingId, Guid batchId, CancellationToken ct = default);

    Task InvalidateAnalysisAsync(int listingId, CancellationToken ct = default);

    Task<List<int>> GetListingsNeedingAnalysisAsync(int batchSize = 100, CancellationToken ct = default);
}
