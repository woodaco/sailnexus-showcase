using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Read/discard access to the in-memory dry-run preview buckets populated
/// by the extraction pipeline when a run is flagged WasDryRun=true.
/// Backed by <see cref="Concrete.Scrapers.DryRunPreviewStore"/>, the shared
/// singleton state container. Carved from the public dry-run preview
/// methods of the pre-split PythonScraperManager (T-0688 sub-slice 3).
/// </summary>
public interface IDryRunPreviewService
{
    /// <summary>
    /// Snapshot of would-be-persisted listings collected during a dry-run.
    /// Returns null when the run was not a dry-run (or has been evicted).
    /// </summary>
    IReadOnlyList<ExtractedListingData>? GetDryRunPreview(int runId);

    /// <summary>
    /// Drop the in-memory preview bucket for a run (e.g. on user-initiated discard).
    /// </summary>
    bool DiscardDryRunPreview(int runId);
}
