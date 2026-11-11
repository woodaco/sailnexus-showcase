using SailNexus.Models.Atlas;

namespace SailNexus.Services.Atlas.SeedContent;

/// <summary>
/// A pluggable content pack. Each implementation contributes a slice
/// of the atlas — a set of codex entries, glossary terms, and quizzes
/// scoped to a domain (fundamentals, seamanship, history, etc.).
///
/// Discovery is reflection-based: any class implementing this
/// interface in the <c>SailNexus.Services.Atlas.SeedContent</c>
/// namespace is automatically loaded by <see cref="AtlasSeedContent"/>
/// at seed time. No registration is required — drop a new file in the
/// folder, implement the interface, and the content is live on next
/// boot.
///
/// Returning an empty collection is legal for any of the three
/// methods if a pack is content-only for one slice (e.g., a glossary
/// pack that contributes no entries).
/// </summary>
public interface IAtlasContentPack
{
    /// <summary>Stable identifier for logging (e.g., "fundamentals", "history").</summary>
    string PackId { get; }

    /// <summary>
    /// Codex entries contributed by this pack. Slugs must be globally
    /// unique across all packs — the seed runner skips any slug that
    /// already exists in the database, so duplicate slugs between
    /// packs will silently deduplicate on first-insert-wins.
    /// </summary>
    IEnumerable<CodexEntry> GetEntries(
        Dictionary<string, int> pillarIds,
        Dictionary<string, int> topicIds);

    /// <summary>Glossary terms contributed by this pack.</summary>
    IEnumerable<GlossaryTerm> GetGlossaryTerms(Dictionary<string, int> pillarIds);

    /// <summary>
    /// Quizzes contributed by this pack. The seed runner resolves
    /// <see cref="Quiz.CodexEntryId"/> from the quiz's companion
    /// entry slug AFTER all entries have been written, so packs
    /// only need to produce quizzes with their target slug set in
    /// a well-known metadata field. See <see cref="QuizSeedStub"/>.
    /// </summary>
    IEnumerable<QuizSeedStub> GetQuizzes();

    /// <summary>Historical ports for the History Atlas globe.</summary>
    IEnumerable<HistoricalPort> GetHistoricalPorts() => Enumerable.Empty<HistoricalPort>();

    /// <summary>Famous voyages for the History Atlas globe.</summary>
    IEnumerable<FamousVoyage> GetFamousVoyages() => Enumerable.Empty<FamousVoyage>();

    /// <summary>Named waypoints along famous voyages in this pack.</summary>
    IEnumerable<VoyageWaypointSeedStub> GetVoyageWaypoints() => Enumerable.Empty<VoyageWaypointSeedStub>();

    /// <summary>Interactive lab metadata for the seed runner.</summary>
    IEnumerable<InteractiveLabSeedStub> GetInteractiveLabs() => Enumerable.Empty<InteractiveLabSeedStub>();
}

/// <summary>
/// Pre-link quiz stub. The seed runner resolves
/// <see cref="TargetEntrySlug"/> to an entry id after all entries are
/// inserted, so packs can reference entries by slug rather than id.
/// </summary>
public class QuizSeedStub
{
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string? TargetEntrySlug { get; set; }
    public int QuestionsPerAttempt { get; set; } = 5;
    public int PassingScorePct { get; set; } = 80;
    public List<QuizQuestionSeedStub> Questions { get; set; } = new();
}

public class QuizQuestionSeedStub
{
    public string Prompt { get; set; } = string.Empty;
    public List<string> Choices { get; set; } = new();
    public int CorrectChoiceIndex { get; set; }
    public string? Explanation { get; set; }
    public string? ImageUrl { get; set; }
}

/// <summary>Seed data for a named waypoint along a famous voyage.</summary>
public class VoyageWaypointSeedStub
{
    public string VoyageSlug { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public string Name { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? EventDescription { get; set; }
    public string? EventDate { get; set; }
    public int Kind { get; set; } // VoyageWaypointKind enum value
}

/// <summary>
/// Seed stub for an interactive lab. The seed runner resolves
/// <see cref="PillarSlug"/> to a pillar ID after pillars are loaded.
/// </summary>
public class InteractiveLabSeedStub
{
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string PillarSlug { get; set; } = string.Empty;
    public InteractiveLabKind Kind { get; set; }
    public CodexDifficultyTier Difficulty { get; set; } = CodexDifficultyTier.Deckhand;
    public int EstimatedMinutes { get; set; } = 10;
    public int XpReward { get; set; } = 100;
    public int XpReplayBonus { get; set; } = 25;
    public string ConfigJson { get; set; } = "{}";
}
