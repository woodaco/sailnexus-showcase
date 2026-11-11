using SailNexus.DTOs.Boats.Analysis;

namespace SailNexus.Services.Boats;

/// <summary>
/// Single entry point for queueing AI analysis runs against a boat listing.
/// All triggers (page-load, regenerate button, post-scrape, daily sweep) go
/// through this interface so dedupe and lifecycle bookkeeping live in one
/// place. Implementations enqueue Hangfire jobs onto the "aianalysis" queue.
/// </summary>
public interface IListingAnalysisOrchestrator
{
    /// <summary>
    /// Queue a comprehensive (all four components) analysis. Idempotent: if a
    /// job for this listing is already Queued or InProgress, returns the
    /// existing ticket without re-enqueueing.
    /// </summary>
    Task<ListingAnalysisTicket> RequestAnalysisAsync(
        int listingId,
        AnalysisReason reason,
        string? requestingAspNetUserId = null,
        AnalysisPriority priority = AnalysisPriority.Normal,
        CancellationToken ct = default);

    /// <summary>
    /// Queue a single-component re-run. Used by the per-tab "Retry" UI
    /// affordance after a previous component failed.
    /// </summary>
    Task<ListingAnalysisTicket> RequestComponentAsync(
        int listingId,
        AnalysisComponent component,
        AnalysisReason reason,
        string? requestingAspNetUserId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Invalidate the stored analysis (clears all 4 per-component JSON columns
    /// + timestamps + batch ID) and queue a fresh comprehensive run with
    /// ExplicitRegenerate reason.
    /// </summary>
    Task<ListingAnalysisTicket> RegenerateAsync(
        int listingId,
        string? requestingAspNetUserId = null,
        CancellationToken ct = default);

    /// <summary>
    /// Read-only snapshot of the listing's analysis state — overall status
    /// plus per-component state — without triggering any work.
    /// </summary>
    Task<ListingAnalysisSnapshot> GetStatusAsync(
        int listingId,
        CancellationToken ct = default);
}
