namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// The top-level grouping that wires a <see cref="PromptTemplate"/>, a set of
/// <see cref="FieldSchema"/> rows, a <see cref="TruncationPolicy"/>, and a
/// set of <see cref="CleaningRule"/> rows into one reusable extraction recipe.
///
/// Replaces the two hardcoded Python extractor classes — the 1558-line
/// <c>extraction/llm_processor.py</c> (general boat listings) and the 789-line
/// <c>services/sailboatdata_llm_extractor.py</c> (sailboatdata.com specs) —
/// with database rows. Both boat paths become rows: "boat_listing" and
/// "sailboat_specs". Adding a restaurant menu extractor is a row insert,
/// not a code file.
///
/// The Python <c>extraction_pipeline/pipeline.py</c> module looks up an
/// ExtractionTemplate by key, loads its referenced prompt, field schemas,
/// cleaning rules, and truncation policy, and runs a single extraction.
/// </summary>
public class ExtractionTemplate
{
    public int Id { get; set; }

    /// <summary>
    /// Machine-readable key used by Python call sites. Stable — do not rename
    /// a row. e.g. "boat_listing", "sailboat_specs", "restaurant_menu".
    /// </summary>
    public string Key { get; set; } = string.Empty;

    /// <summary>Human-readable display name shown in the admin UI.</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Optional description of the vertical and use case.</summary>
    public string? Description { get; set; }

    /// <summary>FK to the <see cref="ContentType"/> this template targets.</summary>
    public int ContentTypeId { get; set; }
    public virtual ContentType? ContentType { get; set; }

    /// <summary>
    /// FK to the <see cref="PromptTemplate"/> this extraction renders at request time.
    /// Uses <see cref="Microsoft.EntityFrameworkCore.DeleteBehavior.Restrict"/> so
    /// deleting a prompt that's still referenced fails loudly instead of cascading.
    /// </summary>
    public int PromptTemplateId { get; set; }
    public virtual PromptTemplate? PromptTemplate { get; set; }

    /// <summary>
    /// FK to the <see cref="TruncationPolicy"/> this extraction uses when content
    /// exceeds the token budget. <see cref="Microsoft.EntityFrameworkCore.DeleteBehavior.Restrict"/>.
    /// </summary>
    public int TruncationPolicyId { get; set; }
    public virtual TruncationPolicy? TruncationPolicy { get; set; }

    /// <summary>
    /// JSON object of quality-scorer weights specific to this template.
    /// e.g. <c>{"completeness": 0.5, "density": 0.3, "spam_penalty": 0.2}</c>.
    /// Python's quality_scorer reads this instead of the old hardcoded weights
    /// in <c>semantic/semantic_classifier.py</c>.
    /// </summary>
    public string? QualityWeightsJson { get; set; }

    /// <summary>
    /// Optional JSON object of per-content-type quality thresholds that override
    /// the global <c>QualityThresholdsConfiguration</c> for this template only.
    /// When null, the global thresholds apply.
    /// </summary>
    public string? QualityThresholdsJson { get; set; }

    /// <summary>
    /// Whether this template is active and served to the Python bootstrap
    /// endpoint. Inactive templates remain in the database for reference
    /// but are not used for live extractions.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<FieldSchema> FieldSchemas { get; set; } = new List<FieldSchema>();
    public virtual ICollection<CleaningRule> CleaningRules { get; set; } = new List<CleaningRule>();
}
