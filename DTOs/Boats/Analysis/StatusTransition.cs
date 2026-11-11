namespace SailNexus.DTOs.Boats.Analysis;

public record StatusTransition(
    AnalysisStatus OldStatus,
    AnalysisStatus NewStatus,
    bool WasStaleBatch)
{
    public bool BecameTerminal =>
        OldStatus != NewStatus
        && NewStatus is AnalysisStatus.Completed
            or AnalysisStatus.PartiallyCompleted
            or AnalysisStatus.Failed;
}
