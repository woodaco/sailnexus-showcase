namespace SailNexus.DTOs.Journey;

/// <summary>
/// A commendation / achievement earned (or in progress) during the voyage.
/// Computed from aggregate queries — no persistence is required.
/// </summary>
public class JourneyMilestone
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public JourneyMilestoneRarity Rarity { get; set; }
    public bool IsUnlocked { get; set; }
    public DateTime? UnlockedAt { get; set; }

    /// <summary>Current progress toward the milestone (0..Target).</summary>
    public int Progress { get; set; }

    /// <summary>Target value required to unlock (typically a count).</summary>
    public int Target { get; set; }

    /// <summary>Id of the event that unlocked this milestone, when known.</summary>
    public string? TriggeringEventId { get; set; }
}

public enum JourneyMilestoneRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
    Epic = 3,
    Legendary = 4,
}
