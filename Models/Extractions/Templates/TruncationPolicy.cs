namespace SailNexus.Models.Extractions.Templates;

/// <summary>
/// A reusable content-truncation policy for the extraction pipeline.
///
/// When an LLM prompt's assembled content exceeds its token budget, the Python side
/// applies one of these policies to decide what to keep. Different verticals need
/// different strategies: boat listings want the end (price/specs) preserved; menus
/// want uniform sampling across the page; real estate wants the beginning.
///
/// Referenced by <see cref="ExtractionTemplate"/>. Admins can create custom policies
/// and point any template at them.
///
/// Replaces the hardcoded 80/20 preserve-ending split in the old
/// <c>utils/token_counter.py:155</c> and the <c>preserve_ending=True</c> default
/// in <c>extraction/prompt_builder.py:56</c>.
/// </summary>
public class TruncationPolicy
{
    public int Id { get; set; }

    /// <summary>Display name. "boat_listing_default", "menu_uniform_sample", etc.</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>Human-readable description shown in the admin UI.</summary>
    public string? Description { get; set; }

    /// <summary>
    /// Whether to preserve content from the beginning of the page.
    /// </summary>
    public bool PreserveBeginning { get; set; } = true;

    /// <summary>
    /// Whether to preserve content from the end of the page.
    /// </summary>
    public bool PreserveEnding { get; set; } = true;

    /// <summary>
    /// Fraction of the token budget reserved for the beginning section
    /// when <see cref="PreserveBeginning"/> is true. 0.0–1.0. Defaults to
    /// 0.8 to match the legacy behavior.
    /// </summary>
    public decimal BeginningRatio { get; set; } = 0.8m;

    /// <summary>
    /// Fraction of the token budget reserved for the ending section
    /// when <see cref="PreserveEnding"/> is true. 0.0–1.0. Must sum with
    /// <see cref="BeginningRatio"/> to &lt;=1.0.
    /// </summary>
    public decimal EndingRatio { get; set; } = 0.2m;

    /// <summary>
    /// Extra tokens held in reserve on top of the derived content budget
    /// to absorb tokenizer drift between tiktoken (used for counting) and
    /// the native llama/ollama tokenizers (used by the actual models).
    /// Matches <c>transport.TokenBudget.DEFAULT_SAFETY_MARGIN</c>.
    /// </summary>
    public int SafetyMarginTokens { get; set; } = 256;

    /// <summary>
    /// Marker inserted between preserved sections when truncation occurs.
    /// </summary>
    public string TruncationMarker { get; set; } = "\n\n[Content truncated due to length...]\n\n";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
