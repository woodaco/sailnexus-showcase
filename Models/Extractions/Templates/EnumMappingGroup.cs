namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A named group of value-normalization mappings for a single extracted field.
///
/// Replaces the six hardcoded Python dicts in the deleted
/// <c>extraction/field_normalizer.py</c> file:
/// <list type="bullet">
///  <item>HULL_MATERIAL_MAP (~12 entries)</item>
///  <item>CONDITION_MAP (~13 entries)</item>
///  <item>ENGINE_TYPE_MAP (~8 entries)</item>
///  <item>KEEL_TYPE_MAP (~10 entries)</item>
///  <item>RIG_TYPE_MAP (~8 entries)</item>
///  <item>HULL_CONFIG_MAP (~4 entries)</item>
/// </list>
///
/// Each group holds many <see cref="EnumMapping"/> rows, each of which maps
/// a raw string the LLM produced (e.g. "frp", "fibreglass", "GRP") to the
/// canonical value ("Fiberglass").
///
/// <see cref="FieldSchema"/> rows reference groups via FK, so the same
/// normalization table can be shared across multiple extraction templates —
/// both "boat_listing" and "sailboat_specs" can point at the same
/// HullMaterial group without duplication.
/// </summary>
public class EnumMappingGroup
{
    public int Id { get; set; }

    /// <summary>Machine-readable key. Stable. e.g. "hull_material", "rig_type".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Optional description shown in the admin UI explaining the intent of
    /// the group ("Normalizes hull material strings to the canonical list
    /// of 7 values: Fiberglass, Wood, Steel, ...").
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// JSON array of canonical values this group accepts. Exposed to Python
    /// as the validated output set — any LLM output that doesn't match a
    /// mapping and isn't in this list is flagged as a quality issue.
    /// </summary>
    public string CanonicalValuesJson { get; set; } = "[]";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<EnumMapping> Mappings { get; set; } = new List<EnumMapping>();
}
