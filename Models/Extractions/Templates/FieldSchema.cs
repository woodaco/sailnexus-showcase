namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A single field definition inside an <see cref="ExtractionTemplate"/>.
///
/// Replaces the hardcoded Python field lists:
/// <list type="bullet">
///  <item><c>extraction/prompt_builder.py:238-268</c> (~40 boat fields inline in the prompt text)</item>
///  <item><c>extraction/json_repair.py:60-66</c> (BOAT_LISTING_FIELDS regex-fallback list)</item>
///  <item><c>schemas/boat_extraction_schema.py</c> (200+ line Pydantic model)</item>
/// </list>
///
/// Each row is one field the LLM should return. The Python extraction pipeline
/// uses this list to:
/// <list type="number">
///  <item>Render the field_list into the prompt template</item>
///  <item>Validate the LLM output has the required fields</item>
///  <item>Coerce values via the linked <see cref="EnumMappingGroup"/></item>
///  <item>Enforce min/max bounds</item>
///  <item>Provide the field-name list to the json_repair regex fallback</item>
/// </list>
///
/// Adding a field to an existing template is a one-row insert. No code changes.
/// </summary>
public class FieldSchema
{
    public int Id { get; set; }

    /// <summary>
    /// FK to the owning <see cref="ExtractionTemplate"/>. Cascade delete — if
    /// the template goes, its field schemas go with it.
    /// </summary>
    public int ExtractionTemplateId { get; set; }
    public virtual ExtractionTemplate? ExtractionTemplate { get; set; }

    /// <summary>The field name in the JSON output. e.g. "length_overall", "price".</summary>
    public string FieldName { get; set; } = string.Empty;

    /// <summary>
    /// Data type: "string", "integer", "float", "boolean", "array&lt;string&gt;", "date".
    /// Python's json_validator uses this to coerce and validate LLM output.
    /// </summary>
    public string DataType { get; set; } = "string";

    /// <summary>
    /// Whether a missing or null value is an extraction failure. Quality
    /// scoring treats required-field nulls more harshly than optional nulls.
    /// </summary>
    public bool Required { get; set; }

    /// <summary>
    /// Human-readable description rendered into the prompt so the LLM knows
    /// what to extract. e.g. "The boat's length overall in feet".
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Optional lower bound for numeric fields. Rejected if LLM returns a value below this.
    /// </summary>
    public double? MinValue { get; set; }

    /// <summary>
    /// Optional upper bound for numeric fields. Rejected if LLM returns a value above this.
    /// </summary>
    public double? MaxValue { get; set; }

    /// <summary>
    /// Optional FK to an <see cref="EnumMappingGroup"/>. When set, the Python
    /// json_validator normalizes any raw LLM value via the group's mappings
    /// and rejects values that don't match a canonical entry.
    /// </summary>
    public int? EnumMappingGroupId { get; set; }
    public virtual EnumMappingGroup? EnumMappingGroup { get; set; }

    /// <summary>
    /// JSON array of alternative field names the LLM might use. e.g. for
    /// "length_overall", the aliases might include ["loa", "length", "overall_length"].
    /// The json_validator attempts each alias if the canonical field is missing.
    /// </summary>
    public string? AliasesJson { get; set; }

    /// <summary>
    /// Display order in the prompt template's field_list. Lower values appear first.
    /// </summary>
    public int DisplayOrder { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
