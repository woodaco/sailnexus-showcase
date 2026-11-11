using SailNexus.DTOs.Boats.Analysis;

namespace SailNexus.Services.Boats;

/// <summary>
/// Pushes per-listing AI analysis lifecycle events to the requesting user's
/// NotificationHub group. Implementations swallow and log all errors —
/// broadcaster failures must never abort an analysis run.
/// </summary>
public interface IAnalysisProgressBroadcaster
{
    Task BroadcastStartedAsync(
        string? aspNetUserId,
        int boatId,
        AnalysisReason reason,
        CancellationToken ct = default);

    Task BroadcastComponentStartedAsync(
        string? aspNetUserId,
        int boatId,
        AnalysisComponent component,
        CancellationToken ct = default);

    Task BroadcastComponentCompletedAsync(
        string? aspNetUserId,
        int boatId,
        AnalysisComponent component,
        object? result,
        CancellationToken ct = default);

    Task BroadcastComponentFailedAsync(
        string? aspNetUserId,
        int boatId,
        AnalysisComponent component,
        string errorMessage,
        CancellationToken ct = default);

    Task BroadcastCompletedAsync(
        string? aspNetUserId,
        int boatId,
        AnalysisStatus finalStatus,
        CancellationToken ct = default);
}
