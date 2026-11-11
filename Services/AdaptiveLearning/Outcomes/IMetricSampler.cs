using SailNexus.Data;

namespace SailNexus.Services.AdaptiveLearning.Outcomes;

/// <summary>
/// Knows how to sample a single named metric. Each <c>IRecommendationProvider</c>
/// declares the metric its card targets via
/// <c>LearningRecommendationCardDto.MetricKey</c>. On Accept / CreateRule
/// the matching sampler captures a baseline value;
/// <c>AdaptiveLearningOutcomeMeasurementJob</c> resamples after the
/// measurement window closes and compares.
/// </summary>
public interface IMetricSampler
{
    /// <summary>Stable key matching <c>LearningRecommendationCardDto.MetricKey</c>.</summary>
    string MetricKey { get; }

    /// <summary>
    /// Whether a higher number is "better". Drives the sign of
    /// <c>ImprovementPct</c> on the outcome row.
    /// </summary>
    bool HigherIsBetter { get; }

    /// <summary>
    /// Returns the current value of the metric, optionally scoped to the
    /// given scraper / domain (provider may pass null for system-wide).
    /// </summary>
    Task<decimal> SampleAsync(
        SailboatNexusContext db,
        int? scraperId,
        string? domain,
        CancellationToken cancellationToken);
}
