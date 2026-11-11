using System.ComponentModel.DataAnnotations;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Cross-run learning store for URL template classifications. Each row keys
/// on a normalized URL template (see <c>url_template_normalizer.py</c>) and
/// tracks how the LLM + extraction outcomes have classified URLs that match
/// that template. The Python frontier consults this cache (via Qdrant mirror)
/// on every URL discovery to short-circuit LLM scoring when confidence is high.
///
/// This table is authoritative; the Qdrant collection <c>url_patterns</c> is
/// a derived read-through cache maintained by <c>UrlPatternQdrantSyncJob</c>.
/// </summary>
public class UrlClassificationPattern
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Domain the template belongs to (e.g. "yachtworld.com"). Part of the
    /// template key — two different domains with identical paths are distinct
    /// templates.
    /// </summary>
    [Required]
    [MaxLength(255)]
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// Human-readable template string, e.g.
    /// "yachtworld.com|/yacht/{year-make-model-id}/|[]". Used for admin UI
    /// display and debugging. Not the primary lookup key — see
    /// <see cref="TemplateHash"/>.
    /// </summary>
    [Required]
    [MaxLength(500)]
    public string Template { get; set; } = string.Empty;

    /// <summary>
    /// SHA256 of the template string (first 32 hex chars). This is the stable
    /// primary lookup key used by Qdrant and by Python-side cache reads.
    /// </summary>
    [Required]
    [MaxLength(64)]
    public string TemplateHash { get; set; } = string.Empty;

    /// <summary>
    /// Canonical category string — one of
    /// <see cref="Constants.UrlClassificationDefaults.Category"/> values.
    /// </summary>
    [Required]
    [MaxLength(32)]
    public string Category { get; set; } = Constants.UrlClassificationDefaults.Category.Unknown;

    /// <summary>
    /// Exponentially-weighted mean of observed LLM scores for this template.
    /// Smoothed with <see cref="Constants.UrlClassificationDefaults.ScoreEmaAlpha"/>.
    /// Range 0.0 to 1.0.
    /// </summary>
    public double ScoreEma { get; set; }

    /// <summary>
    /// Wilson lower-bound confidence in the template's category. Climbs as
    /// positive outcomes accumulate. Templates with confidence below the
    /// <c>LlmConfiguration.UrlPatternCacheMinConfidence</c> threshold do not
    /// short-circuit LLM scoring — they still require live evaluation.
    /// </summary>
    public double Confidence { get; set; }

    /// <summary>
    /// Distinct URL observations that matched this template during extraction
    /// or scoring. Drives the minimum-support gating for promotion and
    /// blacklisting.
    /// </summary>
    public int SupportCount { get; set; }

    /// <summary>
    /// Count of observations that resulted in a successful extraction OR a
    /// human-approved extraction review. Used in the auto-promote rule.
    /// </summary>
    public int PositiveOutcomes { get; set; }

    /// <summary>
    /// Count of observations that resulted in zero listings OR a
    /// <c>not_a_listing</c> rejection. Used in the auto-blacklist rule.
    /// </summary>
    public int NegativeOutcomes { get; set; }

    /// <summary>
    /// Hard-deny flag — either set by an admin or learned from a sustained
    /// run of negative outcomes. Blacklisted templates are never fetched by
    /// the frontier regardless of score.
    /// </summary>
    public bool IsBlacklisted { get; set; }

    /// <summary>
    /// Admin-set lock that prevents the auto-update logic from modifying this
    /// row. Used when a human has explicitly set the category for a template
    /// and wants that judgment preserved.
    /// </summary>
    public bool IsUserOverride { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last time a URL matching this template was observed (scored, fetched,
    /// or reviewed). Used as the anchor for staleness calculations.
    /// </summary>
    public DateTime? LastObservedAt { get; set; }

    /// <summary>
    /// Absolute timestamp after which the pattern is considered stale and
    /// re-validated by the LLM tier on next lookup instead of trusted from
    /// cache. Computed as <c>UpdatedAt + UrlPatternStalenessDays</c> at
    /// update time, or set directly by site-structure-change invalidation.
    /// </summary>
    public DateTime? StaleAfter { get; set; }
}
