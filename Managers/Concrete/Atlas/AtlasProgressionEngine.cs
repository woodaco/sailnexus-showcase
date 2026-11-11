using SailNexus.Models.Atlas;

namespace SailNexus.Managers.Concrete.Atlas;

/// <summary>
/// Pure-function atlas progression math. Mirrors the "computed from
/// aggregates, not persisted" philosophy of
/// <see cref="Journey.JourneyMilestoneCalculator"/> and
/// <see cref="Journey.JourneyStageCalculator"/> — given a user's
/// state + events, the same rank + XP + gate decisions come out every
/// time with no database writes.
///
/// The XP economy (per plan mossy-twirling-frog):
///  • Read an entry: 10 XP × difficulty tier (Tier 1 = 1x, Tier 5 = 5x)
///  • Master an entry: base Read XP × 2 bonus (additive on top of read)
///  • Learn a glossary term: 2 XP (first encounter only; rarity multiplier applied)
///  • Complete a lab: 100 XP base
///  • Master a lab: +50 XP on top of complete
///  • Replay a lab with improved score: 25 XP
///  • Streak bonus: ×1.10 while streak ≥ 3, ×1.25 while streak ≥ 7
///  (bonus is NOT baked into stored XP — it's applied at award time)
///
/// The rank ladder is a flat 7-step progression. Gate requirements
/// beyond pure XP (e.g., "spanning ≥ 3 pillars") are evaluated here
/// so the caller can ask one question — "what rank should this user
/// be at?" — and get a deterministic answer.
/// </summary>
public class AtlasProgressionEngine
{
    /// <summary>
    /// Rank band cutoffs. <see cref="Bands"/>[i] is the XP required to
    /// reach <see cref="AtlasRank"/> value i. Index 0 (Deckhand) is 0.
    /// </summary>
    public static readonly IReadOnlyList<RankBand> Bands = new[]
    {
        new RankBand(AtlasRank.Deckhand,      "Deckhand",       XpRequired:     0, MinEntriesRead:   0, MinLabsCompleted: 0, MinDistinctPillars: 0),
        new RankBand(AtlasRank.AbleSeaman,    "Able Seaman",    XpRequired:   200, MinEntriesRead:  10, MinLabsCompleted: 1, MinDistinctPillars: 3),
        new RankBand(AtlasRank.Bosun,         "Bosun",          XpRequired:   600, MinEntriesRead:  30, MinLabsCompleted: 2, MinDistinctPillars: 5),
        new RankBand(AtlasRank.Mate,          "Mate",           XpRequired:  1500, MinEntriesRead:  75, MinLabsCompleted: 3, MinDistinctPillars: 8),
        new RankBand(AtlasRank.Skipper,       "Skipper",        XpRequired:  3500, MinEntriesRead: 150, MinLabsCompleted: 4, MinDistinctPillars: 10),
        new RankBand(AtlasRank.Captain,       "Captain",        XpRequired:  7500, MinEntriesRead: 300, MinLabsCompleted: 5, MinDistinctPillars: 12),
        new RankBand(AtlasRank.MasterMariner, "Master Mariner", XpRequired: 15000, MinEntriesRead: 500, MinLabsCompleted: 8, MinDistinctPillars: 15),
    };

    /// <summary>
    /// XP awarded for reading a codex entry of the given difficulty tier.
    /// Streak and any other runtime multipliers are applied on top by
    /// the caller — this method returns the base value only.
    /// </summary>
    public int GetReadXp(CodexDifficultyTier difficulty)
    {
        return 10 * (int)difficulty;
    }

    /// <summary>
    /// XP bonus for mastering an entry (passing the quiz ≥ passing score).
    /// Bonus is ADDED to the base read XP; total mastery reward is
    /// <c>GetReadXp + GetMasteryBonus</c>.
    /// </summary>
    public int GetMasteryBonus(CodexDifficultyTier difficulty)
    {
        return 10 * (int)difficulty;
    }

    /// <summary>
    /// First-time glossary term XP, scaled by the term's rarity.
    /// </summary>
    public int GetGlossaryXp(GlossaryRarity rarity) => rarity switch
    {
        GlossaryRarity.Common => 2,
        GlossaryRarity.Uncommon => 5,
        GlossaryRarity.Rare => 10,
        GlossaryRarity.Legendary => 25,
        _ => 2,
    };

    /// <summary>XP for first-time lab completion.</summary>
    public int GetLabCompletionXp() => 100;

    /// <summary>Additional XP for lab mastery (perfect or significantly improved score).</summary>
    public int GetLabMasteryBonus() => 50;

    /// <summary>Replay bonus — awarded when a user beats their previous best.</summary>
    public int GetLabReplayBonus() => 25;

    /// <summary>
    /// Multiply an awarded XP amount by any streak bonus active on the
    /// given streak length. Streak bonuses are applied at award time,
    /// not retroactively to historical reads.
    /// </summary>
    public int ApplyStreakMultiplier(int baseXp, int streakDays)
    {
        if (streakDays >= 7) return (int)Math.Round(baseXp * 1.25);
        if (streakDays >= 3) return (int)Math.Round(baseXp * 1.10);
        return baseXp;
    }

