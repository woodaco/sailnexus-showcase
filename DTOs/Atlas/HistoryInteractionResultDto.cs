namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Result of recording a historical port dock or famous voyage exploration.
/// </summary>
public class HistoryInteractionResultDto
{
    public bool IsFirstVisit { get; set; }
    public int XpAwarded { get; set; }
}
