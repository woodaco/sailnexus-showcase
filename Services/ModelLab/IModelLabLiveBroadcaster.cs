namespace SailNexus.Services.ModelLab;

/// <summary>
/// Real-time SignalR fan-out for Model Comparison Lab activity. Routes
/// through the existing <c>ScraperHub</c> so the admin UI doesn't need
/// another hub connection.
///
/// Every method is fire-and-forget — SignalR send failures are logged
/// at debug level but never block the write path.
/// </summary>
public interface IModelLabLiveBroadcaster
{
    /// <summary>Fires when a single-source Model Lab run starts.</summary>
    Task RunStartedAsync(
        int runId,
        string runGuid,
        object source,
        IEnumerable<object> models,
        CancellationToken ct = default);

    /// <summary>
    /// Fires when a single-source Model Lab run reaches a terminal state.
    /// Status is the wire-format string ("complete", "cancelled",
    /// "failed") derived from <see cref="Models.ModelLab.ModelComparisonRunStatus"/>.
    /// </summary>
    Task RunCompleteAsync(
        int runId,
        string runGuid,
        string status,
        IDictionary<string, string>? winners = null,
        CancellationToken ct = default);

    /// <summary>Fires when a batch (N fixtures × N models) is dispatched.</summary>
    Task BatchStartedAsync(
        int batchId,
        int totalRuns,
        IEnumerable<string> fixtureKeys,
        int modelCount,
        CancellationToken ct = default);
}
