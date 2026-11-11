namespace SailNexus.Models.Atlas;

/// <summary>
/// A geo-stamped event in the History Atlas: a place + era that matters
/// to sailing history. Examples: "Plymouth 1620", "Portsmouth 1851
/// (America's Cup birth)", "Nuku Hiva 1595 (Mendaña)", "Whitby 1768
/// (Endeavour departure)", "Woolwich 1845 (HMS Erebus departure)".
///
/// The History Atlas globe renders these as markers filtered by the
/// current era slider position. Clicking one opens a lore drawer with
/// a linked codex entry and optional period artwork.
/// </summary>
public class HistoricalPort
{
    public int Id { get; set; }

    /// <summary>URL-safe slug (e.g., "plymouth-1620", "portsmouth-1851").</summary>
    public string Slug { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public double Latitude { get; set; }
    public double Longitude { get; set; }

    /// <summary>Start year of visibility on the era slider (negative for BC).</summary>
    public int EraStartYear { get; set; }

    /// <summary>End year of visibility (inclusive; same as start for single-year events).</summary>
    public int EraEndYear { get; set; }

    public string Summary { get; set; } = string.Empty;

    /// <summary>Optional FK to the codex entry with the full story.</summary>
    public int? LinkedCodexEntryId { get; set; }

    /// <summary>Optional URL to a public-domain period artwork or photograph.</summary>
    public string? CulturalArtworkUrl { get; set; }
    public string? CulturalArtworkAttribution { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public virtual CodexEntry? LinkedCodexEntry { get; set; }
}
