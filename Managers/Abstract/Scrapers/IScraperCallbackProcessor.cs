using SailNexus.DTOs.Scrapers;

namespace SailNexus.Managers.Abstract.Scrapers;

/// <summary>
/// Inbound HTTP callback processing from the Python worker.
/// Carved from the Callbacks partial of the pre-split PythonScraperManager
/// (T-0688 sub-slice 3).
/// </summary>
public interface IScraperCallbackProcessor
{
    Task<CallbackProcessingResult> ProcessStatusCallbackAsync(int runId, Dictionary<string, object> statusUpdate, CancellationToken cancellationToken = default);

    Task<DataCallbackResult> ProcessDataCallbackAsync(int runId, Dictionary<string, object> dataUpdate, CancellationToken cancellationToken = default);
}
