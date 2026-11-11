namespace SailNexus.Models.Atlas;

/// <summary>
/// Per-user × per-interactive-lab state row. Records best scores,
/// attempts, and completion status for the lab collector to emit
/// journey events.
/// </summary>
public class UserInteractiveLabState
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int InteractiveLabId { get; set; }

    public InteractiveLabCompletionState State { get; set; } = InteractiveLabCompletionState.NotStarted;

    public int Attempts { get; set; }
    public int BestScorePct { get; set; }
    public int LastScorePct { get; set; }

    public DateTime? FirstStartedAt { get; set; }
    public DateTime? FirstCompletedAt { get; set; }
    public DateTime? MasteredAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }

    public int SecondsSpent { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;

    public virtual InteractiveLab InteractiveLab { get; set; } = null!;
}
