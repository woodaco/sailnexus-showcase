namespace SailNexus.Models.Atlas;

/// <summary>
/// A single piece of sailing nomenclature (e.g., "halyard", "clew",
/// "luff", "ballast ratio"). Separate table from <see cref="CodexEntry"/>
/// because glossary terms are lightweight and read-heavy: the frontend
/// fetches the entire glossary once at app boot and auto-wraps known
/// terms in any text blob on the page (boat specs, listing titles,
/// journey event cards) via <c>GlossaryHighlightRenderer</c>.
/// </summary>
public class GlossaryTerm
{
    public int Id { get; set; }

    /// <summary>URL-safe slug (e.g., "halyard", "ballast-ratio").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Canonical display term (e.g., "Halyard").</summary>
    public string Term { get; set; } = string.Empty;

    /// <summary>Optional pronunciation hint (e.g., "hal-yard").</summary>
    public string? Pronunciation { get; set; }

    /// <summary>One-sentence definition shown in hover bubbles.</summary>
    public string ShortDefinition { get; set; } = string.Empty;

    /// <summary>Full explanation shown in the glossary drawer.</summary>
    public string? LongDefinition { get; set; }

    /// <summary>
    /// JSON array of alias strings (synonyms, British/American variants,
    /// common misspellings) used by the inline highlighter's Trie.
    /// </summary>
    public string AliasesJson { get; set; } = "[]";

    public GlossaryRarity Rarity { get; set; } = GlossaryRarity.Common;

    /// <summary>Optional FK to a deeper codex entry for "read more".</summary>
    public int? LinkedCodexEntryId { get; set; }

    /// <summary>Optional small illustration URL.</summary>
    public string? ImageUrl { get; set; }

    /// <summary>Optional pillar this term is primarily associated with (for colour coding).</summary>
    public int? PrimaryPillarId { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedDate { get; set; }

    public virtual CodexEntry? LinkedCodexEntry { get; set; }
    public virtual Pillar? PrimaryPillar { get; set; }
}
