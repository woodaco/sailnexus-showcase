namespace SailNexus.DTOs.Atlas;

/// <summary>
/// Public shape of a knowledge pillar (Fundamentals, Seamanship,
/// Navigation, etc.). Includes the rolled-up counts needed by the
/// pillar-card grid on the atlas landing page.
/// </summary>
public class PillarDto
{
    public int Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconName { get; set; } = string.Empty;
    public string GradientFrom { get; set; } = string.Empty;
    public string GradientTo { get; set; } = string.Empty;
    public int SortOrder { get; set; }

    /// <summary>Total published codex entries in this pillar.</summary>
    public int EntryCount { get; set; }

    /// <summary>Total topics in this pillar.</summary>
    public int TopicCount { get; set; }

    /// <summary>Entries the current user has read (0 if unauthenticated).</summary>
    public int EntriesReadByUser { get; set; }

    /// <summary>Entries the current user has mastered (0 if unauthenticated).</summary>
    public int EntriesMasteredByUser { get; set; }

    /// <summary>IAU three-letter constellation code (e.g., "UMi", "Ori").</summary>
    public string? ConstellationIauCode { get; set; }

    /// <summary>Human-readable constellation name (e.g., "Ursa Minor", "Orion").</summary>
    public string? ConstellationDisplayName { get; set; }
}
