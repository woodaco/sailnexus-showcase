using SailNexus.DTOs.Scrapers;
using SailNexus.Models.Extractions;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Extraction;

/// <summary>
/// Internal helper service shared by <see cref="IExtractionReviewModerator"/>
/// and <see cref="IExtractionReviewBulkModerator"/>. Owns the listing-creation,
/// field-correction-application, fixture-promotion, and SignalR-broadcast
/// concerns extracted from the old <c>ExtractionReviewService</c> god-class so
/// both Approve and BulkApprove paths share one implementation.
/// </summary>
public interface IExtractionReviewListingBuilder
{
    /// <summary>
    /// Convert an <see cref="ExtractionReview"/>'s captured data into a tracked
    /// (but unsaved) <see cref="BoatListing"/>. Returns null if the capture has
    /// no <c>ExtractedDataJson</c>. Caller is responsible for the surrounding
    /// SaveChangesAsync.
    /// </summary>
    Task<BoatListing?> CreateListingFromExtractionAsync(ExtractionReview review);

    /// <summary>
    /// Apply moderator field corrections to a tracked listing. Reflection-set
    /// with a whitelist of allowed field names (see
    /// <see cref="ExtractionReviewMapping.AllowedCorrectionFields"/>).
    /// </summary>
    void ApplyFieldCorrectionsToListing(BoatListing listing, List<FieldCorrectionDto> corrections);

    /// <summary>
    /// Best-effort fixture promotion. Creates a PromotedFixture row in Pending
    /// state and enqueues <c>FixturePromotionJob</c>. Swallows all exceptions —
    /// promotion never blocks the approval flow.
    /// </summary>
    Task TryEnqueueFixturePromotionAsync(ExtractionReview review, BoatListing listing, int userId);

    /// <summary>
    /// Broadcast a newly-approved listing via SignalR <see cref="Hubs.ScraperHub"/>.
    /// </summary>
    Task BroadcastNewListingAsync(BoatListing listing);
}
