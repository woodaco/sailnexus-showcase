namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Why an analysis run was queued. Drives priority, retry behavior, and
/// telemetry.
/// </summary>
public enum AnalysisReason
{
    UserRequest,
    NewListing,
    StaleRefresh,
    HashInvalidated,
    ExplicitRegenerate
}
