using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Listing-card-shaped DTO used by the labs landing/index page. Slim
/// projection — no config JSON, no description body. Includes the
/// caller's per-lab state when authenticated so the UI can render
/// completed/mastered badges on the card.
/// </summary>
public class AtlasLabSummaryDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public string PillarName { get; set; } = string.Empty;
    public InteractiveLabKind Kind { get; set; }
    public CodexDifficultyTier Difficulty { get; set; }

    /// <summary>Estimated completion time in minutes.</summary>
    public int EstimatedMinutes { get; set; }
    public int XpReward { get; set; }
    public string? HeroImageUrl { get; set; }

    /// <summary>Per-caller state (null for anonymous).</summary>
    public AtlasLabUserStateDto? UserState { get; set; }
}

/// <summary>
/// Full lab detail used by the lab runner shell — adds description,
/// config JSON, and (when authenticated) the caller's attempt history.
/// </summary>
public class AtlasLabDetailDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public string PillarName { get; set; } = string.Empty;
    public InteractiveLabKind Kind { get; set; }
    public CodexDifficultyTier Difficulty { get; set; }
    public int EstimatedMinutes { get; set; }
    public int XpReward { get; set; }
    public int XpReplayBonus { get; set; }
    public string ConfigJson { get; set; } = "{}";
    public string? HeroImageUrl { get; set; }
    public AtlasLabUserStateDto? UserState { get; set; }
}

/// <summary>Per-caller state for a single interactive lab.</summary>
public class AtlasLabUserStateDto
{
    public InteractiveLabCompletionState State { get; set; }
    public int Attempts { get; set; }
    public int BestScorePct { get; set; }
    public int LastScorePct { get; set; }
    public DateTime? FirstStartedAt { get; set; }
    public DateTime? FirstCompletedAt { get; set; }
    public DateTime? MasteredAt { get; set; }
    public DateTime? LastAttemptAt { get; set; }
}
