namespace SailNexus.Models.Atlas;

/// <summary>
/// Difficulty tiers for codex entries. Aligned with the atlas rank ladder
/// (Deckhand → Master Mariner): Tier 1 entries are readable at rank 0;
/// Tier 5 entries assume Master-level background knowledge.
/// Used for curriculum sequencing and for XP multipliers
/// (a Tier 5 read is worth ~5x a Tier 1 read).
/// </summary>
public enum CodexDifficultyTier
{
    Deckhand = 1,
    AbleSeaman = 2,
    Bosun = 3,
    Mate = 4,
    Master = 5,
}

/// <summary>
/// The seven ranks in the atlas progression ladder. XP + gate requirements
/// promote the user up the ladder; values are stable for serialization.
/// </summary>
public enum AtlasRank
{
    Deckhand = 0,
    AbleSeaman = 1,
    Bosun = 2,
    Mate = 3,
    Skipper = 4,
    Captain = 5,
    MasterMariner = 6,
}

/// <summary>
/// Visual "kind" of a codex entry. Drives which layout template the
/// frontend reader uses (e.g., a 3D entry gets a canvas area; a diagram
/// entry gets a figure-first layout).
/// </summary>
public enum CodexVisualKind
{
    Text = 0,
    Diagram = 1,
    Animation = 2,
    ThreeD = 3,
    Video = 4,
    Map = 5,
    InteractiveLab = 6,
}

/// <summary>
/// Publication status for a codex entry. Drafts are only visible to
/// admins; Published entries surface to all authenticated users;
/// Deprecated entries still render (for bookmarks/links) but are
/// excluded from search and curriculum recommendations.
/// </summary>
public enum CodexStatus
{
    Draft = 0,
    Published = 1,
    Deprecated = 2,
}

/// <summary>
/// Per-user state of a single codex entry. Unread → InProgress → Read → Mastered.
/// Mastered requires a quiz score ≥ 80%.
/// </summary>
public enum CodexEntryStateKind
{
    Unread = 0,
    InProgress = 1,
    Read = 2,
    Mastered = 3,
}

/// <summary>
/// Lab type discriminator — the frontend uses this to route to the
/// correct lab component (KnotTyerLab, PointsOfSailLab, etc.).
/// New labs append here and never renumber.
/// </summary>
public enum InteractiveLabKind
{
    PointsOfSail = 0,
    KnotTyer = 1,
    SailTrim = 2,
    ColregsScenario = 3,
    WeatherRouting = 4,
    CelestialNav = 5,
    DockingSim = 6,
    Anchoring = 7,
    HeavyWeatherDecision = 8,
    BuoyageRecognition = 9,
}

public enum InteractiveLabCompletionState
{
    NotStarted = 0,
    InProgress = 1,
    Completed = 2,
    Mastered = 3,
}

/// <summary>
/// Source of an authoring job. Seed imports come from the dev-time MDX
/// sync tool; AI imports run through the Python LLM bridge; community
/// submissions come through the user submission workflow.
/// </summary>
public enum AtlasAuthoringSource
{
    SeedImport = 0,
    WikipediaImport = 1,
    BowditchImport = 2,
    UscgImport = 3,
    NoaaImport = 4,
    LlmAuthoring = 5,
    CommunitySubmission = 6,
}

/// <summary>
/// State of an authoring job as it moves through the ingestion pipeline.
/// </summary>
public enum AtlasAuthoringStatus
{
    Queued = 0,
    Fetching = 1,
    Rewriting = 2,
    AwaitingReview = 3,
    Published = 4,
    Rejected = 5,
    Failed = 6,
}

/// <summary>
/// Rarity of a glossary term (drives the hover-bubble styling and XP).
/// Common terms show up everywhere on listings; legendary terms are
/// rare period technicalities (e.g., "deadeye", "baggywrinkle").
/// </summary>
public enum GlossaryRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
    Legendary = 3,
}

/// <summary>Classification of a named waypoint along a famous voyage.</summary>
public enum VoyageWaypointKind
{
    Departure = 0,
    Port = 1,
    Discovery = 2,
    Event = 3,
    Arrival = 4,
}
