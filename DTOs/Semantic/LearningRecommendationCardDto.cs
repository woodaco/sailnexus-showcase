using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Semantic;

/// <summary>
/// Wire shape for a single recommendation card in the admin
/// <c>Adaptive learning › Recommendations</c> tab. Field set + casing
/// mirrors the frontend <c>LearningRecommendation</c> TS interface exactly
/// (camelCase comes from the global System.Text.Json policy).
///
/// <para>
/// <see cref="Id"/> is the stable, deterministic provider-emitted id
/// (e.g. <c>"rec:underperforming-rule:5:42"</c>). The
/// <see cref="MetricKey"/> ties the recommendation to its
/// <c>IMetricSampler</c> so accept-time can snapshot a baseline value
/// for later effectiveness measurement.
/// </para>
/// </summary>
public sealed class LearningRecommendationCardDto
{
    public required string Id { get; init; }
    /// <summary>One of: rule_optimization, parameter_tuning, data_collection, strategy_change.</summary>
    public required string Type { get; init; }
    public required string Title { get; init; }
    public required string Description { get; init; }
    /// <summary>One of: low, medium, high, critical.</summary>
    public required string Priority { get; init; }
    public decimal Confidence { get; init; }
    public decimal ExpectedImprovement { get; init; }
    /// <summary>One of: low, medium, high.</summary>
    public required string Effort { get; init; }
    public required string Timeline { get; init; }
    public List<string> Steps { get; init; } = new();
    public List<string> Metrics { get; init; } = new();
    public List<int> RuleIds { get; init; } = new();
    public List<int> ScraperIds { get; init; } = new();
    public DateTime GeneratedAt { get; init; } = DateTime.UtcNow;

    /// <summary>
    /// Outcome-measurement hook. Tells <c>IMetricSampler</c> which metric
    /// to snapshot at Accept-time so the measurement job can resolve the
    /// "did this work?" question later. NOT rendered by the frontend —
    /// the field is data-only.
    /// </summary>
    [JsonPropertyName("metricKey")]
    public string? MetricKey { get; init; }
}
