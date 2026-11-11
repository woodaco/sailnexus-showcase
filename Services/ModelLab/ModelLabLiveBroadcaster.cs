using Microsoft.AspNetCore.SignalR;
using SailNexus.Hubs;

namespace SailNexus.Services.ModelLab;

/// <summary>
/// Default implementation of <see cref="IModelLabLiveBroadcaster"/>.
/// Wraps <c>IHubContext&lt;ScraperHub&gt;</c> and swallows/logs errors
/// so Model Lab writes are never blocked by SignalR transport failures.
/// </summary>
public class ModelLabLiveBroadcaster : IModelLabLiveBroadcaster
{
    private readonly IHubContext<ScraperHub> _hubContext;
    private readonly ILogger<ModelLabLiveBroadcaster> _logger;

    public ModelLabLiveBroadcaster(
        IHubContext<ScraperHub> hubContext,
        ILogger<ModelLabLiveBroadcaster> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task RunStartedAsync(
        int runId,
        string runGuid,
        object source,
        IEnumerable<object> models,
        CancellationToken ct = default)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ModelLabRunStarted", new
            {
                runId,
                runGuid,
                source,
                models,
            }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelLabRunStarted broadcast failed (run {RunId})", runId);
        }
    }

    public async Task RunCompleteAsync(
        int runId,
        string runGuid,
        string status,
        IDictionary<string, string>? winners = null,
        CancellationToken ct = default)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ModelLabRunComplete", new
            {
                runId,
                runGuid,
                status,
                winners,
            }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelLabRunComplete broadcast failed (run {RunId})", runId);
        }
    }

    public async Task BatchStartedAsync(
        int batchId,
        int totalRuns,
        IEnumerable<string> fixtureKeys,
        int modelCount,
        CancellationToken ct = default)
    {
        try
        {
            await _hubContext.Clients.All.SendAsync("ModelLabBatchStarted", new
            {
                batchId,
                totalRuns,
                fixtureKeys,
                modelCount,
            }, ct);
        }
        catch (Exception exc)
        {
            _logger.LogDebug(exc, "ModelLabBatchStarted broadcast failed (batch {BatchId})", batchId);
        }
    }
}
