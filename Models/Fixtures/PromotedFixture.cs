using SailNexus.Models.Listings;
using SailNexus.Models.Scrapers;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Fixtures;

/// <summary>
/// Tracks a scraped boat that was promoted into the fixture extraction library
/// after a moderator approved its ExtractionReview. The actual files
/// (page.html, metadata.json, resources.json) live on the Python scraper
/// service's filesystem under
/// <c>scraper_service/tests/integration/fixtures/{Site}/{FixtureName}/</c>.
/// This row is the durable source of truth about which listings have been
/// promoted and where they are in the lifecycle.
/// </summary>
public class PromotedFixture
{
    [Key]
    public int Id { get; set; }

    /// <summary>
    /// The listing this fixture was promoted from. Nullable so that the
    /// fixture row (and its files on disk) outlive a hard-deleted listing.
    /// </summary>
    public int? BoatListingId { get; set; }

    /// <summary>
    /// The extraction capture whose DomReplayCapture supplied the HTML. Nullable
    /// so fixture rows survive extraction-capture retention sweeps.
    /// </summary>
    public int? ExtractionCaptureId { get; set; }

    /// <summary>
    /// The moderation review that approved the promotion. Nullable for
    /// auto-approved captures and for robustness against review deletion.
    /// Intentionally NOT a FK relationship: deleting an ExtractionCapture
    /// cascades to its one-to-one ExtractionReview, which would otherwise
    /// create a multiple-cascade-path cycle with the direct
    /// ExtractionCaptureId FK below. This column is for audit traceability
    /// only — consumers that need the review object should query
    /// <c>ExtractionReviews</c> by id and handle <c>null</c> (orphaned).
    /// </summary>
    public int? ExtractionReviewId { get; set; }

    /// <summary>
    /// Site folder name, lowercased (e.g., "yachtworld", "boattrader").
    /// Matches the directory layout under <c>fixtures/{site}/</c>.
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Site { get; set; } = string.Empty;

    /// <summary>
    /// Fixture directory name. Pattern:
    /// <c>{year}-{make-slug}-{model-slug}-L{boatListingId}</c>.
    /// The <c>L{id}</c> suffix guarantees uniqueness and lets anyone trace a
    /// fixture directory back to its BoatListing.
    /// </summary>
    [Required]
    [MaxLength(300)]
    public string FixtureName { get; set; } = string.Empty;

    /// <summary>
    /// Denormalized source URL so the row survives cascading deletes and
    /// still identifies what was scraped.
    /// </summary>
    [Required]
    [MaxLength(2048)]
    public string SourceUrl { get; set; } = string.Empty;

    /// <summary>
    /// Lifecycle status. See <see cref="PromotedFixtureStatus"/>.
    /// </summary>
    public PromotedFixtureStatus Status { get; set; } = PromotedFixtureStatus.Pending;

    /// <summary>
    /// Size of the written page.html in bytes. Populated when the Python
    /// service reports completion.
    /// </summary>
    public long HtmlSizeBytes { get; set; }

    /// <summary>
    /// UTC timestamp when the row was created (promotion requested).
    /// </summary>
    public DateTime PromotedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Moderator who approved with PromoteToFixture=true. Nullable for the
    /// auto-approve path.
    /// </summary>
    public int? PromotedByUserId { get; set; }

    /// <summary>
    /// UTC timestamp when the fixture was moved under
    /// <c>fixtures/archived/</c>. Null while active.
    /// </summary>
    public DateTime? InvalidatedAt { get; set; }

    /// <summary>
    /// Why this fixture was invalidated. Common values:
    /// <c>source_no_longer_lists</c>, <c>stale_listing_sweep</c>,
    /// <c>soft_delete</c>, <c>manual_admin_action</c>.
    /// </summary>
    [MaxLength(500)]
    public string? InvalidationReason { get; set; }

    /// <summary>
    /// Last error message from the Python service for Failed rows.
    /// </summary>
    [MaxLength(2000)]
    public string? LastCaptureError { get; set; }

    /// <summary>
    /// UTC row creation timestamp.
    /// </summary>
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// UTC last-update timestamp.
    /// </summary>
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // ========== Navigation Properties ==========

    [ForeignKey(nameof(BoatListingId))]
    public virtual BoatListing? BoatListing { get; set; }

    [ForeignKey(nameof(ExtractionCaptureId))]
    public virtual ExtractionPipelineCapture? ExtractionCapture { get; set; }

    // NOTE: No ExtractionReview navigation property. See ExtractionReviewId
    // comment above — this column is a loose reference, not a FK, to avoid
    // a SQL Server multiple-cascade-path cycle with ExtractionCaptureId.

    [ForeignKey(nameof(PromotedByUserId))]
    public virtual User? PromotedByUser { get; set; }
}
