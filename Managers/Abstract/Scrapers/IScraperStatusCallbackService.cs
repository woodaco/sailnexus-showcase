using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Status / progress / listings / heartbeat scraper callbacks.
///
/// Narrow surface carved out of the old <c>IScraperCallbackManager</c>
/// god-interface (T-0688 Wave E). The base partial + 5-partial split under
/// <c>Managers/Concrete/ScraperCallbacks/</c> was replaced by one impl per
/// narrow interface — this is the run-status concern (Status partial).
///
/// Invoked from <see cref="SailNexus.Services.Scrapers.StreamMessageDispatcher"/>
/// for the scraper:status + scraper:listings streams and from
/// <see cref="SailNexus.Controllers.Scrapers.ScraperLifecycleController"/>
/// for the GET /api/scrapers/lifecycle/scrapers endpoint.
/// </summary>
public interface IScraperStatusCallbackService
{
    Task<List<ActiveScraperConfigDto>> GetActiveScrapersAsync(CancellationToken cancellationToken = default);

    Task<ScraperStatusUpdateResult> UpdateStatusAsync(PythonScraperStatusUpdate request, CancellationToken cancellationToken = default);

    Task<ScraperProgressUpdateResult> UpdateProgressAsync(PythonScraperProgressUpdate request);

    Task<ScraperListingsUpdateResult> ProcessListingsAsync(PythonScraperListingsUpdate request);

    Task<bool> ReportHeartbeatAsync(int scraperId, ScraperHeartbeatRequest request);
}
