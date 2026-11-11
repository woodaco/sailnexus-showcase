namespace SailNexus.Models.Atlas;

/// <summary>
/// Mid-level grouping inside a <see cref="Pillar"/>. A pillar may have
/// 2–6 topics (e.g., Seamanship → Knots, Docking, Anchoring, MOB,
/// Sail Trim, Line Handling). Topics exist to make pillar landing
/// pages scannable and to group entries in the constellation atlas.
/// </summary>
public class Topic
{
    public int Id { get; set; }
    public int PillarId { get; set; }

    /// <summary>URL-safe stable identifier unique within a pillar (e.g., "knots").</summary>
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconName { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public virtual Pillar Pillar { get; set; } = null!;
    public virtual ICollection<CodexEntry> CodexEntries { get; set; } = new List<CodexEntry>();
}
