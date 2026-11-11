namespace SailNexus.Models.Atlas;

/// <summary>
/// Tracks which famous voyages a user has "explored" (clicked/viewed)
/// in the History Atlas. First exploration awards XP and produces a journey event.
/// One row per user × voyage pair.
/// </summary>
public class UserFamousVoyageVisit
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int FamousVoyageId { get; set; }
    public DateTime FirstExploredAt { get; set; } = DateTime.UtcNow;

    public virtual FamousVoyage FamousVoyage { get; set; } = null!;
}
