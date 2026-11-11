using SailNexus.Managers.Concrete.Atlas;
using SailNexus.Models.Atlas;
using Xunit;

namespace SailNexus.Tests.Unit.Atlas;

/// <summary>
/// Pure-function tests for <see cref="AtlasProgressionEngine"/>. No mocking
/// or database needed — every method is deterministic given its inputs.
/// </summary>
public class AtlasProgressionEngineTests
{
    private readonly AtlasProgressionEngine _sut = new();

    // ── GetReadXp ──────────────────────────────────────────────────

    [Theory]
    [InlineData(CodexDifficultyTier.Deckhand, 10)]
    [InlineData(CodexDifficultyTier.AbleSeaman, 20)]
    [InlineData(CodexDifficultyTier.Bosun, 30)]
    [InlineData(CodexDifficultyTier.Mate, 40)]
    [InlineData(CodexDifficultyTier.Master, 50)]
    public void GetReadXp_ReturnsCorrectValue(CodexDifficultyTier tier, int expected)
    {
        var actual = _sut.GetReadXp(tier);
        Assert.True(expected == actual, $"Read XP for tier {tier} should be {expected} but was {actual}");
    }

    // ── GetMasteryBonus ────────────────────────────────────────────

    [Theory]
    [InlineData(CodexDifficultyTier.Deckhand, 10)]
    [InlineData(CodexDifficultyTier.AbleSeaman, 20)]
    [InlineData(CodexDifficultyTier.Bosun, 30)]
    [InlineData(CodexDifficultyTier.Mate, 40)]
    [InlineData(CodexDifficultyTier.Master, 50)]
    public void GetMasteryBonus_ReturnsCorrectValue(CodexDifficultyTier tier, int expected)
    {
        var actual = _sut.GetMasteryBonus(tier);
        Assert.True(expected == actual, $"Mastery bonus for tier {tier} should be {expected} but was {actual}");
    }

    // ── GetGlossaryXp ──────────────────────────���──────────────────

    [Theory]
    [InlineData(GlossaryRarity.Common, 2)]
    [InlineData(GlossaryRarity.Uncommon, 5)]
    [InlineData(GlossaryRarity.Rare, 10)]
    [InlineData(GlossaryRarity.Legendary, 25)]
    public void GetGlossaryXp_ReturnsCorrectValue(GlossaryRarity rarity, int expected)
    {
        var actual = _sut.GetGlossaryXp(rarity);
        Assert.True(expected == actual, $"Glossary XP for rarity {rarity} should be {expected} but was {actual}");
    }

    // ── Lab XP constants ────��─────────────────────────────────────

    [Fact]
    public void GetLabCompletionXp_Returns100() => Assert.Equal(100, _sut.GetLabCompletionXp());

    [Fact]
    public void GetLabMasteryBonus_Returns50() => Assert.Equal(50, _sut.GetLabMasteryBonus());

    [Fact]
    public void GetLabReplayBonus_Returns25() => Assert.Equal(25, _sut.GetLabReplayBonus());

    // ── ApplyStreakMultiplier ──────��───────────────────────────────

    [Theory]
    [InlineData(0, 100, 100)]   // no streak
    [InlineData(1, 100, 100)]   // streak 1 — below threshold
    [InlineData(2, 100, 100)]   // streak 2 — still below
    [InlineData(3, 100, 110)]   // streak 3 => 1.10x
    [InlineData(6, 100, 110)]   // streak 6 => still 1.10x
    [InlineData(7, 100, 125)]   // streak 7 => 1.25x
    [InlineData(14, 100, 125)]  // streak 14 => still 1.25x cap
    [InlineData(30, 100, 125)]  // long streak => still 1.25x cap
    public void ApplyStreakMultiplier_ReturnsCorrectValue(int streak, int baseXp, int expected)
    {
        var actual = _sut.ApplyStreakMultiplier(baseXp, streak);
        Assert.True(expected == actual, $"Streak {streak} on baseXp {baseXp} should yield {expected} but was {actual}");
    }

