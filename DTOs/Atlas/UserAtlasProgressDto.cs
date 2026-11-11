using SailNexus.Models.Atlas;

namespace SailNexus.DTOs.Atlas;

/// <summary>
/// User-facing progress summary for the dashboard rank badge, Voyage
/// page hero, and atlas landing page.
/// </summary>
public class UserAtlasProgressDto
{
    public int XpTotal { get; set; }
    public AtlasRank CurrentRank { get; set; }
    public string CurrentRankName { get; set; } = string.Empty;
    public DateTime? CurrentRankReachedAt { get; set; }

    /// <summary>XP required to reach the next rank (0 if at max).</summary>
    public int XpForNextRank { get; set; }

    /// <summary>XP earned toward next rank, i.e. <c>XpTotal - PrevRankCutoff</c>.</summary>
    public int XpIntoCurrentBand { get; set; }

    /// <summary>Next rank's name (null if at max).</summary>
    public string? NextRankName { get; set; }

    /// <summary>
    /// Per-gate breakdown of what the user still needs to advance. Null at
    /// max rank. Every counter is zero when its gate is already satisfied,
    /// so the UI surfaces whichever is non-zero as the primary blocker.
    /// </summary>
    public NextRankRequirementsDto? NextRankRequirements { get; set; }

    public int EntriesRead { get; set; }
    public int EntriesMastered { get; set; }
    public int GlossaryTermsLearned { get; set; }
    public int LabsCompleted { get; set; }
    public int LabsMastered { get; set; }
    public int DistinctPillarsTouched { get; set; }

    public int StreakDays { get; set; }
    public int LongestStreakDays { get; set; }
    public DateTime? LastActivityDate { get; set; }

    /// <summary>Per-pillar progress for the pillar ring UI.</summary>
    public List<PillarProgressDto> PillarProgress { get; set; } = new();
}

/// <summary>
/// Gate-by-gate remaining counts to reach the next rank. All fields are
/// non-negative (zero means "satisfied"). See
/// <see cref="SailNexus.Managers.Concrete.Atlas.NextRankRequirementsSnapshot"/>.
/// </summary>
public class NextRankRequirementsDto
{
    public int XpRemaining { get; set; }
    public int EntriesReadRemaining { get; set; }
    public int LabsCompletedRemaining { get; set; }
    public int DistinctPillarsRemaining { get; set; }
}

public class PillarProgressDto
{
    public int PillarId { get; set; }
    public string PillarSlug { get; set; } = string.Empty;
    public string PillarName { get; set; } = string.Empty;
    public int EntriesRead { get; set; }
    public int EntriesMastered { get; set; }
    public int EntriesTotal { get; set; }
    public int XpEarned { get; set; }
}
