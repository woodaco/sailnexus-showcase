namespace SailNexus.Models.Enums;

/// <summary>
/// Classification for rows in the <c>AdaptiveLearningResults</c> event log.
/// Drives the Events admin tab filters and lets perf queries skip
/// non-rule-lifecycle rows by index.
/// </summary>
public enum LearningEventCategory
{
    /// <summary>Default when a writer didn't specify a category.</summary>
    Unspecified = 0,

    /// <summary>Rule created, updated, deactivated, or archived.</summary>
    RuleLifecycle = 1,

    /// <summary>Optimizer run boundary or per-rule recompute summary.</summary>
    Optimization = 2,

    /// <summary>Rejection or moderator feedback from the extraction pipeline.</summary>
    ExtractionFeedback = 3,

    /// <summary>Recommendation-side feedback (clicks, dismissals, ratings).</summary>
    Recommendation = 4,
}