    [Fact]
    public void ApplyStreakMultiplier_ZeroBaseXp_ReturnsZero()
    {
        var actual = _sut.ApplyStreakMultiplier(0, 7);
        Assert.True(actual == 0, $"Zero baseXp must short-circuit to 0 regardless of streak length, got {actual}");
    }

    // ── ComputeRank ───────────────────────────────────────────────

    [Theory]
    [InlineData(0, 0, 0, 0, AtlasRank.Deckhand)]
    [InlineData(200, 10, 1, 3, AtlasRank.AbleSeaman)]
    [InlineData(600, 30, 2, 5, AtlasRank.Bosun)]
    [InlineData(1500, 75, 3, 8, AtlasRank.Mate)]
    [InlineData(3500, 150, 4, 10, AtlasRank.Skipper)]
    [InlineData(7500, 300, 5, 12, AtlasRank.Captain)]
    [InlineData(15000, 500, 8, 15, AtlasRank.MasterMariner)]
    public void ComputeRank_ExactThresholds_ReturnsCorrectRank(
        int xp, int reads, int labs, int pillars, AtlasRank expected)
    {
        var input = new RankEvaluationInput(xp, reads, labs, pillars);
        var actual = _sut.ComputeRank(input);
        Assert.True(expected == actual, $"At thresholds (xp={xp}, reads={reads}, labs={labs}, pillars={pillars}) rank should be {expected} but was {actual}");
    }

    [Theory]
    [InlineData(199, 10, 1, 3, AtlasRank.Deckhand)]     // XP short by 1
    [InlineData(200, 9, 1, 3, AtlasRank.Deckhand)]      // entries short by 1
    [InlineData(200, 10, 0, 3, AtlasRank.Deckhand)]     // labs short by 1
    [InlineData(200, 10, 1, 2, AtlasRank.Deckhand)]     // pillars short by 1
    public void ComputeRank_MissingSingleGate_StaysAtPreviousRank(
        int xp, int reads, int labs, int pillars, AtlasRank expected)
    {
        var input = new RankEvaluationInput(xp, reads, labs, pillars);
        var actual = _sut.ComputeRank(input);
        Assert.True(expected == actual, $"With one gate short of next rank (xp={xp}, reads={reads}, labs={labs}, pillars={pillars}) rank should hold at {expected} but was {actual}");
    }

    [Fact]
    public void ComputeRank_OverqualifiedForMultipleRanks_ReturnsHighest()
    {
        // Far exceeds all requirements for MasterMariner
        var input = new RankEvaluationInput(
            XpTotal: 50000,
            EntriesRead: 1000,
            LabsCompleted: 20,
            DistinctPillarsTouched: 15);
        var actual = _sut.ComputeRank(input);
        Assert.True(actual == AtlasRank.MasterMariner, $"Vastly overqualified input must clamp to MasterMariner (the highest rank), got {actual}");
    }

    [Fact]
    public void ComputeRank_HighXpButNoOtherGates_StaysAtDeckhand()
    {
        // Tons of XP but no reads, labs, or pillars
        var input = new RankEvaluationInput(
            XpTotal: 100000,
            EntriesRead: 0,
            LabsCompleted: 0,
            DistinctPillarsTouched: 0);
        var actual = _sut.ComputeRank(input);
        Assert.True(actual == AtlasRank.Deckhand, $"XP alone must not promote past Deckhand without reads/labs/pillars, got {actual}");
    }

    // ── BuildSnapshot ─────────────────────────────────────────────

