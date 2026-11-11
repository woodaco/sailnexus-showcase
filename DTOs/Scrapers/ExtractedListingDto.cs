namespace SailNexus.DTOs.Scrapers;

/// <summary>
/// DTO for extracted listing data from Python scraper
/// </summary>
public class ExtractedListingDto
{
    public string Url { get; set; } = string.Empty;
    public Dictionary<string, object> ExtractedContent { get; set; } = new();

    /// <summary>
    /// DOM capture data for visual replay in moderation UI.
    /// Contains compressed HTML, element positions, and extraction tracking.
    /// Optional - only present when Python scraper captures DOM state.
    /// </summary>
    public ListingDomCaptureDto? DomCapture { get; set; }
}

/// <summary>
/// DTO for DOM capture data from Python scraper callback.
/// Used for visual replay of extraction in moderation UI.
/// Note: Named ListingDomCaptureDto to avoid conflict with existing DomCaptureDto.
/// </summary>
public class ListingDomCaptureDto
{
    /// <summary>
    /// Base64-encoded gzip-compressed HTML of the full page
    /// </summary>
    public string FullHtmlBase64 { get; set; } = string.Empty;

    /// <summary>
    /// Base64-encoded computed styles (optional)
    /// </summary>
    public string? ComputedStylesBase64 { get; set; }

    /// <summary>
    /// Viewport width when captured
    /// </summary>
    public int ViewportWidth { get; set; } = 1920;

    /// <summary>
    /// Viewport height when captured
    /// </summary>
    public int ViewportHeight { get; set; } = 1080;

    /// <summary>
    /// Scroll position as JSON (e.g., {"x": 0, "y": 0})
    /// </summary>
    public string? ScrollPositionJson { get; set; }

    /// <summary>
    /// Base64-encoded screenshot (optional)
    /// </summary>
    public string? ScreenshotBase64 { get; set; }

    /// <summary>
    /// Base64-encoded thumbnail (optional)
    /// </summary>
    public string? ThumbnailBase64 { get; set; }

    /// <summary>
    /// Compression type used (gzip)
    /// </summary>
    public string CompressionType { get; set; } = "gzip";

    /// <summary>
    /// Original uncompressed size in bytes
    /// </summary>
    public int OriginalSize { get; set; }

    /// <summary>
    /// Compressed size in bytes
    /// </summary>
    public int CompressedSize { get; set; }

    public string? PageTitle { get; set; }

    /// <summary>
    /// User agent used for capture
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// When the capture was taken
    /// </summary>
    public string? CapturedAt { get; set; }

    /// <summary>
    /// Extracted elements with their DOM positions for highlighting
    /// </summary>
    public List<ListingExtractedElementDto>? ExtractedElements { get; set; }
}

/// <summary>
/// DTO for an extracted element in the DOM from Python callback.
/// Note: Named ListingExtractedElementDto to avoid conflict with existing ExtractedElementDto.
/// </summary>
public class ListingExtractedElementDto
{
    public string XPath { get; set; } = string.Empty;
    public string? CssSelector { get; set; }
    public string? ElementId { get; set; }
    public string? BoundingBoxJson { get; set; }
    public string FieldName { get; set; } = string.Empty;
    public string? ExtractedValue { get; set; }
    public double Confidence { get; set; }
    public string? InnerHtml { get; set; }
    public string? OuterHtml { get; set; }
    public string? TextContent { get; set; }
    public string ExtractedAtStage { get; set; } = string.Empty;
    public int StepNumber { get; set; }
    public bool IsFlagged { get; set; }
    public string? FlagReason { get; set; }
}