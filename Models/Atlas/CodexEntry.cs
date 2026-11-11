namespace SailNexus.Models.Atlas;

/// <summary>
/// The atomic unit of the sailing atlas: one encyclopedia article,
/// tutorial, history page, or how-to. Stored as MDX so interactive
/// Svelte components (knot diagrams, points-of-sail interactives,
/// citation blocks) can be embedded inside prose at render time.
///
/// Indexing fields (<see cref="LastIndexedAt"/>, <see cref="IndexVersion"/>,
/// <see cref="ContentHash"/>) mirror <c>BoatListing</c>'s pattern so the
/// same nightly reconcile job semantics can sweep unindexed/stale rows
/// into the Python/Qdrant embedding pipeline.
/// </summary>
public class CodexEntry
{
    public int Id { get; set; }

    /// <summary>URL-safe stable identifier (e.g., "points-of-sail", "slocum-spray-1895").</summary>
    public string Slug { get; set; } = string.Empty;

    public int PillarId { get; set; }
    public int TopicId { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }

    /// <summary>1–2 sentence card summary.</summary>
    public string Summary { get; set; } = string.Empty;

    /// <summary>
    /// Full body in MDX format (Markdown + embedded Svelte component tags).
    /// Rendered by the frontend via MDsveX, never interpreted server-side.
    /// </summary>
    public string BodyMdx { get; set; } = string.Empty;

    public CodexDifficultyTier Difficulty { get; set; } = CodexDifficultyTier.Deckhand;

    /// <summary>Average read time in minutes for XP calculation and UI badges.</summary>
    public int EstimatedMinutes { get; set; } = 5;

    public CodexVisualKind VisualKind { get; set; } = CodexVisualKind.Text;

    /// <summary>Optional hero image shown at the top of the reader.</summary>
    public string? HeroImageUrl { get; set; }

    /// <summary>Optional attribution for the hero image (photographer, museum, etc.).</summary>
    public string? HeroImageAttribution { get; set; }

    /// <summary>
    /// Optional FK to an interactive lab that complements this entry.
    /// When set, the reader shows a "Launch Lab" button.
    /// </summary>
    public int? InteractiveLabId { get; set; }

    // ── Cross-linking (JSON arrays of slugs for cheap reads without joins) ──

    /// <summary>JSON array of tag strings for search and filtering.</summary>
    public string TagsJson { get; set; } = "[]";

    /// <summary>JSON array of prerequisite entry slugs (unlock graph).</summary>
    public string PrerequisiteSlugsJson { get; set; } = "[]";

    /// <summary>JSON array of related entry slugs (see-also, not prerequisite).</summary>
    public string RelatedEntrySlugsJson { get; set; } = "[]";

    /// <summary>
    /// JSON array of boat spec anchors (e.g., ["rig:sloop", "keel:full", "hull:steel"]).
    /// Used by the Boat Detail Lore tab to auto-match entries to a boat's specs.
    /// </summary>
    public string BoatAnchorSpecsJson { get; set; } = "[]";

    /// <summary>JSON array of structured citations (source, url, year, author).</summary>
    public string SourceCitationsJson { get; set; } = "[]";

    // ── Indexing state (mirrors BoatListing pattern) ────────────────────

    /// <summary>
    /// SHA256 of the body/title/summary. A change triggers re-embedding
    /// in Qdrant on the next reconcile sweep.
    /// </summary>
    public string? ContentHash { get; set; }

    /// <summary>Set when the entry is successfully embedded in Qdrant.</summary>
    public DateTime? LastIndexedAt { get; set; }

    /// <summary>Embedding model version used at last index (for forced re-index on model upgrade).</summary>
    public string? IndexVersion { get; set; }

    /// <summary>Count of consecutive index failures; reset to 0 on success.</summary>
    public int IndexFailureCount { get; set; }

    // ── Publication ─────────────────────────────────────────────────────

    public CodexStatus Status { get; set; } = CodexStatus.Draft;
    public int Version { get; set; } = 1;

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }
    public DateTime? PublishedDate { get; set; }

    /// <summary>Optional author user id for community submissions. Null for seed/AI content.</summary>
    public int? AuthoredByUserId { get; set; }

    // Navigation
    public virtual Pillar Pillar { get; set; } = null!;
    public virtual Topic Topic { get; set; } = null!;
    public virtual InteractiveLab? InteractiveLab { get; set; }
}
