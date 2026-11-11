namespace SailNexus.Models.Atlas;

/// <summary>
/// Per-user cached progress summary for the atlas. Denormalized from
/// <see cref="UserCodexEntryState"/> + <see cref="UserInteractiveLabState"/>
/// for cheap dashboard reads. Rebuilt on every event write by
/// <c>AtlasProgressionEngine</c> — the cache is never the source of
/// truth, just a fast read path (same philosophy as
/// <c>JourneyStageCalculator</c>: computed from aggregates).
///
/// One row per <see cref="UserId"/>.
/// </summary>
public class UserAtlasProgress
{
    public int Id { get; set; }
    public int UserId { get; set; }

    public int XpTotal { get; set; }
    public AtlasRank CurrentRank { get; set; } = AtlasRank.Deckhand;
    public DateTime? CurrentRankReachedAt { get; set; }

    public int EntriesRead { get; set; }
    public int EntriesMastered { get; set; }
    public int GlossaryTermsLearned { get; set; }
    public int LabsStarted { get; set; }
    public int LabsCompleted { get; set; }
    public int LabsMastered { get; set; }

    /// <summary>Number of distinct pillars touched (for the Polymath milestone).</summary>
    public int DistinctPillarsTouched { get; set; }

    /// <summary>Current consecutive-day activity streak.</summary>
    public int StreakDays { get; set; }

    /// <summary>Highest streak ever achieved (for milestone eligibility).</summary>
    public int LongestStreakDays { get; set; }

    public DateTime? LastActivityDate { get; set; }

    /// <summary>
    /// JSON map of <c>pillarId → {read, total, mastered, xp}</c> for
    /// the per-pillar progress ring UI. Regenerated on every update.
    /// </summary>
    public string PillarProgressJson { get; set; } = "{}";

    /// <summary>JSON map of user preferences (ambient audio, preferred difficulty).</summary>
    public string PreferencesJson { get; set; } = "{}";

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }
}
