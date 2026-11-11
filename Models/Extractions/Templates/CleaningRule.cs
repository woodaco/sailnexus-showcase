namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A single content-cleaning rule applied before content is fed to the LLM.
///
/// Replaces the five hardcoded regex patterns in the deleted
/// <c>extraction/prompt_builder.py:66-128</c> that stripped footers, nav
/// menus, copyright text, and link farms from scraped pages. Those patterns
/// lived in <c>clean_content_for_extraction()</c> and were applied to every
/// extraction request regardless of the target site.
///
/// Now cleaning rules are DB-driven and per-template (or global). The Python
/// <c>extraction_pipeline/content_cleaner.py</c> module loads all rules linked
/// to the active template, sorts by <see cref="Priority"/>, and applies each
/// in turn. Admins can add per-site rules via <see cref="SiteProfile"/>
/// overrides when the generic rules don't match a particular domain's layout.
/// </summary>
public class CleaningRule
{
    public int Id { get; set; }

    /// <summary>Human-readable name. e.g. "strip_footer_tag", "remove_copyright_line".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description shown in the admin UI.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// The pattern to match. Interpretation depends on <see cref="PatternType"/>:
    /// regex (default), CSS selector, or literal text.
    /// </summary>
    public string Pattern { get; set; } = string.Empty;

    /// <summary>
    /// One of: "regex", "css_selector", "text". Controls how Python interprets
    /// <see cref="Pattern"/>. Regex is the most common; CSS selectors are used
    /// when the Python side has a parsed DOM to work with.
    /// </summary>
    public string PatternType { get; set; } = "regex";

    /// <summary>
    /// One of: "remove" (delete the match), "replace" (swap with <see cref="ReplacementText"/>).
    /// </summary>
    public string Action { get; set; } = "remove";

    /// <summary>
    /// Text to substitute when <see cref="Action"/> is "replace". Ignored for "remove".
    /// </summary>
    public string? ReplacementText { get; set; }

    /// <summary>
    /// Lower = applied first. Defaults to 100 so admins have room to insert
    /// rules before the seeded defaults.
    /// </summary>
    public int Priority { get; set; } = 100;

    /// <summary>
    /// Optional FK to the <see cref="ExtractionTemplate"/> this rule belongs to.
    /// NULL = global rule applied to all templates. Per-template rules run
    /// before global rules.
    /// </summary>
    public int? ExtractionTemplateId { get; set; }
    public virtual ExtractionTemplate? ExtractionTemplate { get; set; }

    /// <summary>
    /// Whether the rule is active. Inactive rules are skipped during cleaning
    /// but remain in the database for reference.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
