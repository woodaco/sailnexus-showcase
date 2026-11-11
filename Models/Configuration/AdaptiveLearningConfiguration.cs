using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Configuration;

/// <summary>
/// System-wide configuration for the Adaptive Learning system
/// </summary>
public class AdaptiveLearningConfiguration
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Strategy for how aggressively the system adapts
    /// Values: conservative, balanced, aggressive
    /// </summary>
    [MaxLength(50)]
    public string AdaptationStrategy { get; set; } = "balanced";

    /// <summary>
    /// Learning rate for rule weight adjustments (0.01 - 1.0)
    /// Higher values = faster learning but more volatile
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal LearningRate { get; set; } = 0.1m;

    /// <summary>
    /// Minimum confidence threshold for rule activation (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceThreshold { get; set; } = 0.7m;

    /// <summary>
    /// Maximum number of active rules per scraper
    /// </summary>
    public int MaxRulesPerScraper { get; set; } = 50;

    /// <summary>
    /// How often optimization runs
    /// Values: daily, weekly, monthly
    /// </summary>
    [MaxLength(20)]
    public string OptimizationFrequency { get; set; } = "weekly";

    /// <summary>
    /// Minimum performance threshold before rules are deactivated (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal PerformanceThreshold { get; set; } = 0.6m;

    /// <summary>
    /// Whether automatic optimization is enabled
    /// </summary>
    public bool AutoOptimization { get; set; } = true;

    /// <summary>
    /// Whether to incorporate user feedback into learning
    /// </summary>
    public bool FeedbackIncorporation { get; set; } = true;

    /// <summary>
    /// Whether experimental features are enabled
    /// </summary>
    public bool ExperimentalFeatures { get; set; } = false;

    /// <summary>
    /// JSON-encoded weights for FeedbackLearningJob.CalculateEffectivenessScore.
    /// Shape: {"relevance": 0.3, "viewed": 0.1, "clicked": 0.2, "liked": 0.2,
    /// "feedback": 0.2, "position_penalty": 0.05, "engagement_bonus": 0.05}.
    /// Nullable — null means use built-in defaults (kept once-only inside
    /// the score calculator so we never silently use stale code defaults
    /// after config changes).
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? EffectivenessWeightsJson { get; set; }

    /// <summary>
    /// TTL (in minutes) for Python's in-memory rule cache. Python's
    /// <c>LearnedRulesService</c> polls this value on hydrate and uses it as
    /// the fallback when its stream-based invalidator hasn't fired. Default
    /// 15 — short enough that admin actions land quickly even if the stream
    /// consumer misses an event, long enough not to thrash on long runs.
    /// </summary>
    public int RuleCacheTtlMinutes { get; set; } = 15;

    /// <summary>
    /// Aggregation window (in days) the optimizer uses when recomputing per-rule
    /// success rates. Application rows older than this are ignored — drift in
    /// extraction quality should reflect <i>recent</i> behavior, not lifetime
    /// averages. Default 14.
    /// </summary>
    public int OptimizerWindowDays { get; set; } = 14;

    /// <summary>
    /// Rules whose owning scraper was deleted N days ago get hard-archived by
    /// the optimizer's orphan sweep (deactivated with
    /// <see cref="Enums.LearningRuleDeactivationCategory.OrphanedScraper"/>).
    /// Default 90.
    /// </summary>
    public int OrphanRuleArchiveDays { get; set; } = 90;

    /// <summary>
    /// How long (in days) a recommendation/insight dismissal stays in
    /// effect before the underlying signal can re-surface. Operators tune
    /// this if they want dismissals to last shorter (more nagging) or
    /// longer (quieter board). <c>Accepted</c> and <c>CreatedRule</c>
    /// actions ignore this — they're permanent. Default 30.
    /// </summary>
    public int DismissalTtlDays { get; set; } = 30;

    /// <summary>
    /// W11-1: Minimum number of applications a rule must accumulate within the
    /// optimizer window before it can be deactivated for poor performance.
    /// Brand-new rules with very few samples have noisy success rates; this
    /// floor prevents the optimizer from killing a rule before it's had a fair
    /// chance to demonstrate value. Promoted from the hardcoded
    /// <c>total &gt;= 5</c> guard in <c>AdaptiveLearningOptimizer</c>. Default 5.
    /// </summary>
    public int MinApplicationsBeforeDeactivation { get; set; } = 5;

    /// <summary>
    /// When this configuration was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this configuration was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Who last updated this configuration
    /// </summary>
    [MaxLength(100)]
    public string? UpdatedBy { get; set; }
}
