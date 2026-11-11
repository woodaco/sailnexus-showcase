using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// Seeds all 10 interactive lab metadata records. The actual lab UI
/// lives in the frontend (<c>labs/*Lab.svelte</c>); these records
/// supply the DB rows that <see cref="Managers.Concrete.Atlas.AtlasHistoryManager"/>
/// looks up when recording completions.
/// </summary>
public class InteractiveLabContentPack : IAtlasContentPack
{
    public string PackId => "interactive-labs";

    public IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds)
        => Enumerable.Empty<CodexEntry>();

    public IEnumerable<GlossaryTerm> GetGlossaryTerms(
        Dictionary<string, int> pillarIds)
        => Enumerable.Empty<GlossaryTerm>();

    public IEnumerable<QuizSeedStub> GetQuizzes()
        => Enumerable.Empty<QuizSeedStub>();

    public IEnumerable<InteractiveLabSeedStub> GetInteractiveLabs() => new[]
    {
        new InteractiveLabSeedStub
        {
            Slug = "points-of-sail",
            Title = "Points of Sail",
            Description = "Drag the wind arrow around the compass and visit all six sailing zones.",
            PillarSlug = "fundamentals",
            Kind = InteractiveLabKind.PointsOfSail,
            Difficulty = CodexDifficultyTier.Deckhand,
            EstimatedMinutes = 5,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "knot-tyer",
            Title = "Knot Tyer",
            Description = "Learn to tie 8 essential sailing knots step by step with animated rope paths.",
            PillarSlug = "seamanship",
            Kind = InteractiveLabKind.KnotTyer,
            Difficulty = CodexDifficultyTier.Deckhand,
            EstimatedMinutes = 15,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "colregs-scenario",
            Title = "COLREGS Scenarios",
            Description = "Test your knowledge of the International Rules for Preventing Collisions at Sea.",
            PillarSlug = "colregs",
            Kind = InteractiveLabKind.ColregsScenario,
            Difficulty = CodexDifficultyTier.AbleSeaman,
            EstimatedMinutes = 15,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "sail-trim",
            Title = "Sail Trim",
            Description = "Adjust sheet tension and watch telltales respond — find optimal trim for every point of sail.",
            PillarSlug = "fundamentals",
            Kind = InteractiveLabKind.SailTrim,
            Difficulty = CodexDifficultyTier.AbleSeaman,
            EstimatedMinutes = 10,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "weather-routing",
            Title = "Weather Routing",
            Description = "Plan sailing passages through wind forecasts — balance speed, comfort, and fuel.",
            PillarSlug = "passage-making",
            Kind = InteractiveLabKind.WeatherRouting,
            Difficulty = CodexDifficultyTier.Bosun,
            EstimatedMinutes = 20,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "celestial-nav",
            Title = "Celestial Navigation",
            Description = "Take virtual sextant sights, work up position lines, and plot a celestial fix.",
            PillarSlug = "navigation",
            Kind = InteractiveLabKind.CelestialNav,
            Difficulty = CodexDifficultyTier.Bosun,
            EstimatedMinutes = 20,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "docking-sim",
            Title = "Docking Simulator",
            Description = "Drive a boat into dock slips considering wind, current, and prop walk.",
            PillarSlug = "seamanship",
            Kind = InteractiveLabKind.DockingSim,
            Difficulty = CodexDifficultyTier.AbleSeaman,
            EstimatedMinutes = 10,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "anchoring",
            Title = "Anchoring",
            Description = "Choose the right anchor, calculate scope, and set it in varying conditions.",
            PillarSlug = "seamanship",
            Kind = InteractiveLabKind.Anchoring,
            Difficulty = CodexDifficultyTier.AbleSeaman,
            EstimatedMinutes = 10,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "heavy-weather-decision",
            Title = "Heavy Weather Decisions",
            Description = "Navigate branching scenarios as conditions deteriorate — reef, heave-to, or run?",
            PillarSlug = "safety",
            Kind = InteractiveLabKind.HeavyWeatherDecision,
            Difficulty = CodexDifficultyTier.Bosun,
            EstimatedMinutes = 15,
            XpReward = 100,
            XpReplayBonus = 25,
        },
        new InteractiveLabSeedStub
        {
            Slug = "buoyage-recognition",
            Title = "Buoyage Recognition",
            Description = "Identify IALA lateral, cardinal, and special marks by shape, color, and light pattern.",
            PillarSlug = "colregs",
            Kind = InteractiveLabKind.BuoyageRecognition,
            Difficulty = CodexDifficultyTier.Deckhand,
            EstimatedMinutes = 10,
            XpReward = 100,
            XpReplayBonus = 25,
        },
    };
}
