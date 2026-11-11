using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Append-only event log for the adaptive learning subsystem. One row per
/// learning event (rule lifecycle, optimizer run, extraction feedback,
/// recommendation feedback). The Events admin tab and rejection-insights
/// view query this table. <b>Never used for per-rule perf aggregation</b> —
/// that lives in <see cref="AdaptiveLearningRuleApplication"/>.
/// </summary>
public class AdaptiveLearningResult
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Scraper run that generated this learning result. Nullable so
    /// stream-anchored rule materializations (which don't belong to any
    /// specific run) can still satisfy the FK.
    /// </summary>
    public int? ScraperRunId { get; set; }
    [ForeignKey(nameof(ScraperRunId))]
    public virtual ScraperRun? ScraperRun { get; set; }

    /// <summary>
    /// ID of the scraper configuration that was used
    /// </summary>
    public int ScraperId { get; set; }
    [ForeignKey(nameof(ScraperId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>
    /// Analysis ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string AnalysisId { get; set; } = "";

    /// <summary>
    /// Unique learning event ID from the Python service
    /// </summary>
    [MaxLength(100)]
    public string? LearningEventId { get; set; }

    /// <summary>
    /// Learning value representing the importance/impact of this learning (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(6,4)")]
    public decimal LearningValue { get; set; }

    /// <summary>
    /// Number of new rules created during this learning session
    /// </summary>
    public int NewRulesCreated { get; set; }

    /// <summary>
    /// Number of adaptations applied to the scraping system
    /// </summary>
    public int AdaptationsApplied { get; set; }

    /// <summary>
    /// Performance improvement percentage (-100.0 to 100.0+)
    /// </summary>
    [Column(TypeName = "decimal(6,2)")]
    public decimal PerformanceImprovement { get; set; }

    /// <summary>
    /// Number of patterns discovered during learning
    /// </summary>
    public int PatternsDiscovered { get; set; }

    /// <summary>
    /// Number of model updates made
    /// </summary>
    public int ModelUpdates { get; set; }

    /// <summary>
    /// Learning mode used (hybrid, reinforcement, supervised, etc.)
    /// </summary>
    [MaxLength(50)]
    public string? LearningMode { get; set; }

    public long ProcessingTimeMs { get; set; }

    /// <summary>
    /// Whether the learning was successful
    /// </summary>
    public bool Success { get; set; } = true;

    /// <summary>
    /// Error message if learning failed
    /// </summary>
    [MaxLength(1000)]
    public string? ErrorMessage { get; set; }

    /// <summary>
    /// When this learning result was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When the learned adaptations should expire (if applicable)
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Whether this learning result is currently active/applied
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Name or identifier of the rule that was applied during this learning session
    /// </summary>
    [MaxLength(200)]
    public string? RuleApplied { get; set; }

    /// <summary>
    /// Type of improvement achieved (performance, quality, content_extraction, error_handling, etc.)
    /// </summary>
    [MaxLength(100)]
    public string? ImprovementType { get; set; }

    /// <summary>
    /// Confidence score for this learning result (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,3)")]
    public decimal ConfidenceScore { get; set; } = 0.5m;

    /// <summary>
    /// When this learning result was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Classification of this event. Drives the Events tab filter and lets
    /// the rejection-insights query skip irrelevant rows by index.
    /// </summary>
    public LearningEventCategory EventCategory { get; set; } = LearningEventCategory.Unspecified;

    /// <summary>
    /// Optional FK to the rule this event concerns. Replaces the old
    /// string-match on <see cref="RuleApplied"/> for any query that needs
    /// to walk from event → rule.
    /// </summary>
    public int? RuleId { get; set; }
    [ForeignKey(nameof(RuleId))]
    public virtual AdaptiveLearningRule? Rule { get; set; }

    /// <summary>
    /// Related learning rules created
    /// </summary>
    public virtual ICollection<AdaptiveLearningRule> LearningRules { get; set; } = new List<AdaptiveLearningRule>();
}
