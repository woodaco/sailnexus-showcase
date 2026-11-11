namespace SailNexus.Models.Atlas;

/// <summary>
/// Metadata record for a hands-on mini-experience — knot tyer, points-of-sail
/// radial, sail trim simulator, COLREGS scenario quiz, weather routing
/// sandbox, celestial nav drill, docking sim, anchoring lab, heavy-weather
/// decision tree, buoyage recognition.
///
/// The lab's actual UI lives in the frontend (<c>labs/*Lab.svelte</c>);
/// this record supplies the menu entry, XP reward, difficulty, and any
/// configurable parameters (e.g., which knots a knot-tyer instance covers).
/// </summary>
public class InteractiveLab
{
    public int Id { get; set; }

    /// <summary>URL-safe slug (e.g., "knot-tyer", "points-of-sail").</summary>
    public string Slug { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public int PillarId { get; set; }

    public InteractiveLabKind Kind { get; set; }
    public CodexDifficultyTier Difficulty { get; set; } = CodexDifficultyTier.Deckhand;

    /// <summary>Estimated completion time in minutes.</summary>
    public int EstimatedMinutes { get; set; } = 10;

    /// <summary>XP awarded for first-time completion.</summary>
    public int XpReward { get; set; } = 100;

    /// <summary>XP awarded for each subsequent replay with an improved score.</summary>
    public int XpReplayBonus { get; set; } = 25;

    /// <summary>
    /// Free-form JSON configuration consumed by the lab's frontend component.
    /// Each lab kind has its own schema (e.g., knot list, sail plan,
    /// weather scenario) — validation lives in the frontend component.
    /// </summary>
    public string ConfigJson { get; set; } = "{}";

    public string? HeroImageUrl { get; set; }

    public CodexStatus Status { get; set; } = CodexStatus.Draft;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }

    public virtual Pillar Pillar { get; set; } = null!;
}
