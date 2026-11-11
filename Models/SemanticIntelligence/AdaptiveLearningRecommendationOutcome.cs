using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Tracks whether an accepted recommendation or created-rule insight
/// actually moved the metric it targeted. Written when admin clicks
/// Accept / Create rule (baseline sample), resolved by the
/// <c>AdaptiveLearningOutcomeMeasurementJob</c> after the
/// <see cref="MeasurementWindowDays"/> window closes.
///
/// Powers the <c>RecommendationEffectivenessInsight</c> card ("12 accepted
/// recommendations over the last 30d, 67% measurably improved their target
/// metric") and a future Outcomes view in the admin UI.
/// </summary>
public class AdaptiveLearningRecommendationOutcome
{
    [Key]
    public int Id { get; set; }

    /// <summary>Stable id of the recommendation/insight that was acted on.</summary>
    [Required]
    [MaxLength(200)]
    public string InsightId { get; set; } = string.Empty;

    public LearningInsightKind Kind { get; set; }

    /// <summary>Always Accepted or CreatedRule — Dismissed rows are not measured.</summary>
    public LearningInsightAction Action { get; set; }

    /// <summary>When the admin took the action that created this row.</summary>
    public DateTime AcceptedAt { get; set; } = DateTime.UtcNow;

    /// <summary>AspNet user id of the admin who acted.</summary>
    [MaxLength(450)]
    public string? AspNetUserId { get; set; }

    /// <summary>
    /// Stable key identifying which <c>IMetricSampler</c> to use when
    /// resolving the measurement. Matches the provider's declared
    /// <c>MetricKey</c>. Examples: <c>"avg_performance"</c>,
    /// <c>"deactivation_rate"</c>, <c>"active_rule_count"</c>,
    /// <c>"unlearned_pattern_count"</c>.
    /// </summary>
    [Required]
    [MaxLength(80)]
    public string MetricKey { get; set; } = string.Empty;

    /// <summary>Optional scraper this metric scopes to (e.g. per-scraper rule count).</summary>
    public int? ScraperId { get; set; }
    [ForeignKey(nameof(ScraperId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>Optional domain this metric scopes to (e.g. unlearned-patterns per domain).</summary>
    [MaxLength(255)]
    public string? Domain { get; set; }

    /// <summary>Optional rule this outcome is tied to (e.g. underperforming-rule accept).</summary>
    public int? RelatedRuleId { get; set; }
    [ForeignKey(nameof(RelatedRuleId))]
    public virtual AdaptiveLearningRule? RelatedRule { get; set; }

    /// <summary>Sampled metric value at acceptance time.</summary>
    [Column(TypeName = "decimal(18,4)")]
    public decimal BeforeMetricValue { get; set; }

    /// <summary>Sampled metric value when the measurement window closed. Nullable until measured.</summary>
    [Column(TypeName = "decimal(18,4)")]
    public decimal? AfterMetricValue { get; set; }

    /// <summary>
    /// Computed improvement percentage. Sign follows the sampler's declared
    /// "direction" — positive means the metric moved in the desired direction
    /// (some metrics are "lower is better" e.g. deactivation rate).
    /// Nullable until measured.
    /// </summary>
    [Column(TypeName = "decimal(8,4)")]
    public decimal? ImprovementPct { get; set; }

    public DateTime? MeasuredAt { get; set; }

    /// <summary>
    /// How long after <see cref="AcceptedAt"/> to wait before sampling
    /// <see cref="AfterMetricValue"/>. Default 7 days.
    /// </summary>
    public int MeasurementWindowDays { get; set; } = 7;
}
