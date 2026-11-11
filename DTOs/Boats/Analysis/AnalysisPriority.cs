namespace SailNexus.DTOs.Boats.Analysis;

/// <summary>
/// Queue priority hint passed to the orchestrator. Currently maps to a single
/// "aianalysis" queue; reserved for future split into hi/lo queues if a
/// regeneration storm requires ordering.
/// </summary>
public enum AnalysisPriority
{
    Low,
    Normal,
    High
}
