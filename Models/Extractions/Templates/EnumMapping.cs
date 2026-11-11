namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A single raw-value → canonical-value mapping inside an <see cref="EnumMappingGroup"/>.
///
/// Example rows inside the "hull_material" group:
/// <list type="bullet">
///  <item>("frp", "Fiberglass")</item>
///  <item>("fibreglass", "Fiberglass")</item>
///  <item>("GRP", "Fiberglass")</item>
///  <item>("aluminum", "Aluminum")</item>
///  <item>("aluminium", "Aluminum")</item>
/// </list>
///
/// The Python <c>extraction_pipeline/json_validator.py</c> module normalizes
/// every field value the LLM returned against the relevant group before
/// writing the result. Raw lookup is case-insensitive and exact-match — no
/// fuzzy matching, no substring. Admins add new mappings via the admin UI
/// when they see LLM output that isn't normalizing correctly.
/// </summary>
public class EnumMapping
{
    public int Id { get; set; }

    /// <summary>FK to the group this mapping belongs to.</summary>
    public int GroupId { get; set; }
    public virtual EnumMappingGroup? Group { get; set; }

    /// <summary>
    /// The raw value as it might appear in LLM output. Case is preserved
    /// for admin UI display but matching is case-insensitive.
    /// </summary>
    public string RawValue { get; set; } = string.Empty;

    /// <summary>
    /// The canonical value this row maps to. Must be present in the group's
    /// <see cref="EnumMappingGroup.CanonicalValuesJson"/> array.
    /// </summary>
    public string CanonicalValue { get; set; } = string.Empty;

    /// <summary>
    /// Confidence score for the mapping, 0.0 – 1.0. Defaults to 1.0 for
    /// exact aliases; admins can lower it for ambiguous mappings so Python
    /// can flag borderline cases in the quality scorer.
    /// </summary>
    public decimal Confidence { get; set; } = 1.0m;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
