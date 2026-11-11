namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// SignalR payloads broadcast by IAnalysisProgressBroadcaster on the user's
/// NotificationHub group. Method names live in
/// Constants/SignalRMethods.cs::AIAnalysis.
/// </summary>
public record AnalysisStartedEvent(
    int BoatId,
    AnalysisReason Reason,
    DateTime StartedAt);

public record AnalysisComponentStartedEvent(
    int BoatId,
    AnalysisComponent Component,
    DateTime StartedAt);

public record AnalysisComponentCompletedEvent(
    int BoatId,
    AnalysisComponent Component,
    DateTime CompletedAt,
    object? Result);

public record AnalysisComponentFailedEvent(
    int BoatId,
    AnalysisComponent Component,
    DateTime FailedAt,
    string ErrorMessage);

public record AnalysisCompletedEvent(
    int BoatId,
    AnalysisStatus FinalStatus,
    DateTime CompletedAt);