    [Fact]
    public void BuildSnapshot_AtDeckhand_ReturnsCorrectNextRank()
    {
        var progress = new UserAtlasProgress { XpTotal = 100, EntriesRead = 5 };
        var snapshot = _sut.BuildSnapshot(progress);

        Assert.True(snapshot.Rank == AtlasRank.Deckhand, $"Fresh user with 100 XP should be Deckhand, got {snapshot.Rank}");
        Assert.True(snapshot.RankName == "Deckhand", $"RankName should match Rank enum display; got '{snapshot.RankName}'");
        Assert.True(snapshot.NextRankName == "Able Seaman", $"Next rank after Deckhand should be 'Able Seaman'; got '{snapshot.NextRankName}'");
        Assert.True(snapshot.XpIntoCurrentBand == 100, $"With 100 total XP at Deckhand (band starts at 0), XpIntoCurrentBand should be 100; got {snapshot.XpIntoCurrentBand}");
        Assert.True(snapshot.XpForNextRank == 200, $"Deckhand→AbleSeaman band width should be 200 XP; got {snapshot.XpForNextRank}");
        Assert.True(snapshot.XpTotal == 100, $"XpTotal should mirror progress.XpTotal; got {snapshot.XpTotal}");
    }

    [Fact]
    public void BuildSnapshot_AtAbleSeaman_ShowsBandProgress()
    {
        var progress = new UserAtlasProgress
        {
            XpTotal = 400,
            EntriesRead = 10,
            LabsCompleted = 1,
            DistinctPillarsTouched = 3,
        };
        var snapshot = _sut.BuildSnapshot(progress);

        Assert.True(snapshot.Rank == AtlasRank.AbleSeaman, $"With xp=400, reads=10, labs=1, pillars=3 rank should be AbleSeaman; got {snapshot.Rank}");
        Assert.True(snapshot.RankName == "Able Seaman", $"RankName should be 'Able Seaman'; got '{snapshot.RankName}'");
        Assert.True(snapshot.NextRankName == "Bosun", $"Next rank after AbleSeaman should be 'Bosun'; got '{snapshot.NextRankName}'");
        // XP into current band: 400 - 200 (AbleSeaman threshold) = 200
        Assert.True(snapshot.XpIntoCurrentBand == 200, $"XpIntoCurrentBand = 400 - 200 (AbleSeaman threshold) should be 200; got {snapshot.XpIntoCurrentBand}");
        // XP for next rank: 600 (Bosun) - 200 (AbleSeaman) = 400
        Assert.True(snapshot.XpForNextRank == 400, $"AbleSeaman→Bosun band width = 600 - 200 should be 400; got {snapshot.XpForNextRank}");
    }

    [Fact]
    public void BuildSnapshot_AtMaxRank_ReturnsZeroXpForNextRank()
    {
        var progress = new UserAtlasProgress
        {
            XpTotal = 20000,
            EntriesRead = 500,
            LabsCompleted = 8,
            DistinctPillarsTouched = 15,
            CurrentRank = AtlasRank.MasterMariner,
        };
        var snapshot = _sut.BuildSnapshot(progress);

        Assert.True(snapshot.Rank == AtlasRank.MasterMariner, $"User with all max gates should be MasterMariner; got {snapshot.Rank}");
        Assert.True(snapshot.RankName == "Master Mariner", $"RankName should be 'Master Mariner'; got '{snapshot.RankName}'");
        Assert.Null(snapshot.NextRankName);
        Assert.True(snapshot.XpForNextRank == 0, $"At max rank XpForNextRank must be 0 to avoid 'till next level' UI; got {snapshot.XpForNextRank}");
        Assert.Null(snapshot.NextRankRequirements);
    }

