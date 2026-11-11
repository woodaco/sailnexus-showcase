namespace SailNexus.DTOs.Boats;

public class BoatImageDto
{
    public int Id { get; set; }
    public int BoatId { get; set; }
    public required string Url { get; set; }
    public string? ContentUrl { get; set; }
    public string? LocalPath { get; set; }
    public string? AltText { get; set; }
    public int DisplayOrder { get; set; }

    public string? ThumbnailUrl { get; set; }
    public string? Caption { get; set; }
    public bool IsPrimary { get; set; }
    public string? ImageType { get; set; }
    public int? Width { get; set; }
    public int? Height { get; set; }
    public long? SizeInBytes { get; set; }
    public string? FileFormat { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? LastUpdatedDate { get; set; }
    public bool IsActive { get; set; }

    // Content-addressable storage fields
    public string? ContentHash { get; set; }
    public bool IsStored { get; set; }
    public ProcessedImageUrlsResponse? ProcessedSizes { get; set; }

    // AI Analysis fields
    public int? QualityScore { get; set; }
    public string? AiGeneratedAltText { get; set; }
    public bool? IsPrimaryCandidate { get; set; }
    public float? AnalysisConfidence { get; set; }
    public bool IsAnalyzed { get; set; }

    // Focal point for smart thumbnail cropping
    public float? FocalPointX { get; set; }
    public float? FocalPointY { get; set; }
}