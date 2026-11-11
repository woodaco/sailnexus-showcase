namespace SailNexus.DTOs.Boats;

/// <summary>
/// Response showing image analysis status for a listing
/// </summary>
public class ImageAnalysisStatusResponse
{
    public int ListingId { get; set; }

    /// <summary>
    /// Total number of active images for this listing
    /// </summary>
    public int TotalImages { get; set; }

    /// <summary>
    /// Number of images that have been analyzed
    /// </summary>
    public int AnalyzedImages { get; set; }

    /// <summary>
    /// Number of images pending analysis
    /// </summary>
    public int PendingImages { get; set; }

    /// <summary>
    /// Whether all images have been analyzed
    /// </summary>
    public bool IsFullyAnalyzed { get; set; }

    /// <summary>
    /// Analysis progress percentage (0-100)
    /// </summary>
    public double AnalysisProgress { get; set; }

    public ImageAnalysisInfo? PrimaryImage { get; set; }

    /// <summary>
    /// Analysis results for all images
    /// </summary>
    public List<ImageAnalysisInfo> Images { get; set; } = new();
}

/// <summary>
/// Analysis info for a single image
/// </summary>
public class ImageAnalysisInfo
{
    public int Id { get; set; }
    public string? Url { get; set; }
    public string? ContentHash { get; set; }
    public bool IsAnalyzed { get; set; }
    public string? ImageType { get; set; }
    public int? QualityScore { get; set; }
    public string? AiGeneratedAltText { get; set; }
    public bool IsPrimary { get; set; }
    public bool? IsPrimaryCandidate { get; set; }
    public float? AnalysisConfidence { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? AnalyzedDate { get; set; }
}
