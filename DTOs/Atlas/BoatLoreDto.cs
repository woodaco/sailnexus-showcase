namespace SailNexus.DTOs.Atlas;

/// <summary>
/// "Prepare to sail this boat" — curriculum shaped to a specific
/// boat's specs. Returned to the Boat Detail Lore tab on the
/// frontend. Each section is a group of codex entries matched by
/// a single anchor type (rig, keel, hull, designer, builder).
/// </summary>
public class BoatLoreDto
{
    public int BoatId { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }

    /// <summary>Flat list of every matched entry (deduped) for simple rendering.</summary>
    public List<CodexEntryCardDto> AllEntries { get; set; } = new();

    /// <summary>
    /// Grouped by anchor kind for the UI. Each group has a label
    /// ("Your Rig: Sloop") and the entries matched from that anchor.
    /// </summary>
    public List<BoatLoreSectionDto> Sections { get; set; } = new();
}

public class BoatLoreSectionDto
{
    public string Kind { get; set; } = string.Empty;        // "rig", "keel", "hull", "designer", "builder"
    public string Label { get; set; } = string.Empty;       // "Your rig: Sloop"
    public string AnchorValue { get; set; } = string.Empty; // "sloop"
    public List<CodexEntryCardDto> Entries { get; set; } = new();
}
