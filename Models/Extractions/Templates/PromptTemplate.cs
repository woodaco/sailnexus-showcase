namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A reusable LLM prompt template for structured data extraction.
///
/// Before Phase 2 these lived as hardcoded string constants in the Python
/// <c>extraction/prompt_builder.py</c> file (80 lines for boat listings,
/// 47 lines for sailboatdata specs, 80 lines for URL ranking). Now they
/// live in the database and are editable via the admin UI. Adding a new
/// vertical is a data-entry task — write a new template, link it to a new
/// <see cref="ExtractionTemplate"/>, and the Python pipeline picks it up
/// on the next hot reload.
///
/// Templates use Jinja2-style placeholders:
/// <list type="bullet">
///  <item><c>{{content}}</c> — the cleaned page content after truncation</item>
///  <item><c>{{field_list}}</c> — auto-built from <see cref="FieldSchema"/> rows on the linked ExtractionTemplate</item>
///  <item><c>{{schema_text}}</c> — the JSON output format block</item>
///  <item><c>{{learned_rules}}</c> — structured <see cref="LearnedRule"/>s for the current domain</item>
///  <item><c>{{url}}</c> — the current page URL for context</item>
/// </list>
///
/// The <see cref="MeasuredOverheadTokens"/> field is populated by Python at
/// template-load time — it renders the template with empty content and counts
/// the tokens. The <see cref="transport.TokenBudget"/> uses this to compute
/// the derived content budget correctly, replacing the magic
/// <c>PROMPT_TEMPLATE_OVERHEAD = 2000</c> constant that used to live in
/// <c>extraction/prompt_builder.py:28</c>.
/// </summary>
public class PromptTemplate
{
    public int Id { get; set; }

    /// <summary>Human-readable name. Admin-editable. e.g. "boat_listing_v1".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Optional description shown in the admin UI.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// FK to <see cref="ContentType"/>. Every template belongs to exactly one
    /// content type so the admin UI can filter and the scraping orchestrator
    /// can look up "the active template for boat_listing".
    /// </summary>
    public int ContentTypeId { get; set; }
    public virtual ContentType? ContentType { get; set; }

    /// <summary>
    /// The system prompt sent as role=system to the LLM. Usually short — sets
    /// the persona ("You are a data extraction assistant...").
    /// </summary>
    public string SystemPrompt { get; set; } = string.Empty;

    /// <summary>
    /// The Jinja2-templated user prompt. Contains placeholders like
    /// <c>{{content}}</c>, <c>{{field_list}}</c>, <c>{{learned_rules}}</c>.
    /// This is the big one — the 80-line boat-listing prompt lives here.
    /// </summary>
    public string UserPromptTemplate { get; set; } = string.Empty;

    /// <summary>
    /// Optional JSON schema block rendered via the <c>{{schema_text}}</c>
    /// placeholder. When null, the extraction pipeline synthesizes the schema
    /// from the <see cref="ExtractionTemplate"/>'s <see cref="FieldSchema"/> rows.
    /// </summary>
    public string? SchemaText { get; set; }

    /// <summary>
    /// Prompt overhead in tokens — measured by the Python <see cref="transport.TokenBudget"/>
    /// at template load by rendering the template with empty content and counting tokens.
    /// Used to derive the content budget as
    /// <c>context_window - num_predict - measured_overhead - safety_margin</c>.
    /// Zero means "not measured yet" — Python will populate it on first use.
    /// </summary>
    public int MeasuredOverheadTokens { get; set; }

    /// <summary>
    /// Whether this template is active. Inactive templates are not served to Python
    /// via the bootstrap endpoint. Use this instead of deleting rows so referenced
    /// historical data stays valid.
    /// </summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
