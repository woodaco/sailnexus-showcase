using SailNexus.Models.Listings;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Boats;

/// <summary>
/// Images associated with boat models (specifications/designs)
/// These are reference images showing the boat design, brochures, etc.
/// </summary>
public class BoatImage
{
    public int Id { get; set; }

    public int BoatId { get; set; }

    [Required]
    [MaxLength(500)]
    public required string Url { get; set; } // Original URL

    [MaxLength(500)]
    public string? LocalPath { get; set; } // Path to locally stored image

    /// <summary>
    /// Content-based hash (SHA256, first 32 chars) of the image bytes.
    /// Used for deduplication and content-addressable storage.
    /// </summary>
    [MaxLength(64)]
    public string? ContentHash { get; set; }

    /// <summary>
    /// Relative path within content-addressable storage: "ab/cd/abcdef123456.jpg"
    /// Full path = {ImageStorageBasePath}/{StoragePath}
    /// </summary>
    [MaxLength(200)]
    public string? StoragePath { get; set; }

    /// <summary>
    /// Whether the image file has been successfully downloaded and stored
    /// </summary>
    public bool IsStored { get; set; } = false;

    /// <summary>
    /// Error message if download/storage failed
    /// </summary>
    [MaxLength(500)]
    public string? StorageError { get; set; }

    /// <summary>
    /// MIME type of the stored image (e.g., "image/jpeg", "image/webp")
    /// </summary>
    [MaxLength(50)]
    public string? MimeType { get; set; }

    /// <summary>
    /// When image was downloaded/stored
    /// </summary>
    public DateTime? ProcessedDate { get; set; }

    /// <summary>
    /// Content-addressable URL for the stored image.
    /// Returns /api/images/{ContentHash} when stored, null otherwise.
    /// </summary>
    [NotMapped]
    public string? ContentUrl => !string.IsNullOrEmpty(ContentHash)
        ? $"/api/images/{ContentHash}"
        : null;

    [NotMapped]
    public string? ThumbnailUrl => !string.IsNullOrEmpty(ContentHash)
        ? $"/api/images/{ContentHash}?size=thumbnail"
        : null;

    [MaxLength(200)]
    public string? AltText { get; set; } // Alternative text for accessibility

    public int DisplayOrder { get; set; } = 0;

    public bool IsPrimary { get; set; } = false; // Primary image for the boat model

    [MaxLength(50)]
    public string? ImageType { get; set; } // Profile, Interior, Sail Plan, Brochure, etc.

    public int? Width { get; set; }

    public int? Height { get; set; }

    public long? SizeInBytes { get; set; } // File size in bytes

    [MaxLength(10)]
    public string? FileFormat { get; set; } // JPG, PNG, etc.

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime? LastUpdatedDate { get; set; }

    public bool IsActive { get; set; } = true;

    // AI Analysis Fields

    /// <summary>
    /// Quality score from AI analysis (0-100).
    /// Based on lighting, focus, composition, resolution.
    /// </summary>
    public int? QualityScore { get; set; }

    /// <summary>
    /// AI-generated alt text description for accessibility.
    /// </summary>
    [MaxLength(500)]
    public string? AiGeneratedAltText { get; set; }

    /// <summary>
    /// Whether AI recommends this as the primary/hero image.
    /// </summary>
    public bool? IsPrimaryCandidate { get; set; }

    /// <summary>
    /// Confidence in the AI classification (0.0 - 1.0).
    /// </summary>
    public float? AnalysisConfidence { get; set; }

    /// <summary>
    /// When the image was analyzed by AI.
    /// </summary>
    public DateTime? AnalyzedDate { get; set; }

    /// <summary>
    /// Whether image has been analyzed by AI vision model.
    /// </summary>
    public bool IsAnalyzed { get; set; } = false;

    /// <summary>
    /// Horizontal focal point position (0.0 = left, 1.0 = right).
    /// Used for smart thumbnail cropping around the main subject.
    /// </summary>
    public float? FocalPointX { get; set; }

    /// <summary>
    /// Vertical focal point position (0.0 = top, 1.0 = bottom).
    /// Used for smart thumbnail cropping around the main subject.
    /// </summary>
    public float? FocalPointY { get; set; }

    // Navigation Properties
    public required virtual Boat Boat { get; set; }
}
