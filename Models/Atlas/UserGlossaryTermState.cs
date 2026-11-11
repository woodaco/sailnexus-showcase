namespace SailNexus.Models.Atlas;

/// <summary>
/// Per-user × per-glossary-term learning state. The frontend inline
/// highlighter fires "learned" when a user hovers a term long enough
/// to read the bubble (first time only); this row captures that.
///
/// Used by the <c>AtlasGlossaryCollector</c> to emit
/// <c>GlossaryTermLearned</c> journey events, rate-limited to 5/day
/// at the collector layer.
/// </summary>
public class UserGlossaryTermState
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public int GlossaryTermId { get; set; }

    public DateTime FirstLearnedAt { get; set; } = DateTime.UtcNow;
    public int HoverCount { get; set; }
    public DateTime? LastHoverAt { get; set; }

    public virtual GlossaryTerm GlossaryTerm { get; set; } = null!;
}
