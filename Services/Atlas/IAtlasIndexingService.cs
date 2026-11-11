namespace SailNexus.Services.Atlas;

/// <summary>
/// Keeps the Python/Qdrant atlas vector index in sync with the SQL
/// <c>Atlas_CodexEntries</c> table. Mirrors
/// <see cref="SailNexus.Services.Semantic.IBoatIndexingService"/>
/// one-for-one so the Hangfire reconcile sweep pattern and admin
/// health UI can treat both the boats and the atlas as the same kind
/// of search index.
///
/// Phase 0 registers the service but does not schedule a recurring
/// job or connect any callers — content is only indexed from Phase 1
/// onward when the first seed codex entries are imported.
/// </summary>
public interface IAtlasIndexingService
{
    /// <summary>Fire-and-forget enqueue of an index job for a single entry.</summary>
    Task EnqueueIndexAsync(int codexEntryId);

    /// <summary>Enqueue many entries at once.</summary>
    Task EnqueueBatchIndexAsync(IEnumerable<int> codexEntryIds);

    /// <summary>Fire-and-forget enqueue of a delete job.</summary>
    Task EnqueueDeleteAsync(int codexEntryId);

    /// <summary>
    /// Synchronous index operation used by the Hangfire job worker.
    /// Loads the entry, posts to Python, updates tracking columns on
    /// success. Throws on network errors so Hangfire can retry.
    /// </summary>
    Task<AtlasIndexResult> IndexNowAsync(int codexEntryId, CancellationToken ct = default);

    /// <summary>
    /// Batch index operation. Sends up to <paramref name="codexEntryIds"/>
    /// entries to Python in a single HTTP request via the existing
    /// <c>/api/v1/semantic/embed-atlas-entries</c> endpoint with the
    /// Python-side chunked batch embedder. Dramatically faster than calling
    /// <see cref="IndexNowAsync"/> in a loop because each entry in a loop
    /// paid the full balancer-acquire round-trip.
    /// </summary>
    /// <returns>Per-entry results in the same order as the input.</returns>
    Task<IReadOnlyList<AtlasIndexResult>> IndexBatchNowAsync(
        IReadOnlyList<int> codexEntryIds,
        CancellationToken ct = default);

    /// <summary>Synchronous delete used by the Hangfire job worker.</summary>
    Task<bool> DeleteNowAsync(int codexEntryId, CancellationToken ct = default);

    /// <summary>Aggregate health snapshot — SQL counts + Python point count.</summary>
    Task<AtlasIndexHealth> GetHealthAsync(CancellationToken ct = default);
}

/// <summary>Outcome of a single IndexNowAsync call.</summary>
public sealed record AtlasIndexResult(bool Success, string? ErrorMessage, int CodexEntryId);

/// <summary>
/// Combined index health snapshot for the admin UI. SQL side comes
/// from <c>Atlas_CodexEntries</c>; vector side comes from Python
/// <c>/api/v1/semantic/atlas-index-stats</c>.
/// </summary>
public sealed class AtlasIndexHealth
{
    public int PublishedEntryCount { get; set; }
    public int IndexedCount { get; set; }
    public int StaleCount { get; set; }
    public int NeverIndexedCount { get; set; }
    public int FailedCount { get; set; }
    public int VectorPointCount { get; set; }
    public string? EmbeddingModel { get; set; }
    public int? EmbeddingDimension { get; set; }
    public bool VectorServiceAvailable { get; set; }
    public DateTime? LastIndexedAt { get; set; }
    public double DriftPercent
    {
        get
        {
            if (PublishedEntryCount == 0) return 0;
            return Math.Round((double)(PublishedEntryCount - IndexedCount) / PublishedEntryCount * 100, 2);
        }
    }
}
