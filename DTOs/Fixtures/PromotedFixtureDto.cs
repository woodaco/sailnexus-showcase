using SailNexus.Models.Fixtures;

namespace SailNexus.DTOs.Fixtures;

/// <summary>
/// Admin projection of a <see cref="PromotedFixture"/>.
/// </summary>
public class PromotedFixtureDto
{
    public int Id { get; set; }
    public int? BoatListingId { get; set; }
    public int? ExtractionCaptureId { get; set; }
    public int? ExtractionReviewId { get; set; }
    public string Site { get; set; } = string.Empty;
    public string FixtureName { get; set; } = string.Empty;
    public string SourceUrl { get; set; } = string.Empty;
    public PromotedFixtureStatus Status { get; set; }
    public long HtmlSizeBytes { get; set; }
    public DateTime PromotedAt { get; set; }
    public int? PromotedByUserId { get; set; }
    public DateTime? InvalidatedAt { get; set; }
    public string? InvalidationReason { get; set; }
    public string? LastCaptureError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

