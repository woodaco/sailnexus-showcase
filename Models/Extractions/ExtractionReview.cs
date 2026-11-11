using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Extractions;

/// <summary>
/// Tracks the moderation review status of an extraction capture.
/// Enables human approval workflow before scraped data becomes a listing.
/// </summary>
public class ExtractionReview
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The extraction capture being reviewed
    /// </summary>
    public int ExtractionCaptureId { get; set; }

    /// <summary>
    /// The boat listing created after approval (null until approved)
    /// </summary>
    public int? BoatListingId { get; set; }

    // ========== Review Status ==========

    /// <summary>
    /// Current review status
    /// </summary>
    public ReviewStatus Status { get; set; } = ReviewStatus.Pending;

    /// <summary>
    /// When the review was completed
    /// </summary>
    public DateTime? ReviewedAt { get; set; }

    /// <summary>
    /// User who performed the review
    /// </summary>
    public int? ReviewedByUserId { get; set; }

    /// <summary>
    /// Notes from the reviewer
    /// </summary>
    [MaxLength(2000)]
    public string? ReviewNotes { get; set; }

    // ========== Quality Routing ==========

    /// <summary>
    /// Was this auto-approved based on quality thresholds?
    /// </summary>
    public bool AutoApproved { get; set; }

    /// <summary>
    /// Quality score at time of review (0.0-1.0)
    /// </summary>
    public double QualityScore { get; set; }

    /// <summary>
    /// Quality level: EXCELLENT, GOOD, ACCEPTABLE, POOR, FAILED
    /// </summary>
    [MaxLength(20)]
    public string QualityLevel { get; set; } = "UNKNOWN";

    // ========== Field-Level Review ==========

    /// <summary>
    /// JSON of field corrections made by moderator
    /// Format: [{ "fieldName": "Price", "originalValue": "1000", "newValue": "10000", "editedAt": "..." }]
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FieldCorrectionsJson { get; set; }

    /// <summary>
    /// JSON of fields flagged for attention
    /// Format: [{ "fieldName": "Make", "reason": "Could not determine", "confidence": 0.3 }]
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? FlaggedFieldsJson { get; set; }

    /// <summary>
    /// Number of fields edited by moderator
    /// </summary>
    public int FieldsEditedCount { get; set; }

    // ========== Rejection Feedback (for Adaptive Learning) ==========

    /// <summary>
    /// Categorized rejection reason for ML analysis
    /// Values: wrong_field_value, wrong_element, missing_data, duplicate_listing,
    ///  not_a_listing, parsing_error, wrong_currency, low_quality_data
    /// </summary>
    [MaxLength(50)]
    public string? RejectionCategory { get; set; }

    /// <summary>
    /// JSON array of field names affected by the rejection
    /// Format: ["Price", "Make", "Model"]
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? AffectedFieldsJson { get; set; }

    /// <summary>
    /// Whether this rejection feedback has been processed by the adaptive learning system
    /// </summary>
    public bool FeedbackProcessed { get; set; }

    /// <summary>
    /// When the feedback was processed by the adaptive learning system
    /// </summary>
    public DateTime? FeedbackProcessedAt { get; set; }

    // ========== Timestamps ==========

    /// <summary>
    /// When this review was created
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// When this review was last updated
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // ========== Navigation Properties ==========

    /// <summary>
    /// The extraction capture being reviewed
    /// </summary>
    [ForeignKey(nameof(ExtractionCaptureId))]
    public virtual ExtractionPipelineCapture? ExtractionCapture { get; set; }

    /// <summary>
    /// The boat listing created after approval
    /// </summary>
    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    /// <summary>
    /// The user who reviewed this extraction
    /// </summary>
    [ForeignKey(nameof(ReviewedByUserId))]
    public virtual User? ReviewedByUser { get; set; }
}
