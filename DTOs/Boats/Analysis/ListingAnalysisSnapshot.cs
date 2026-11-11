namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Aggregate per-listing analysis state, returned from the orchestrator
/// status endpoint and from the analysis-summary controller endpoint so the
/// frontend can decide whether to show stored data or wait on SignalR events.
/// </summary>
public record ListingAnalysisSnapshot(
    int ListingId,
    AnalysisStatus OverallStatus,
    ComponentAnalysisState Condition,
    ComponentAnalysisState Market,
    ComponentAnalysisState Negotiation,
    ComponentAnalysisState Authenticity);
