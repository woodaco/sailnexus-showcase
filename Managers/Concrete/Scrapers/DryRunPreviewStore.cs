using SailNexus.DTOs.Scrapers;
using System.Collections.Concurrent;

namespace SailNexus.Managers.Concrete.Scrapers;

/// <summary>
/// Singleton dry-run preview state (T-0324). Keyed by ScraperRun.Id.
/// Process-local memory is sufficient — dry runs are admin-driven,
/// short-lived previews that don't need to survive a restart. Replaces the
/// pre-split <c>private static readonly ConcurrentDictionary&lt;int,
/// List&lt;ExtractedListingData&gt;&gt; _dryRunPreviews</c> field on the
/// god-class. Used by:
///   - Lifecycle (initialise empty bucket on dry-run start)
///   - Extraction + Callbacks (buffer would-be-persisted listings)
///   - DryRunPreviewService (controller-facing GET/DELETE)
/// </summary>
public sealed class DryRunPreviewStore
{
    private readonly ConcurrentDictionary<int, List<ExtractedListingData>> _previews = new();

    /// <summary>Initialise an empty preview bucket for the given run.</summary>
    public void Initialize(int runId) => _previews[runId] = new List<ExtractedListingData>();

    /// <summary>
    /// Append a would-be-persisted listing onto the dry-run preview for the
    /// given run. No-op (returns false) if the run is not flagged as a
    /// dry-run. Returns true when the listing was buffered and persistence
    /// should be skipped.
    /// </summary>
    public bool BufferIfApplicable(int runId, ExtractedListingData? data)
    {
        if (data == null) return false;
        if (!_previews.TryGetValue(runId, out var bucket)) return false;
        lock (bucket)
        {
            bucket.Add(data);
        }
        return true;
    }

    /// <summary>
    /// Snapshot of would-be-persisted listings collected during a dry-run.
    /// Returns null when the run was not a dry-run (or has been evicted).
    /// </summary>
    public IReadOnlyList<ExtractedListingData>? Get(int runId)
    {
        if (!_previews.TryGetValue(runId, out var bucket)) return null;
        lock (bucket)
        {
            return bucket.ToArray();
        }
    }

    /// <summary>
    /// Drop the in-memory preview bucket for a run (e.g. on user-initiated discard).
    /// </summary>
    public bool Discard(int runId) => _previews.TryRemove(runId, out _);
}
