using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.UrlClassification;

/// <summary>
/// Service that owns the URL pattern learning feedback loop.
///
/// Reads from <see cref="IUrlClassificationPatternRepository"/> and writes
/// exponentially-weighted moving-average scores, Wilson lower-bound
/// confidences, and auto-promote / auto-blacklist decisions. Called by
/// both the Python-scraper callback controller (mid-run outcomes) and the
/// extraction-review feedback loop (human approve / reject in Phase 6).
/// </summary>
public interface IUrlPatternLearningService
{
    Task<UrlClassificationPattern> RecordPositiveOutcomeAsync(
        string url,
        string source,
        string? category = null);

    /// <summary>
    /// Record a negative outcome for the URL's template. The category should
    /// usually be "excluded" (for <c>not_a_listing</c> rejections) but the
    /// caller may override it to preserve the previous classification.
    /// </summary>
    Task<UrlClassificationPattern> RecordNegativeOutcomeAsync(
        string url,
        string source,
        string? category = null);

    Task<UrlClassificationPattern> RecordOutcomeAsync(
        string url,
        string category,
        double score,
        bool success,
        string source,
        string? precomputedTemplateHash = null,
        string? precomputedDomain = null,
        string? precomputedTemplate = null);
}
