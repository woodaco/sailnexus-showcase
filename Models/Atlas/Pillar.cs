namespace SailNexus.Models.Atlas;

/// <summary>
/// A top-level knowledge domain in the sailing atlas. Fifteen pillars
/// cover the entire factual atlas of sailing knowledge: Fundamentals,
/// Boat Anatomy, Seamanship, Navigation, Weather, COLREGS, Safety,
/// Passage-Making, Racing, Boat Systems, History, Iconic Boats,
/// Geography, Culture, Regulations.
///
/// Pillars are a fixed taxonomy — seeded in the initial migration and
/// referenced by a stable <see cref="Slug"/> so content can refer to
/// them symbolically without hard-coding numeric ids.
/// </summary>
public class Pillar
{
    public int Id { get; set; }

    /// <summary>URL-safe stable identifier (e.g., "fundamentals", "colregs").</summary>
    public string Slug { get; set; } = string.Empty;

    /// <summary>Display name (e.g., "Fundamentals of Sailing").</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>One-sentence tagline shown on pillar cards.</summary>
    public string Tagline { get; set; } = string.Empty;

    /// <summary>Full description for the pillar landing page hero.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Lucide icon name (matches the @lucide/svelte import key).</summary>
    public string IconName { get; set; } = string.Empty;

    /// <summary>Tailwind gradient "from" color class (e.g., "from-ocean-500").</summary>
    public string GradientFrom { get; set; } = string.Empty;

    /// <summary>Tailwind gradient "to" color class (e.g., "to-aqua-400").</summary>
    public string GradientTo { get; set; } = string.Empty;

    /// <summary>Display order for pillar lists and the constellation layout seed.</summary>
    public int SortOrder { get; set; }

    /// <summary>IAU three-letter constellation code (e.g., "UMi", "Ori"). Maps this pillar to a real constellation.</summary>
    public string? ConstellationIauCode { get; set; }

    /// <summary>Human-readable constellation name (e.g., "Ursa Minor", "Orion").</summary>
    public string? ConstellationDisplayName { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public virtual ICollection<Topic> Topics { get; set; } = new List<Topic>();
    public virtual ICollection<CodexEntry> CodexEntries { get; set; } = new List<CodexEntry>();
}
