using System.ComponentModel.DataAnnotations;

namespace SailNexus.DTOs.Configuration;

public class AdaptiveLearningConfigurationDto
{
    /// <summary>
    /// Strategy for how aggressively the system adapts
    /// </summary>
    [Required]
    [RegularExpression("^(conservative|balanced|aggressive)$", ErrorMessage = "Must be conservative, balanced, or aggressive")]
    public string AdaptationStrategy { get; set; } = "balanced";

    /// <summary>
    /// Learning rate for rule weight adjustments (0.01 - 1.0)
    /// </summary>
    [Range(0.01, 1.0)]
    public decimal LearningRate { get; set; } = 0.1m;

    /// <summary>
    /// Minimum confidence threshold for rule activation (0.0 - 1.0)
    /// </summary>
    [Range(0.0, 1.0)]
    public decimal ConfidenceThreshold { get; set; } = 0.7m;

    /// <summary>
    /// Maximum number of active rules per scraper
    /// </summary>
    [Range(1, 200)]
    public int MaxRulesPerScraper { get; set; } = 50;

    /// <summary>
    /// How often optimization runs
    /// </summary>
    [Required]
    [RegularExpression("^(daily|weekly|monthly)$", ErrorMessage = "Must be daily, weekly, or monthly")]
    public string OptimizationFrequency { get; set; } = "weekly";

    /// <summary>
    /// Minimum performance threshold before rules are deactivated (0.0 - 1.0)
    /// </summary>
    [Range(0.0, 1.0)]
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

    /// <summary>TTL (minutes) for Python's rule cache.</summary>
    [Range(1, 240)]
    public int RuleCacheTtlMinutes { get; set; } = 15;

    /// <summary>Aggregation window (days) for optimizer recomputation.</summary>
    [Range(1, 365)]
    public int OptimizerWindowDays { get; set; } = 14;

    /// <summary>Days after scraper deletion to archive orphan rules.</summary>
    [Range(1, 3650)]
    public int OrphanRuleArchiveDays { get; set; } = 90;

    /// <summary>How long (days) a recommendation/insight dismissal stays in effect.</summary>
    [Range(1, 365)]
    public int DismissalTtlDays { get; set; } = 30;

    /// <summary>
    /// W11-1: Minimum application count required before a rule can be
    /// deactivated for poor performance. Prevents the optimizer from killing
    /// brand-new rules whose success rate is noisy. Default 5.
    /// </summary>
    [Range(1, 1000)]
    public int MinApplicationsBeforeDeactivation { get; set; } = 5;

    /// <summary>
    /// When this configuration was last updated
    /// </summary>
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Who last updated this configuration
    /// </summary>
    public string? UpdatedBy { get; set; }
}
