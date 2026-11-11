using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Extractions;

/// <summary>
/// Maps an extracted field to its source DOM element.
/// Enables interactive highlighting and visual debugging.
/// </summary>
public class ExtractedElement
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The DOM replay capture this element belongs to
    /// </summary>
    public int DomReplayCaptureId { get; set; }

    // ========== Element Identification ==========

    /// <summary>
    /// XPath to the element in the DOM
    /// </summary>
    [Required]
    [MaxLength(1000)]
    public string XPath { get; set; } = string.Empty;

    /// <summary>
    /// CSS selector for the element (if available)
    /// </summary>
    [MaxLength(500)]
    public string? CssSelector { get; set; }

    /// <summary>
    /// Unique ID attribute if the element has one
    /// </summary>
    [MaxLength(200)]
    public string? ElementId { get; set; }

    // ========== Position ==========

    /// <summary>
    /// Bounding box as JSON: {"x": 100, "y": 200, "width": 300, "height": 50}
    /// </summary>
    [Required]
    [MaxLength(200)]
    public string BoundingBoxJson { get; set; } = "{}";

    // ========== Extraction Info ==========

    /// <summary>
    /// Field name this element maps to (e.g., "Price", "Make", "Model", "Year")
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string FieldName { get; set; } = string.Empty;

    /// <summary>
    /// The value extracted from this element
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedValue { get; set; }

    /// <summary>
    /// Confidence score for this extraction (0.0-1.0)
    /// </summary>
    public double Confidence { get; set; }

    // ========== Element Content ==========

    /// <summary>
    /// Inner HTML of the element
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? InnerHtml { get; set; }

    /// <summary>
    /// Outer HTML including the element tag itself
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? OuterHtml { get; set; }

    /// <summary>
    /// Text content only (no HTML tags)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? TextContent { get; set; }

    // ========== Stage Info ==========

    /// <summary>
    /// Which pipeline stage extracted this element
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string ExtractedAtStage { get; set; } = string.Empty;

    /// <summary>
    /// Step number in the pipeline
    /// </summary>
    public int StepNumber { get; set; }

    // ========== Validation ==========

    /// <summary>
    /// Whether this extraction was flagged for review
    /// </summary>
    public bool IsFlagged { get; set; }

    /// <summary>
    /// Reason for flagging (low confidence, suspicious value, etc.)
    /// </summary>
    [MaxLength(500)]
    public string? FlagReason { get; set; }

    /// <summary>
    /// Whether the moderator corrected this value
    /// </summary>
    public bool WasCorrected { get; set; }

    /// <summary>
    /// Corrected value if different from extracted
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? CorrectedValue { get; set; }

    // ========== Navigation Properties ==========

    /// <summary>
    /// The DOM replay capture this element belongs to
    /// </summary>
    [ForeignKey(nameof(DomReplayCaptureId))]
    public virtual DomReplayCapture? DomReplayCapture { get; set; }
}
