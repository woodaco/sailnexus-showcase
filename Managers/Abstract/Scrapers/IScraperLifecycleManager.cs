using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;
// IDryRunPreviewService XML doc reference (Engines/Abstract not needed)

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Run lifecycle: start individual / all scrapers (with optional dry-run),
/// completion tracking, auto-detect, explore, and config-level health.
/// Carved from the Lifecycle partial of the pre-split PythonScraperManager
/// (T-0688 sub-slice 3).
/// </summary>
public interface IScraperLifecycleManager
{
    Task<ScraperRunResult> ExecuteScrapingRunAsync(int scraperId, ScrapingOptions? options = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// T-0324: Run the full extraction pipeline with persistence skipped when
    /// <paramref name="dryRun"/> is true. Would-be-persisted listings are
    /// surfaced via <see cref="IDryRunPreviewService.GetDryRunPreview"/>.
    /// </summary>
    Task<ScraperRunResult> ExecuteScrapingRunAsync(int scraperId, ScrapingOptions? options, bool dryRun, CancellationToken cancellationToken = default);

    Task<List<ScraperRunResult>> ExecuteAllScrapersAsync(ScrapingOptions? options = null, CancellationToken cancellationToken = default);

    Task<ScraperHealthStatus> GetScraperHealthAsync(int scraperId, CancellationToken cancellationToken = default);

    Task<ScraperConfiguration> AutoDetectScraperAsync(string websiteUrl, CancellationToken cancellationToken = default);

    Task<ExplorationResult> ExploreWebsiteAsync(ExploreWebsiteRequest request, CancellationToken cancellationToken = default);

    /// <summary>Invoked by the stream callback handler when a run reaches a terminal state.</summary>
    void CleanupActiveRun(int runId);

    bool IsRunActive(int runId);
}
