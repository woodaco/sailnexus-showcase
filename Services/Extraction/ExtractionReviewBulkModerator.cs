using Hangfire;
using SailNexus.Jobs;
using SailNexus.Models.Extractions;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Extraction;

public sealed class ExtractionReviewBulkModerator : IExtractionReviewBulkModerator
{
    private readonly IExtractionReviewRepository _reviewRepo;
    private readonly IExtractionReviewListingBuilder _listingBuilder;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<ExtractionReviewBulkModerator> _logger;

    public ExtractionReviewBulkModerator(
        IExtractionReviewRepository reviewRepo,
        IExtractionReviewListingBuilder listingBuilder,
        IBackgroundJobClient backgroundJobClient,
        ILogger<ExtractionReviewBulkModerator> logger)
    {
        _reviewRepo = reviewRepo ?? throw new ArgumentNullException(nameof(reviewRepo));
        _listingBuilder = listingBuilder ?? throw new ArgumentNullException(nameof(listingBuilder));
        _backgroundJobClient = backgroundJobClient ?? throw new ArgumentNullException(nameof(backgroundJobClient));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<int> BulkApproveAsync(List<int> reviewIds, int userId, string? notes, bool promoteToFixtures = false)
    {
        var reviews = await _reviewRepo.GetByIdsWithRelationsAsync(reviewIds, ReviewStatus.Pending);

        int successCount = 0;

        // Track reviews that need FK updates after save (new listings)
        var reviewsWithNewListings = new List<(ExtractionReview Review, BoatListing Listing)>();

        foreach (var review in reviews)
        {
            try
            {
                // If no BoatListing exists, create one from the extraction data
                if (review.BoatListing == null)
                {
                    _logger.LogInformation("Bulk approve: Review {ReviewId} has no associated BoatListing - creating one", review.Id);

                    var listing = await _listingBuilder.CreateListingFromExtractionAsync(review);
                    if (listing == null)
                    {
                        _logger.LogWarning("Bulk approve: Skipping review {ReviewId} - could not create listing from extraction data", review.Id);
                        continue;
                    }

                    // CRITICAL: Do NOT set review.BoatListing = listing here!
                    // This would cause EF tracking conflicts. We set the FK AFTER save.
                    reviewsWithNewListings.Add((review, listing));

                    // Listing is already set as active in CreateListingFromExtractionAsync
                }
                else
                {
                    // Existing listing - activate directly
                    review.BoatListing.IsActive = true;
                    review.BoatListing.LastUpdatedDate = DateTime.UtcNow;
                }

                review.Status = ReviewStatus.Approved;
                review.ReviewedAt = DateTime.UtcNow;
                review.ReviewedByUserId = userId;
                review.ReviewNotes = notes;
                review.UpdatedAt = DateTime.UtcNow;

                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Bulk approve: Failed to approve review {ReviewId}", review.Id);
            }
        }

        // SINGLE SaveChangesAsync for all changes (review statuses + new listings)
        await _reviewRepo.SaveChangesAsync();

        // AFTER SAVE: Now set FKs for new listings and enqueue background jobs
        if (reviewsWithNewListings.Any())
        {
            foreach (var (review, listing) in reviewsWithNewListings)
            {
                // Set the FK now that listing has an Id
                review.BoatListingId = listing.Id;

                _logger.LogInformation("Bulk approve: Created BoatListing {ListingId} for review {ReviewId}",
                    listing.Id, review.Id);

                // Enqueue background jobs AFTER save (they need listing.Id)
                if (listing.Images != null && listing.Images.Any())
                {
                    _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
                        job => job.ProcessListingImagesAsync(listing.Id));
                }

                // Enqueue auto-enrichment
                // Note: IJobCancellationToken is injected by Hangfire at runtime; null is a placeholder
                _backgroundJobClient.Enqueue<AutoEnrichmentBackgroundJob>(
                    job => job.RunEnrichmentPipelineAsync(listing.Id, null!));
            }

            // Save the FK updates
            await _reviewRepo.SaveChangesAsync();
        }

        if (promoteToFixtures)
        {
            // Promote every approved review whose listing we know — both the
            // new-listing branch (via reviewsWithNewListings) and the
            // existing-listing branch (review.BoatListing already populated).
            foreach (var review in reviews.Where(r => r.Status == ReviewStatus.Approved))
            {
                var listing = review.BoatListing
                    ?? reviewsWithNewListings.FirstOrDefault(t => t.Review.Id == review.Id).Listing;
                if (listing != null && listing.Id > 0)
                {
                    await _listingBuilder.TryEnqueueFixturePromotionAsync(review, listing, userId);
                }
            }
        }

        _logger.LogInformation("Bulk approved {Count} reviews, activated listings", successCount);
        return successCount;
    }

    public async Task<int> BulkRejectAsync(List<int> reviewIds, int userId, string notes)
    {
        var reviews = await _reviewRepo.GetByIdsWithRelationsAsync(reviewIds, ReviewStatus.Pending);

        foreach (var review in reviews)
        {
            review.Status = ReviewStatus.Rejected;
            review.ReviewedAt = DateTime.UtcNow;
            review.ReviewedByUserId = userId;
            review.ReviewNotes = notes;
            review.UpdatedAt = DateTime.UtcNow;
        }

        await _reviewRepo.SaveChangesAsync();

        _logger.LogInformation("Bulk rejected {Count} extraction reviews by user {UserId}", reviews.Count, userId);

        return reviews.Count;
    }
}
