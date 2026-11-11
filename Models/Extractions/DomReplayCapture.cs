using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Extractions;

/// <summary>
/// Stores complete DOM state for interactive replay of extractions.
/// Enables visual debugging by re-rendering the page with extraction highlights.
/// </summary>
public class DomReplayCapture
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The extraction capture this DOM snapshot belongs to
    /// </summary>
    public int ExtractionCaptureId { get; set; }

    // ========== Full Page Capture ==========

    /// <summary>
    /// Complete HTML document (gzip compressed, base64 encoded)
    /// </summary>
    [Required]
    [Column(TypeName = "nvarchar(max)")]
    public string FullHtmlBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Computed CSS styles for key elements (gzip compressed, base64 encoded)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ComputedStylesBase64 { get; set; }

    /// <summary>
    /// Browser viewport width when captured
    /// </summary>
    public int ViewportWidth { get; set; }

    /// <summary>
    /// Browser viewport height when captured
    /// </summary>
    public int ViewportHeight { get; set; }

    /// <summary>
    /// Scroll position when captured: {"x": 0, "y": 500}
    /// </summary>
    [MaxLength(100)]
    public string? ScrollPositionJson { get; set; }

    // ========== Screenshots ==========

    /// <summary>
    /// Full page screenshot (base64 encoded PNG)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ScreenshotBase64 { get; set; }

    /// <summary>
    /// Thumbnail screenshot for list views (base64 encoded, smaller)
    /// </summary>
    [Column(TypeName = "nvarchar(max)")]
    public string? ThumbnailBase64 { get; set; }

    // ========== Compression Info ==========

    /// <summary>
    /// Compression type used: "gzip", "none"
    /// </summary>
    [MaxLength(20)]
    public string CompressionType { get; set; } = "gzip";

    /// <summary>
    /// Original uncompressed size in bytes
    /// </summary>
    public long OriginalSize { get; set; }

    /// <summary>
    /// Compressed size in bytes
    /// </summary>
    public long CompressedSize { get; set; }

    // ========== Metadata ==========

    /// <summary>
    /// Page title at time of capture
    /// </summary>
    [MaxLength(500)]
    public string? PageTitle { get; set; }

    /// <summary>
    /// User agent used for capture
    /// </summary>
    [MaxLength(500)]
    public string? UserAgent { get; set; }

    /// <summary>
    /// When this DOM was captured
    /// </summary>
    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    // ========== Navigation Properties ==========

    /// <summary>
    /// The extraction capture this belongs to
    /// </summary>
    [ForeignKey(nameof(ExtractionCaptureId))]
    public virtual ExtractionPipelineCapture? ExtractionCapture { get; set; }

    /// <summary>
    /// Elements extracted from this DOM
    /// </summary>
    public virtual ICollection<ExtractedElement> ExtractedElements { get; set; } = new List<ExtractedElement>();
}
