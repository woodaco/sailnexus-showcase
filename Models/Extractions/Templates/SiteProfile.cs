namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// Per-domain extraction overrides that layer on top of an <see cref="ExtractionTemplate"/>.
///
/// Replaces the hardcoded per-site branches in the deleted
/// <c>services/sailboatdata_llm_extractor.py</c> and the scattered site-specific
/// template files under <c>scraper_service/templates/</c>. Now each domain that
/// needs custom behavior gets one row — admin-editable, version-controlled in
/// the database, no code deploy required.
///
/// The most important field is <see cref="PreExtractionHook"/>: a dotted Python
/// callable path that runs BEFORE the LLM extraction. This is the escape hatch
/// for sites that need special preprocessing (e.g. sailboatdata.com, which has
/// a spec table that's easier to read via direct DOM parsing than LLM extraction).
/// All other behavior — prompts, field schemas, enum mappings, cleaning rules,
/// truncation — is DB-driven.
/// </summary>
public class SiteProfile
{
    public int Id { get; set; }

    /// <summary>
    /// Domain name this profile applies to. Must be unique. e.g. "sailboatdata.com",
    /// "yachtworld.com". The Python pipeline matches by exact domain or subdomain
    /// suffix (site.example.com matches example.com).
    /// </summary>
    public string Domain { get; set; } = string.Empty;

    /// <summary>Optional description for admin UI ("The manufacturer spec database").</summary>
    public string? Description { get; set; }

    /// <summary>
    /// FK to the <see cref="ExtractionTemplate"/> this domain uses by default.
    /// The template's prompt, field schemas, and cleaning rules apply unless
    /// overridden below.
    /// </summary>
    public int ExtractionTemplateId { get; set; }
    public virtual ExtractionTemplate? ExtractionTemplate { get; set; }

    /// <summary>
    /// Optional FK to a <see cref="PromptTemplate"/> that overrides the template's
    /// default prompt for this specific domain. Useful when one site needs
    /// special phrasing or a different output schema.
    /// </summary>
    public int? OverridePromptTemplateId { get; set; }
    public virtual PromptTemplate? OverridePromptTemplate { get; set; }

    /// <summary>
    /// Optional JSON array of <see cref="CleaningRule"/> IDs to apply for this
    /// domain in addition to the template's global rules. Use this when a
    /// site has a unique footer, nav, or sidebar structure the global rules miss.
    /// </summary>
    public string? OverrideCleaningRuleIdsJson { get; set; }

    /// <summary>
    /// Optional JSON sparse patch of <c>LlmConfiguration</c> fields to override
    /// globally for extractions of this domain. e.g. sailboatdata.com might
    /// want a longer timeout because its pages are dense. Only the fields set
    /// in this JSON are applied; everything else comes from the global config.
    /// </summary>
    public string? OverrideLlmConfigJson { get; set; }

    /// <summary>
    /// Dotted Python callable path for the pre-extraction hook. When set, the
    /// Python pipeline imports this callable and runs it BEFORE the LLM
    /// extraction, passing the raw HTML and getting back a supplemental dict
    /// that gets merged with the LLM result.
    /// </summary>
    /// <example>
    /// <c>services.site_hooks.sailboatdata.extract_spec_table</c>
    /// </example>
    public string? PreExtractionHook { get; set; }

    /// <summary>
    /// Optional CSS selector for the main content block. When set, the Python
    /// pipeline extracts only the matched subtree before running cleaning
    /// rules and LLM extraction. Replaces the ad-hoc content-area detection
    /// logic in the old prompt_builder.
    /// </summary>
    public string? ContentSelectorOverride { get; set; }

    /// <summary>
    /// Whether this profile is active. Inactive profiles are not served to
    /// Python; the pipeline falls back to the domain-less default behavior.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
