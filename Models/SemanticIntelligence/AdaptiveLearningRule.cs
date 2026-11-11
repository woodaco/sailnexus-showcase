using SailNexus.Models.Enums;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Represents a learning rule created by the adaptive learning system
/// </summary>
public class AdaptiveLearningRule
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Reference to the adaptive learning result that created this rule
    /// </summary>
    public int AdaptiveLearningResultId { get; set; }
    [ForeignKey(nameof(AdaptiveLearningResultId))]
    public virtual AdaptiveLearningResult? AdaptiveLearningResult { get; set; }

    /// <summary>
    /// Rule identifier from the Python service
    /// </summary>
    [MaxLength(100)]
    public string RuleId { get; set; } = "";

    [MaxLength(200)]
    public string RuleName { get; set; } = "";

    /// <summary>
    /// Description of what this rule does
    /// </summary>
    [MaxLength(1000)]
    public string? RuleDescription { get; set; }

    /// <summary>
    /// Type of rule (extraction, navigation, quality, etc.)
    /// </summary>
    [MaxLength(50)]
    public string RuleType { get; set; } = "";

    /// <summary>
    /// Category of the rule (scraping, processing, validation, etc.)
    /// </summary>
    [MaxLength(50)]
    public string? RuleCategory { get; set; }

    /// <summary>
    /// Rule conditions as JSON (when to apply the rule)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ConditionsJson { get; set; }

    /// <summary>
    /// Rule actions as JSON (what to do when conditions are met)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ActionsJson { get; set; }

    /// <summary>
    /// Priority of this rule (higher number = higher priority)
    /// </summary>
    public int Priority { get; set; } = 0;

    /// <summary>
    /// Confidence score in this rule (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ConfidenceScore { get; set; }

    /// <summary>
    /// Impact score of applying this rule (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal ImpactScore { get; set; }

    /// <summary>
    /// Number of times this rule has been applied
    /// </summary>
    public int ApplicationCount { get; set; } = 0;

    /// <summary>
    /// Number of times this rule was successful
    /// </summary>
    public int SuccessCount { get; set; } = 0;

    /// <summary>
    /// Success rate as a percentage (0.0 - 100.0)
    /// </summary>
    [Column(TypeName = "decimal(5,2)")]
    public decimal? SuccessRate
    {
        get => ApplicationCount > 0 ? (decimal)SuccessCount / ApplicationCount * 100 : null;
    }

    /// <summary>
    /// Whether this rule is currently active
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// When this rule was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this rule was last applied
    /// </summary>
    public DateTime? LastAppliedAt { get; set; }

    /// <summary>
    /// When this rule expires (if applicable)
    /// </summary>
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Additional rule metadata as JSON
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? MetadataJson { get; set; }

    /// <summary>
    /// Performance score of this rule based on effectiveness (0.0 - 1.0)
    /// </summary>
    [Column(TypeName = "decimal(5,4)")]
    public decimal PerformanceScore { get; set; } = 0.5m;

    /// <summary>
    /// Reference to the scraper configuration that this rule applies to
    /// </summary>
    public int ScraperId { get; set; }
    [ForeignKey(nameof(ScraperId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    /// <summary>
    /// Domain the rule applies to (e.g. "yachtworld.com"). Nullable when
    /// the rule applies to every domain a scraper visits.
    /// </summary>
    [MaxLength(255)]
    public string? Domain { get; set; }

    /// <summary>
    /// Extraction field the rule targets (e.g. "price", "length_ft").
    /// Nullable when the rule operates above the field level (e.g.
    /// navigation rules).
    /// </summary>
    [MaxLength(100)]
    public string? FieldName { get; set; }

    /// <summary>
    /// Monotonically-incremented version number for this rule's
    /// (ConditionsJson, ActionsJson) tuple. Bumped on every accepted
    /// edit; lets the application path diff against the prior version.
    /// </summary>
    public int RuleVersion { get; set; } = 1;

    /// <summary>
    /// When this rule was deactivated (null while active). Set by the
    /// optimizer or by an admin via the rule-detail page.
    /// </summary>
    public DateTime? DeactivatedAt { get; set; }

    /// <summary>
    /// Free-text reason captured at deactivation time. Required when
    /// <see cref="DeactivatedAt"/> is set.
    /// </summary>
    [MaxLength(500)]
    public string? DeactivationReason { get; set; }

    /// <summary>
    /// Why this rule was deactivated. Required whenever
    /// <see cref="DeactivatedAt"/> is set. Drives the deactivated-banner
    /// label on the rule-detail page and feeds the optimizer's orphan
    /// sweep heuristics.
    /// </summary>
    public LearningRuleDeactivationCategory? DeactivationCategory { get; set; }

    /// <summary>
    /// When this rule was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Per-application history rows. Drives real per-rule analytics
    /// (success rate, time-series, domain breakdown) and replaces the
    /// previous JSON-blob ApplicationHistory column.
    /// </summary>
    public virtual ICollection<AdaptiveLearningRuleApplication> Applications { get; set; }
        = new List<AdaptiveLearningRuleApplication>();
}
