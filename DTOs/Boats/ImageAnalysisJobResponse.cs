namespace SailNexus.DTOs.Boats;

/// <summary>
/// Response when triggering image analysis for a listing
/// </summary>
public class ImageAnalysisJobResponse
{
    /// <summary>
    /// The listing ID being analyzed
    /// </summary>
    public int ListingId { get; set; }

    /// <summary>
    /// Hangfire job ID for tracking the analysis
    /// </summary>
    public string? JobId { get; set; }

    /// <summary>
    /// Whether the job was successfully enqueued
    /// </summary>
    public bool IsQueued { get; set; }

    /// <summary>
    /// Number of images pending analysis
    /// </summary>
    public int ImagesPendingAnalysis { get; set; }

    /// <summary>
    /// Number of images already analyzed
    /// </summary>
    public int ImagesAlreadyAnalyzed { get; set; }

    /// <summary>
    /// Message about the operation
    /// </summary>
    public string? Message { get; set; }
}
