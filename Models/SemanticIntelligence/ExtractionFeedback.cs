using SailNexus.Models.Extractions;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.SemanticIntelligence;

/// <summary>
/// Persists extraction rejection feedback for adaptive learning.
/// This is the core data that trains the system to improve extraction accuracy.
/// </summary>
public class ExtractionFeedback
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The extraction review that generated this feedback
    /// </summary>
    public int ExtractionReviewId { get; set; }

    /// <summary>
    /// The extraction capture this feedback relates to
    /// </summary>
    public int ExtractionCaptureId { get; set; }

    /// <summary>
    /// Optional link to scraper configuration for rule updates
    /// </summary>
    public int? ScraperConfigurationId { get; set; }

    // ========== Feedback Classification ==========

    /// <summary>
    /// Domain where the extraction failed (e.g., "yachtworld.com")
    /// </summary>
    [Required]
    [MaxLength(255)]
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// The source URL that was extracted
    /// </summary>
    [MaxLength(2000)]
    public string? SourceUrl { get; set; }

    /// <summary>
    /// Categorized rejection reason
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string RejectionCategory { get; set; } = string.Empty;

    /// <summary>
    /// Detailed feedback notes from the reviewer
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FeedbackNotes { get; set; }

    // ========== Affected Elements ==========

    /// <summary>
    /// JSON array of field names that were incorrectly extracted
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? AffectedFieldsJson { get; set; }

    /// <summary>
    /// JSON array of failed extraction elements with selectors
    /// Format: [{ "fieldName": "Price", "xpath": "//div[@class='price']", "cssSelector": ".price",
    ///  "extractedValue": "wrong value", "confidence": 0.8 }]
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FailedElementsJson { get; set; }

    /// <summary>
    /// JSON of correct values if provided by reviewer
    /// Format: { "Price": "45000", "Make": "Beneteau" }
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? CorrectValuesJson { get; set; }

    // ========== Quality Metrics ==========

    /// <summary>
    /// Quality score of the failed extraction (0.0-1.0)
    /// </summary>
    public double QualityScore { get; set; }

    /// <summary>
    /// Quality level: EXCELLENT, GOOD, ACCEPTABLE, POOR, FAILED
    /// </summary>
    [MaxLength(20)]
    public string QualityLevel { get; set; } = "UNKNOWN";

    // ========== Learning Status ==========

    /// <summary>
    /// Has this feedback been processed by the learning system?
    /// </summary>
    public bool LearningProcessed { get; set; }

    /// <summary>
    /// When the learning system processed this feedback
    /// </summary>
    public DateTime? LearningProcessedAt { get; set; }

    /// <summary>
    /// ID of the AdaptiveLearningResult created from this feedback
    /// </summary>
    public int? AdaptiveLearningResultId { get; set; }

    /// <summary>
    /// Has this feedback resulted in rule updates?
    /// </summary>
    public bool RulesUpdated { get; set; }

    /// <summary>
    /// When rules were updated based on this feedback
    /// </summary>
    public DateTime? RulesUpdatedAt { get; set; }

    // ========== Pattern Identification ==========

    /// <summary>
    /// Hash of the pattern (domain + category + affected fields) for grouping
    /// </summary>
    [MaxLength(64)]
    public string? PatternHash { get; set; }

    /// <summary>
    /// Number of similar patterns found (updated by batch processing)
    /// </summary>
    public int SimilarPatternCount { get; set; }

    /// <summary>
    /// Confidence that this represents a systematic issue (0.0-1.0)
    /// </summary>
    public double PatternConfidence { get; set; }

    // ========== Timestamps ==========

    /// <summary>
    /// When the original rejection occurred
    /// </summary>
    public DateTime RejectedAt { get; set; }

    /// <summary>
    /// When this feedback record was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// User who provided the feedback
    /// </summary>
    public int? ReviewedByUserId { get; set; }

    // ========== Navigation Properties ==========

    [ForeignKey(nameof(ExtractionReviewId))]
    public virtual ExtractionReview? ExtractionReview { get; set; }

    [ForeignKey(nameof(ExtractionCaptureId))]
    public virtual ExtractionPipelineCapture? ExtractionCapture { get; set; }

    [ForeignKey(nameof(ScraperConfigurationId))]
    public virtual ScraperConfiguration? ScraperConfiguration { get; set; }

    [ForeignKey(nameof(AdaptiveLearningResultId))]
    public virtual AdaptiveLearningResult? AdaptiveLearningResult { get; set; }
}

/// <summary>
/// Represents a learned extraction rule that should be applied or avoided
/// </summary>
public class ExtractionRule
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// Domain this rule applies to
    /// </summary>
    [Required]
    [MaxLength(255)]
    public string Domain { get; set; } = string.Empty;

    /// <summary>
    /// Field name this rule affects
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string FieldName { get; set; } = string.Empty;

    /// <summary>
    /// Type of rule: AVOID_SELECTOR, PREFER_SELECTOR, VALIDATION, TRANSFORMATION
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string RuleType { get; set; } = string.Empty;

    /// <summary>
    /// The selector or pattern this rule applies to
    /// </summary>
    [MaxLength(500)]
    public string? Selector { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? RuleConfigJson { get; set; }

    /// <summary>
    /// Why this rule was created
    /// </summary>
    [MaxLength(500)]
    public string? Reason { get; set; }

    /// <summary>
    /// How confident we are in this rule (0.0-1.0)
    /// </summary>
    public double Confidence { get; set; }

    /// <summary>
    /// Number of feedback samples that support this rule
    /// </summary>
    public int SupportCount { get; set; }

    /// <summary>
    /// Is this rule currently active?
    /// </summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Priority for rule application (higher = applied first)
    /// </summary>
    public int Priority { get; set; }

    /// <summary>
    /// Number of times this rule has been applied
    /// </summary>
    public int ApplicationCount { get; set; }

    /// <summary>
    /// Number of successful applications
    /// </summary>
    public int SuccessCount { get; set; }

    /// <summary>
    /// Success rate of this rule
    /// </summary>
    [NotMapped]
    public double SuccessRate => ApplicationCount > 0 ? (double)SuccessCount / ApplicationCount : 0;

    /// <summary>
    /// When this rule was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this rule was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this rule was last applied
    /// </summary>
    public DateTime? LastAppliedAt { get; set; }

    /// <summary>
    /// When this rule expires (null = never)
    /// </summary>
    public DateTime? ExpiresAt { get; set; }
}
