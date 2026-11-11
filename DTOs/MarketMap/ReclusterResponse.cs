namespace SailNexus.DTOs.MarketMap;

/// <summary>
/// Response from POST /api/marketmap/recluster. Returns the analysis id the
/// frontend should subscribe to on SemanticIntelligenceHub for live progress,
/// and the audit id so admins can find the action in the change log.
/// </summary>
public sealed record ReclusterResponse(
    string AnalysisId,
    int AuditId,
    bool AlreadyRunning);
