namespace SailNexus.Services.Scrapers;

/// <summary>
/// Coordination surface for cancellation of an in-flight scraper run.
///
/// .NET writes a Redis key (`scraper:run:{runId}:cancel_requested`) when an
/// operator requests cancellation; Python reads that key from its orchestrator
/// loop on every URL iteration. This removes the previous HTTP round-trip the
/// Python side was doing per page (`GET /runs/{runId}/should-continue`).
///
/// The signal is cleared by the stream consumer when the run reaches a
/// terminal status, so a new run with the same id cannot inherit stale state.
/// </summary>
public interface IScraperCancellationSignal
{
    /// <summary>Set the cancel flag for <paramref name="runId"/>.</summary>
    Task RequestCancelAsync(int runId, CancellationToken ct = default);

    /// <summary>Return true if a cancel has been requested (and not cleared).</summary>
    Task<bool> IsCancelRequestedAsync(int runId, CancellationToken ct = default);

    /// <summary>Mark the cancel as acknowledged by Python. Keeps the key; flag it acknowledged.</summary>
    Task AcknowledgeAsync(int runId, CancellationToken ct = default);

    /// <summary>Remove the cancel key entirely (called on terminal run state).</summary>
    Task ClearAsync(int runId, CancellationToken ct = default);
}
