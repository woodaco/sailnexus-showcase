#nullable enable
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Enrichment;

/// <summary>
/// Stores the captured DOM of a sailboatdata.com match page so moderators can
/// visually review what the scraper saw. Payloads are gzip-compressed and
/// base64-encoded to keep storage efficient for large pages.
/// </summary>
public sealed class SailboatDataDomCapture
{
    [Key]
    public int Id { get; set; }

    [Required, MaxLength(500)]
    public string Url { get; set; } = string.Empty;

    [MaxLength(100)]
    public string Domain { get; set; } = "sailboatdata.com";

    [MaxLength(500)]
    public string? PageTitle { get; set; }

    [Required, Column(TypeName = "nvarchar(max)")]
    public string FullHtmlBase64 { get; set; } = string.Empty;

    [Column(TypeName = "nvarchar(max)")]
    public string? ScreenshotBase64 { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ThumbnailBase64 { get; set; }

    public int ViewportWidth { get; set; }
    public int ViewportHeight { get; set; }
    public int ScrollX { get; set; }
    public int ScrollY { get; set; }

    [MaxLength(20)]
    public string CompressionType { get; set; } = "gzip";

    public long OriginalSize { get; set; }
    public long CompressedSize { get; set; }

    [Column(TypeName = "nvarchar(max)")]
    public string? ExtractedElementsJson { get; set; }

    public DateTime CapturedAt { get; set; } = DateTime.UtcNow;

    public ICollection<SailboatDataMatch> Matches { get; set; } = new List<SailboatDataMatch>();
}