    /// <summary>
    /// Determine the highest rank a user qualifies for given their
    /// current progress snapshot. This is the authoritative answer;
    /// the <see cref="UserAtlasProgress.CurrentRank"/> column is just
    /// a cache of this result.
    /// </summary>
    public AtlasRank ComputeRank(RankEvaluationInput input)
    {
        var current = AtlasRank.Deckhand;
        foreach (var band in Bands)
        {
            if (input.XpTotal >= band.XpRequired &&
                input.EntriesRead >= band.MinEntriesRead &&
                input.LabsCompleted >= band.MinLabsCompleted &&
                input.DistinctPillarsTouched >= band.MinDistinctPillars)
            {
                current = band.Rank;
            }
            else
            {
                break;
            }
        }
        return current;
    }

    /// <summary>
    /// Full progress summary built from a <see cref="UserAtlasProgress"/>
    /// cache row plus the current rank computation. Returns the DTO-ready
    /// shape so controllers don't need to duplicate the math.
    /// </summary>
    public ProgressionSnapshot BuildSnapshot(UserAtlasProgress progress)
    {
        var input = new RankEvaluationInput(
            XpTotal: progress.XpTotal,
            EntriesRead: progress.EntriesRead,
            LabsCompleted: progress.LabsCompleted,
            DistinctPillarsTouched: progress.DistinctPillarsTouched);

        var rank = ComputeRank(input);
        var currentBand = Bands.First(b => b.Rank == rank);
        var nextBand = Bands
            .SkipWhile(b => b.Rank != rank)
            .Skip(1)
            .FirstOrDefault();

        // Clamp xpIntoCurrentBand to the band width. Without this clamp, a user
        // whose XP has sailed past the next band's XP gate but who is still
        // held at the current rank by a non-XP gate (entries / labs / pillars)
        // would report xpIntoCurrentBand > xpForNextRank — which makes the
        // frontend label "X XP to next rank" go negative.
        var bandWidth = nextBand is null ? 0 : nextBand.XpRequired - currentBand.XpRequired;
        var rawXpIntoBand = progress.XpTotal - currentBand.XpRequired;
        var xpIntoCurrentBand = bandWidth <= 0
            ? Math.Max(0, rawXpIntoBand)
            : Math.Clamp(rawXpIntoBand, 0, bandWidth);

        NextRankRequirementsSnapshot? nextRequirements = null;
        if (nextBand is not null)
        {
            nextRequirements = new NextRankRequirementsSnapshot(
                XpRemaining: Math.Max(0, nextBand.XpRequired - progress.XpTotal),
                EntriesReadRemaining: Math.Max(0, nextBand.MinEntriesRead - progress.EntriesRead),
                LabsCompletedRemaining: Math.Max(0, nextBand.MinLabsCompleted - progress.LabsCompleted),
                DistinctPillarsRemaining: Math.Max(0, nextBand.MinDistinctPillars - progress.DistinctPillarsTouched));
        }

        return new ProgressionSnapshot(
            Rank: rank,
            RankName: currentBand.Name,
            NextRankName: nextBand?.Name,
            XpTotal: progress.XpTotal,
            XpIntoCurrentBand: xpIntoCurrentBand,
            XpForNextRank: Math.Max(0, bandWidth),
            NextRankRequirements: nextRequirements);
    }
}

/// <summary>
/// One rung of the seven-rank progression ladder. XP is the primary
/// gate; the min-count fields enforce additional cross-pillar /
/// hands-on requirements on top of raw XP.
/// </summary>
public sealed record RankBand(
    AtlasRank Rank,
    string Name,
    int XpRequired,
    int MinEntriesRead,
    int MinLabsCompleted,
    int MinDistinctPillars);

/// <summary>Inputs to the rank calculator — a pure value object.</summary>
public sealed record RankEvaluationInput(
    int XpTotal,
    int EntriesRead,
    int LabsCompleted,
    int DistinctPillarsTouched);

/// <summary>The rank + XP band summary returned to controllers.</summary>
public sealed record ProgressionSnapshot(
    AtlasRank Rank,
    string RankName,
    string? NextRankName,
    int XpTotal,
    int XpIntoCurrentBand,
    int XpForNextRank,
    NextRankRequirementsSnapshot? NextRankRequirements);

/// <summary>
/// What stands between the user and the next rank, broken out by gate.
/// Null on <see cref="ProgressionSnapshot"/> when the user is at max rank.
/// Every counter is zero when its gate is already satisfied, so the UI can
/// pick whichever is non-zero as the "real blocker" to surface.
/// </summary>
public sealed record NextRankRequirementsSnapshot(
    int XpRemaining,
    int EntriesReadRemaining,
    int LabsCompletedRemaining,
    int DistinctPillarsRemaining);
