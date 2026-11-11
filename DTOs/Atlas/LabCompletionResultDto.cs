using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Result of recording an interactive lab completion. Includes
/// the updated user state, XP awarded, and whether the user ranked up.
/// </summary>
public class LabCompletionResultDto
{
    public int LabId { get; set; }
    public string LabSlug { get; set; } = string.Empty;
    public int ScorePct { get; set; }
    public int BestScorePct { get; set; }
    public int Attempts { get; set; }
    public InteractiveLabCompletionState NewState { get; set; }
    public int XpAwarded { get; set; }
    public bool IsFirstCompletion { get; set; }
    public bool DidMaster { get; set; }
    public bool DidRankAdvance { get; set; }
    public AtlasRank? NewRank { get; set; }
    public UserAtlasProgressDto Progress { get; set; } = new();
}
