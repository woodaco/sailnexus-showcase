using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers;

public class DomReplayCaptureDto
{
    public int Id { get; set; }
    public int ExtractionCaptureId { get; set; }

    // Full page capture (compressed)
    public string FullHtmlBase64 { get; set; } = string.Empty;
    public string? ComputedStylesBase64 { get; set; }
    public int ViewportWidth { get; set; }
    public int ViewportHeight { get; set; }
    public string? ScrollPositionJson { get; set; }

    // Screenshots
    public string? ScreenshotBase64 { get; set; }
    public string? ThumbnailBase64 { get; set; }

    // Compression info
    public string CompressionType { get; set; } = "gzip";
    public long OriginalSize { get; set; }
    public long CompressedSize { get; set; }

    // Metadata
    public string? PageTitle { get; set; }
    public string? UserAgent { get; set; }
    public DateTime CapturedAt { get; set; }

    // Elements
    public List<ExtractedElementDto> ExtractedElements { get; set; } = new();
}

/// <summary>
/// Minimal DTO for list views (without large HTML/screenshot data)
/// </summary>
public class DomReplayCaptureMinimalDto
{
    public int Id { get; set; }
    public int ExtractionCaptureId { get; set; }
    public int ViewportWidth { get; set; }
    public int ViewportHeight { get; set; }
    public string CompressionType { get; set; } = "gzip";
    public long OriginalSize { get; set; }
    public long CompressedSize { get; set; }
    public string? PageTitle { get; set; }
    public DateTime CapturedAt { get; set; }
    public int ExtractedElementCount { get; set; }
    public bool HasScreenshot { get; set; }
    public bool HasThumbnail { get; set; }
}

public class ExtractedElementDto
{
    public int Id { get; set; }
    public int DomReplayCaptureId { get; set; }

    // Element identification
    [JsonPropertyName("xpath")]
    public string XPath { get; set; } = string.Empty;
    public string? CssSelector { get; set; }
    public string? ElementId { get; set; }

    // Position
    public BoundingBoxDto BoundingBox { get; set; } = new();

    // Extraction info
    public string FieldName { get; set; } = string.Empty;
    public string? ExtractedValue { get; set; }
    public double Confidence { get; set; }

    // Element content
    public string? InnerHtml { get; set; }
    public string? OuterHtml { get; set; }
    public string? TextContent { get; set; }

    // Stage info
    public string ExtractedAtStage { get; set; } = string.Empty;
    public int StepNumber { get; set; }

    // Validation
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
    public bool WasCorrected { get; set; }
    public string? CorrectedValue { get; set; }
}

/// <summary>
/// Bounding box for element position
/// </summary>
public class BoundingBoxDto
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; }
    public double Height { get; set; }
}

public class CreateDomReplayCaptureRequest
{
    public int ExtractionCaptureId { get; set; }

    [Required]
    public required string FullHtmlBase64 { get; set; }
    public string? ComputedStylesBase64 { get; set; }

    [Range(1, 7680)]
    public int ViewportWidth { get; set; } = 1920;

    [Range(1, 4320)]
    public int ViewportHeight { get; set; } = 1080;
    public string? ScrollPositionJson { get; set; }
    public string? ScreenshotBase64 { get; set; }
    public string? ThumbnailBase64 { get; set; }

    [MaxLength(20)]
    [RegularExpression(@"^(gzip|none)$", ErrorMessage = "CompressionType must be 'gzip' or 'none'")]
    public string CompressionType { get; set; } = "gzip";

    [Range(0, 209715200)] // 200 MB
    public long OriginalSize { get; set; }

    [Range(0, 209715200)] // 200 MB
    public long CompressedSize { get; set; }

    [MaxLength(500)]
    public string? PageTitle { get; set; }

    [MaxLength(500)]
    public string? UserAgent { get; set; }

    public DateTime? CapturedAt { get; set; }
    public List<CreateExtractedElementRequest>? ExtractedElements { get; set; }
}

public class CreateExtractedElementRequest
{
    public required string XPath { get; set; }
    public string? CssSelector { get; set; }
    public string? ElementId { get; set; }
    public string? BoundingBoxJson { get; set; }
    public required string FieldName { get; set; }
    public string? ExtractedValue { get; set; }
    public double Confidence { get; set; }
    public string? InnerHtml { get; set; }
    public string? OuterHtml { get; set; }
    public string? TextContent { get; set; }
    public required string ExtractedAtStage { get; set; }
    public int StepNumber { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
}
