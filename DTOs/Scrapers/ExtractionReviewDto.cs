using SailNexus.Models.Extractions;

namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for extraction review list items
/// </summary>
public class ExtractionReviewListItemDto
{
    public int Id { get; set; }
    public int ExtractionCaptureId { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public ReviewStatus Status { get; set; }
    public bool AutoApproved { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public int FieldsEditedCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewedByUserName { get; set; }
    public bool HasVisualCapture { get; set; }
    public int? BoatListingId { get; set; }

    /// <summary>
    /// True if this review's approval resulted in an active (Pending or
    /// Captured) promoted fixture.
    /// </summary>
    public bool HasPromotedFixture { get; set; }

    /// <summary>
    /// Id of the active promoted fixture row, if any. Drives the "Promoted"
    /// badge and the link to the promoted-fixtures admin panel.
    /// </summary>
    public int? PromotedFixtureId { get; set; }
}

/// <summary>
/// Full extraction review DTO with all details
/// </summary>
public class ExtractionReviewDto
{
    public int Id { get; set; }
    public int ExtractionCaptureId { get; set; }
    public int? BoatListingId { get; set; }

    // Status
    public ReviewStatus Status { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public int? ReviewedByUserId { get; set; }
    public string? ReviewedByUserName { get; set; }
    public string? ReviewNotes { get; set; }

    // Quality
    public bool AutoApproved { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;

    // Field corrections
    public List<FieldCorrectionDto> FieldCorrections { get; set; } = new();
    public List<FlaggedFieldDto> FlaggedFields { get; set; } = new();
    public int FieldsEditedCount { get; set; }

    // Timestamps
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }

    // Related data
    public ExtractionCaptureMinimalDto? ExtractionCapture { get; set; }
    public DomReplayCaptureDto? DomReplayCapture { get; set; }

    /// <summary>
    /// True if this review's approval resulted in an active promoted fixture.
    /// </summary>
    public bool HasPromotedFixture { get; set; }

    /// <summary>
    /// Id of the active promoted fixture row, if any.
    /// </summary>
    public int? PromotedFixtureId { get; set; }

    // Frontier metadata — surfaced in the moderator review panel so the
    // human sees WHY the crawler chose this URL.
    public double? FrontierScore { get; set; }
    public string? FrontierCategory { get; set; }
    public string? FrontierScoreTier { get; set; }
    public string? FrontierTemplateHash { get; set; }
}

/// <summary>
/// Minimal extraction capture info for review
/// </summary>
public class ExtractionCaptureMinimalDto
{
    public int Id { get; set; }
    public string SourceUrl { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public bool ExtractionSuccess { get; set; }
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public string? ExtractedDataJson { get; set; }
    public DateTime CapturedAt { get; set; }
}

/// <summary>
/// Field correction made by moderator
/// </summary>
public class FieldCorrectionDto
{
    public string FieldName { get; set; } = string.Empty;
    public string? OriginalValue { get; set; }
    public string? NewValue { get; set; }
    public DateTime EditedAt { get; set; }
    public string? Reason { get; set; }
}

/// <summary>
/// Field flagged for attention
/// </summary>
public class FlaggedFieldDto
{
    public string FieldName { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public double Confidence { get; set; }
}

public class ApproveExtractionRequest
{
    public string? ReviewNotes { get; set; }
    public List<FieldCorrectionDto>? FieldCorrections { get; set; }

    /// <summary>
    /// When true, the approved scrape is also promoted into the fixture
    /// extraction library. Ignored silently (with a warning log) when the
    /// capture has no associated DomReplayCapture.
    /// </summary>
    public bool? PromoteToFixture { get; set; }
}

/// <summary>
/// Request to reject an extraction with structured feedback for adaptive learning
/// </summary>
public class RejectExtractionRequest
{
    /// <summary>
    /// Detailed rejection notes describing the issue
    /// </summary>
    public required string ReviewNotes { get; set; }

    /// <summary>
    /// Categorized rejection reason for machine learning analysis
    /// </summary>
    public string? RejectionCategory { get; set; }

    /// <summary>
    /// List of field names that were affected by the extraction error
    /// </summary>
    public List<string>? AffectedFields { get; set; }
}

/// <summary>
/// Structured rejection feedback for adaptive learning system
/// </summary>
public class RejectionFeedbackDto
{
    public int ReviewId { get; set; }
    public int ExtractionCaptureId { get; set; }
    public string Domain { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public string RejectionCategory { get; set; } = string.Empty;
    public string ReviewNotes { get; set; } = string.Empty;
    public List<string> AffectedFields { get; set; } = new();
    public double QualityScore { get; set; }
    public string QualityLevel { get; set; } = string.Empty;
    public DateTime RejectedAt { get; set; }
    public int? ReviewedByUserId { get; set; }

    /// <summary>
    /// Extracted elements that were involved in the rejection
    /// </summary>
    public List<ExtractedElementFeedback>? ExtractedElements { get; set; }
}

/// <summary>
/// Feedback about a specific extracted element
/// </summary>
public class ExtractedElementFeedback
{
    public string FieldName { get; set; } = string.Empty;
    public string? XPath { get; set; }
    public string? CssSelector { get; set; }
    public string? ExtractedValue { get; set; }
    public double Confidence { get; set; }
    public string? ExtractionStage { get; set; }
    public bool WasAffected { get; set; }
}

/// <summary>
/// Request to edit fields before approval
/// </summary>
public class EditExtractionRequest
{
    public required List<FieldCorrectionDto> FieldCorrections { get; set; }
}

/// <summary>
/// Filter request for extraction reviews
/// </summary>
public class ExtractionReviewFilterRequest
{
    public ReviewStatus? Status { get; set; }
    public string? QualityLevel { get; set; }
    public string? Domain { get; set; }
    public DateTime? FromDate { get; set; }
    public DateTime? ToDate { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
    public string? SortBy { get; set; }
    public bool SortDescending { get; set; } = true;
}

/// <summary>
/// Statistics for extraction reviews
/// </summary>
public class ExtractionReviewStatsDto
{
    public int TotalPending { get; set; }
    public int TotalApproved { get; set; }
    public int TotalRejected { get; set; }
    public int TotalAutoApproved { get; set; }
    public int TotalNeedsEdit { get; set; }
    public double AverageQualityScore { get; set; }
    public Dictionary<string, int> ByQualityLevel { get; set; } = new();
    public Dictionary<string, int> ByDomain { get; set; } = new();
    public int TodayReviewed { get; set; }
    public int ThisWeekReviewed { get; set; }
}
