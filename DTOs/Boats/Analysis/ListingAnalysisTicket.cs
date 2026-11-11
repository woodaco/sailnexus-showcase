namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Returned from IListingAnalysisOrchestrator.Request* methods so callers can
/// correlate with Hangfire and with subsequent SignalR progress events.
/// </summary>
public record ListingAnalysisTicket(
    int ListingId,
    Guid BatchId,
    AnalysisStatus Status,
    DateTime EnqueuedAt);
