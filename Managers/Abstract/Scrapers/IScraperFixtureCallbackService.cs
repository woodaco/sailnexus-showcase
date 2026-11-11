using SailNexus.DTOs.Scrapers.Streams;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Stream-envelope fixture, capture, worker-failure, and classified-error
/// callbacks.
///
/// Narrow surface carved out of the old <c>IScraperCallbackManager</c>
/// god-interface (T-0688 Wave E). Invoked from
/// <see cref="SailNexus.Services.Scrapers.StreamMessageDispatcher"/> for
/// the scraper:enrichment (dom_capture), scraper:fixture
/// (pipeline_completed / seed_item), scraper:worker (worker_failed), and
/// scraper:errors streams.
/// </summary>
public interface IScraperFixtureCallbackService
{
    Task<DomCaptureProcessingResult> ProcessDomCaptureAsync(int runId, DomCapturePayload payload);

    Task<FixturePipelineProcessingResult> ProcessFixturePipelineAsync(FixturePipelinePayload payload);

    Task<FixtureSeedItemProcessingResult> ProcessFixtureSeedItemAsync(FixtureSeedItemPayload payload);

    Task<WorkerFailedProcessingResult> ProcessWorkerFailedAsync(WorkerFailedPayload payload);

    Task<ErrorProcessingResult> RecordErrorAsync(int runId, int? scraperId, ErrorPayload payload);
}
