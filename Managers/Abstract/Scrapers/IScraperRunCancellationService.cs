namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Run-lifecycle cancellation surface for scraper runs (graceful / force,
/// per-run / per-config / bulk).
///
/// Narrow surface carved out of the old <c>IScraperCallbackManager</c>
/// god-interface (T-0688 Wave E). Invoked by
/// <see cref="SailNexus.Controllers.Scrapers.ScraperLifecycleController"/>
/// — the narrow HTTP surface Python calls home on to request, acknowledge,
/// or force a cancellation.
/// </summary>
public interface IScraperRunCancellationService
{
    Task<RunCancellationResult> CancelRunAsync(int runId);

    /// <summary>Bidirectional check — lets Python ask whether a run should keep going.</summary>
    Task<ShouldContinueResult> ShouldContinueRunAsync(int runId);

    Task<RunCancellationResult> AcknowledgeCancellationAsync(int runId);

    Task<BulkCancellationResult> CancelRunsByScraperConfigAsync(int scraperConfigId);

    Task<BulkCancellationResult> CancelAllRunsAsync();

    /// <summary>Force cancel a stuck run without waiting for Python acknowledgment.</summary>
    Task<RunCancellationResult> ForceCancelRunAsync(int runId);

    Task<BulkCancellationResult> ForceCancelAllRunsAsync();
}
