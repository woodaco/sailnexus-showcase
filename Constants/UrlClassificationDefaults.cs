namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for URL classification pattern learning and
/// frontier scoring constants. Mirrors the <see cref="LlmDefaults"/> pattern.
///
/// Budget-related defaults (call caps, batch size) live in <see cref="LlmDefaults"/>
/// because they are surfaced through <c>LlmConfiguration</c>; this file covers
/// the math constants that drive the learning/promotion/blacklist logic and
/// are not user-tunable in the admin UI.
/// </summary>
public static class UrlClassificationDefaults
{
    // ── EMA smoothing for score updates ─────────────────────────────────────
    /// <summary>
    /// Exponential moving-average smoothing factor for updating a URL template's
    /// score on each new observation. Higher = more reactive, lower = more stable.
    /// </summary>
    public const double ScoreEmaAlpha = 0.2;

    // ── Auto-promotion to high-confidence category ──────────────────────────
    /// <summary>
    /// Minimum support count (distinct URLs observed under a template) before
    /// auto-promotion kicks in.
    /// </summary>
    public const int AutoPromoteMinSupport = 10;

    /// <summary>
    /// Minimum positive-outcome rate for auto-promotion. At this threshold the
    /// template's category is locked to the majority class and its confidence
    /// is bumped.
    /// </summary>
    public const double AutoPromotePositiveRate = 0.9;

    /// <summary>
    /// Confidence delta applied on each auto-promotion event. Capped at 1.0.
    /// </summary>
    public const double AutoPromoteConfidenceBoost = 0.05;

    // ── Auto-blacklist for consistently-bad templates ───────────────────────
    /// <summary>
    /// Minimum support count before a template can be auto-blacklisted.
    /// Lower than the promotion threshold because blacklisting is cheap to
    /// correct (admin toggle) and expensive to miss (LLM spending on garbage).
    /// </summary>
    public const int AutoBlacklistMinSupport = 5;

    /// <summary>
    /// Minimum negative-outcome rate for auto-blacklist.
    /// </summary>
    public const double AutoBlacklistNegativeRate = 0.8;

    // ── Staleness ──────────────────────────────────────────────────────────
    /// <summary>
    /// Default number of days after which a pattern is considered stale if
    /// the admin has not explicitly set <c>LlmConfiguration.UrlPatternStalenessDays</c>.
    /// Used by <see cref="UrlClassification.UrlPatternLearningService"/>
    /// on each outcome write to set <c>StaleAfter = UpdatedAt + this</c>.
    /// </summary>
    public const int StalenessDaysDefault = 30;

    // ── Categories ──────────────────────────────────────────────────────────
    /// <summary>
    /// Canonical category values used by <c>UrlClassificationPattern.Category</c>
    /// and emitted by the LLM URL ranking JSON schema. Kept as string constants
    /// rather than an enum so they serialize cleanly and match the Python side.
    /// </summary>
    public static class Category
    {
        public const string Unknown = "unknown";
        public const string Detail = "detail";
        public const string Listing = "listing";
        public const string Pagination = "pagination";
        public const string Navigation = "navigation";
        public const string Excluded = "excluded";
    }

    // ── Rule types for UrlExclusionRule ─────────────────────────────────────
    public static class ExclusionRuleType
    {
        public const string Keyword = "keyword";
        public const string PathPattern = "path_pattern";
        public const string Regex = "regex";
    }
}
