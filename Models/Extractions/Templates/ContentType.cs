namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// An enum-like table of supported content types the extraction pipeline can target.
///
/// Each row represents a distinct "vertical" the scraper can extract structured data from —
/// boat listings, restaurant menus, real estate, etc. Content types are the root grouping
/// that <see cref="PromptTemplate"/>, <see cref="ExtractionTemplate"/>, and
/// <see cref="SiteProfile"/> reference. Adding a new vertical post-refactor is a data-entry
/// task: insert rows under a new ContentType and the Python extraction pipeline picks them
/// up on the next hot reload — no code changes.
///
/// Seeded day-1 with: boat_listing, sailboat_specs, url_ranking. Admins add more as needed.
/// </summary>
public class ContentType
{
    public int Id { get; set; }

    /// <summary>
    /// Machine-readable key used by Python call sites. Stable — do not rename a row.
    /// e.g. "boat_listing", "restaurant_menu", "real_estate".
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable description shown in the admin UI.
    /// </summary>
    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
