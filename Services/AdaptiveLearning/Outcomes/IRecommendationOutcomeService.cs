using SailNexus.Models.Enums;
using SailNexus.Models.SemanticIntelligence;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>
/// Captures baseline measurements when an admin accepts a recommendation
/// or creates a rule from an insight, and resolves them after the
/// measurement window closes.
/// </summary>
public interface IRecommendationOutcomeService
{
    /// <summary>
    /// Take a baseline sample for the given metricKey + scope. Called by
    /// the accept/create-rule controller actions. No-op when
    /// <paramref name="metricKey"/> doesn't match any registered sampler
    /// (a card might choose not to be measured).
    /// </summary>
    Task<AdaptiveLearningRecommendationOutcome?> RecordBaselineAsync(
        string insightId,
        LearningInsightKind kind,
        LearningInsightAction action,
        string? metricKey,
        string? aspNetUserId,
        int? scraperId,
        string? domain,
        int? relatedRuleId,
        int measurementWindowDays = 7,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Find outcomes whose window has closed and the after-value hasn't
    /// been sampled, sample them, compute ImprovementPct, save. Returns
    /// the count measured. Called by the recurring measurement job.
    /// </summary>
    Task<int> MeasurePendingAsync(DateTime nowUtc, CancellationToken cancellationToken = default);
}
