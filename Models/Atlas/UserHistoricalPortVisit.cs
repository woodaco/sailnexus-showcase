namespace SailNexus.Models.Atlas;

/// <summary>
/// Tracks which historical ports a user has "docked at" (clicked/explored)
/// in the History Atlas. First visit awards XP and produces a journey event.
/// One row per user × port pair.
/// </summary>
public class UserHistoricalPortVisit
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int HistoricalPortId { get; set; }
    public DateTime FirstVisitedAt { get; set; } = DateTime.UtcNow;

    public virtual HistoricalPort HistoricalPort { get; set; } = null!;
}
