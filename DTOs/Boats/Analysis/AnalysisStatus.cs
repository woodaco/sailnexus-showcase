namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Lifecycle state of an analysis run. Persisted on BoatListing.AnalysisStatus
/// and on each AIAnalysisBundle.ComponentState entry.
/// </summary>
public enum AnalysisStatus
{
    NeverAnalyzed,
    Queued,
    InProgress,
    Completed,
    PartiallyCompleted,
    Failed
}
