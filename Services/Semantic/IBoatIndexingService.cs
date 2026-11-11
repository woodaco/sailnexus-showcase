namespace SailNexus.Services.Semantic;

/// <summary>
/// Keeps the Python/Qdrant semantic index in sync with the SQL BoatListings table.
/// This is the write-path half of AI search — without it the vector collection is
/// empty and <see cref="ISemanticSearchClient.SemanticSearchAsync"/> returns zero results.
///
/// The flow:
/// 1. When a listing is created/updated, the ingest code calls <see cref="EnqueueIndexAsync"/>.
/// 2. Hangfire runs the per-listing job which in turn calls <see cref="IndexNowAsync"/>.
/// 3. <see cref="IndexNowAsync"/> posts listing payload to Python <c>/api/v1/semantic/embed-listings</c>
///    and records success by stamping <c>BoatListing.LastIndexedAt</c>/<c>IndexVersion</c>.
/// 4. A nightly reconcile job re-enqueues any stale/unindexed rows as a safety net.
/// </summary>
public interface IBoatIndexingService
{
    /// <summary>
    /// Fire-and-forget enqueue: queues a Hangfire background job to index a single listing.
    /// Returns immediately; the actual embedding/upsert happens asynchronously.
    /// </summary>
    Task EnqueueIndexAsync(int listingId);

    /// <summary>
    /// Enqueue many listings at once, with a small delay between batches so the
    /// local LLM embedding server isn't stampeded when a scraper flushes 500 boats.
    /// </summary>
    Task EnqueueBatchIndexAsync(IEnumerable<int> listingIds);

    /// <summary>
    /// Enqueue a delete job for a listing that was soft-deleted/deactivated in SQL.
    /// Keeps Qdrant from surfacing zombie results.
    /// </summary>
    Task EnqueueDeleteAsync(int listingId);

    /// <summary>
    /// Synchronous index operation used by <see cref="Jobs.IndexBoatListingJob"/>.
    /// Loads the listing, posts to Python, updates tracking columns on success.
    /// Throws on network errors so Hangfire can retry with backoff.
    /// </summary>
    Task<IndexResult> IndexNowAsync(int listingId, CancellationToken ct = default);

    /// <summary>
    /// Synchronous delete operation used by <see cref="Jobs.IndexBoatListingJob"/>.
    /// Removes the listing from the Qdrant collection and clears LastIndexedAt locally.
    /// </summary>
    Task<bool> DeleteNowAsync(int listingId, CancellationToken ct = default);

    /// <summary>
    /// Aggregate health snapshot combining SQL counts (total active, indexed, stale)
    /// with Python /index-stats (Qdrant point count, embedding model).
    /// Used by the admin semantic-index page.
    /// </summary>
    Task<SemanticIndexHealth> GetHealthAsync(CancellationToken ct = default);
}

/// <summary>Outcome of a single IndexNowAsync call.</summary>
public sealed record IndexResult(bool Success, string? ErrorMessage, int ListingId);

/// <summary>
/// Combined index health snapshot for the admin UI. SQL side comes from the
/// BoatListings table; vector side comes from Python /api/v1/semantic/index-stats.
/// </summary>
public sealed class SemanticIndexHealth
{
    public int ActiveListingCount { get; set; }
    public int IndexedCount { get; set; }
    public int StaleCount { get; set; }
    public int NeverIndexedCount { get; set; }
    public int FailedCount { get; set; }
    public int VectorPointCount { get; set; }
    public string? EmbeddingModel { get; set; }
    public int? EmbeddingDimension { get; set; }
    public bool VectorServiceAvailable { get; set; }
    public string? VectorMode { get; set; }
    public DateTime? LastIndexedAt { get; set; }
    public double DriftPercent
    {
        get
        {
            if (ActiveListingCount == 0) return 0;
            return Math.Round((double)(ActiveListingCount - IndexedCount) / ActiveListingCount * 100, 2);
        }
    }
}
