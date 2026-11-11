namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Per-component lifecycle snapshot stored inside AIAnalysisBundle.ComponentState.
/// </summary>
public record ComponentAnalysisState(
    AnalysisStatus Status,
    DateTime? LastAttempt,
    string? LastError);
