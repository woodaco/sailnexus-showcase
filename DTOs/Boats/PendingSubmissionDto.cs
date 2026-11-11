namespace SailNexus.DTOs.Boats;

/// <summary>
/// DTO for pending submissions (both listings and boat models) in the moderation queue.
/// Uses lowercase property names for consistent JSON serialization with frontend.
/// </summary>
public class PendingSubmissionDto
{
    /// <summary>
    /// Type of submission: "listing" or "boat"
    /// </summary>
    public string Type { get; set; } = "";

    /// <summary>
    /// Entity ID (BoatListing.Id or Boat.Id)
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Display title for the submission
    /// </summary>
    public string Title { get; set; } = "";

    /// <summary>
    /// Boat make/manufacturer
    /// </summary>
    public string? Make { get; set; }

    /// <summary>
    /// Boat model
    /// </summary>
    public string? Model { get; set; }

    /// <summary>
    /// Name or email of the submitter (or "System (Enrichment)" for system-discovered)
    /// </summary>
    public string? SubmittedBy { get; set; }

    /// <summary>
    /// Date when the submission was created
    /// </summary>
    public DateTime SubmittedDate { get; set; }

    /// <summary>
    /// Price (for listings only)
    /// </summary>
    public decimal? Price { get; set; }

    /// <summary>
    /// Quality/confidence score (0-1)
    /// </summary>
    public decimal? QualityScore { get; set; }

    // ============ System-discovered boat fields ============

    /// <summary>
    /// ID of the SailboatDataMatch this boat was created from (for system-discovered boats)
    /// </summary>
    public int? SourceMatchId { get; set; }

    /// <summary>
    /// Whether DOM capture is available for preview
    /// </summary>
    public bool HasDomCapture { get; set; }

    /// <summary>
    /// URL to the original sailboatdata.com page
    /// </summary>
    public string? SailboatDataUrl { get; set; }

    /// <summary>
    /// Confidence score from the enrichment match (0-1)
    /// </summary>
    public decimal? ConfidenceScore { get; set; }

    /// <summary>
    /// Whether this boat was discovered by the system (vs user-submitted)
    /// </summary>
    public bool IsSystemDiscovered { get; set; }
}