    [Fact]
    public void BuildSnapshot_XpPastNextBandButEntriesBlocked_ClampsXpIntoCurrentBand()
    {
        // Reproduces the "-70 XP till level up" bug. User has enough XP for
        // Mate (1500) but not enough entries read (75 required, has 50), so
        // rank holds at Bosun. xpIntoCurrentBand must not exceed xpForNextRank.
        var progress = new UserAtlasProgress
        {
            XpTotal = 1570,
            EntriesRead = 50,
            LabsCompleted = 2,
            DistinctPillarsTouched = 5,
        };
        var snapshot = _sut.BuildSnapshot(progress);

        Assert.True(snapshot.Rank == AtlasRank.Bosun, $"Rank holds at Bosun when entries gate fails despite excess XP; got {snapshot.Rank}");
        Assert.True(snapshot.NextRankName == "Mate", $"Next rank after Bosun is 'Mate'; got '{snapshot.NextRankName}'");
        // Band width: 1500 (Mate) - 600 (Bosun) = 900. Clamped, not 970.
        Assert.True(snapshot.XpIntoCurrentBand == 900, $"XpIntoCurrentBand must clamp to band width 900 (not raw 970); regression-guards the '-70 XP till level up' bug; got {snapshot.XpIntoCurrentBand}");
        Assert.True(snapshot.XpForNextRank == 900, $"Mate band width should be 900; got {snapshot.XpForNextRank}");

        var req = snapshot.NextRankRequirements;
        Assert.NotNull(req);
        Assert.True(req!.XpRemaining == 0, $"XP overshoots gate so XpRemaining should be 0; got {req.XpRemaining}");
        Assert.True(req.EntriesReadRemaining == 25, $"EntriesReadRemaining = 75 - 50 should be 25; got {req.EntriesReadRemaining}");
        Assert.True(req.LabsCompletedRemaining == 1, $"LabsCompletedRemaining = 3 - 2 should be 1; got {req.LabsCompletedRemaining}");
        Assert.True(req.DistinctPillarsRemaining == 3, $"DistinctPillarsRemaining = 8 - 5 should be 3; got {req.DistinctPillarsRemaining}");
    }

    [Fact]
    public void BuildSnapshot_PartialProgressTowardNextBand_ReportsEveryRemainingGate()
    {
        // Fresh Deckhand with a bit of XP and one entry read — every gate
        // toward AbleSeaman still has a non-zero remaining count.
        var progress = new UserAtlasProgress
        {
            XpTotal = 50,
            EntriesRead = 1,
            LabsCompleted = 0,
            DistinctPillarsTouched = 0,
        };
        var snapshot = _sut.BuildSnapshot(progress);

        Assert.True(snapshot.Rank == AtlasRank.Deckhand, $"Fresh user should be Deckhand; got {snapshot.Rank}");
        Assert.True(snapshot.NextRankName == "Able Seaman", $"NextRankName should be 'Able Seaman'; got '{snapshot.NextRankName}'");
        Assert.True(snapshot.XpIntoCurrentBand == 50, $"XpIntoCurrentBand should equal raw XP at Deckhand; got {snapshot.XpIntoCurrentBand}");
        Assert.True(snapshot.XpForNextRank == 200, $"Deckhand→AbleSeaman band width is 200; got {snapshot.XpForNextRank}");

        var req = snapshot.NextRankRequirements;
        Assert.NotNull(req);
        Assert.True(req!.XpRemaining == 150, $"XpRemaining = 200 - 50 should be 150; got {req.XpRemaining}");
        Assert.True(req.EntriesReadRemaining == 9, $"EntriesReadRemaining = 10 - 1 should be 9; got {req.EntriesReadRemaining}");
        Assert.True(req.LabsCompletedRemaining == 1, $"LabsCompletedRemaining should be 1 (need 1, have 0); got {req.LabsCompletedRemaining}");
        Assert.True(req.DistinctPillarsRemaining == 3, $"DistinctPillarsRemaining should be 3 (need 3, have 0); got {req.DistinctPillarsRemaining}");
    }

    // ── Bands constant ──────��──────────────────────────────��──────

    [Fact]
    public void Bands_HasSevenEntries()
    {
        var count = AtlasProgressionEngine.Bands.Count;
        Assert.True(count == 7, $"Bands must have 7 entries (Deckhand..MasterMariner) for AtlasRank enum coverage; got {count}");
    }

    [Fact]
    public void Bands_XpThresholdsAreStrictlyIncreasing()
    {
        for (var i = 1; i < AtlasProgressionEngine.Bands.Count; i++)
        {
            Assert.True(
                AtlasProgressionEngine.Bands[i].XpRequired > AtlasProgressionEngine.Bands[i - 1].XpRequired,
                $"Band {i} XP ({AtlasProgressionEngine.Bands[i].XpRequired}) should be > band {i - 1} XP ({AtlasProgressionEngine.Bands[i - 1].XpRequired})");
        }
    }
}
