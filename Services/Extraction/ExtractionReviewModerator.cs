using Hangfire;
using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Jobs;
using SailNexus.Models.Catalog;
using SailNexus.Models.Extractions;
using SailNexus.Models.Listings;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.DomainEvents;
using System.Text.Json;

namespace SailNexus.Services.Extraction;

public sealed class ExtractionReviewModerator : IExtractionReviewModerator
{
    private readonly IExtractionReviewRepository _reviewRepo;
    private readonly IExtractionReviewListingBuilder _listingBuilder;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IHubContext<ScraperHub> _scraperHubContext;
    private readonly ICatalogDomainEventPublisher _domainEvents;
    private readonly IOutboxNotifier _outboxNotifier;
    private readonly Services.Boats.IListingAnalysisOrchestrator _analysisOrchestrator;
    private readonly UrlClassification.IUrlPatternLearningService? _urlPatternLearning;
    private readonly ILogger<ExtractionReviewModerator> _logger;

    public ExtractionReviewModerator(
        IExtractionReviewRepository reviewRepo,
        IExtractionReviewListingBuilder listingBuilder,
        IBackgroundJobClient backgroundJobClient,
        IHubContext<ScraperHub> scraperHubContext,
        ICatalogDomainEventPublisher domainEvents,
        IOutboxNotifier outboxNotifier,
        Services.Boats.IListingAnalysisOrchestrator analysisOrchestrator,
        ILogger<ExtractionReviewModerator> logger,
        UrlClassification.IUrlPatternLearningService? urlPatternLearning = null)
    {
        _reviewRepo = reviewRepo ?? throw new ArgumentNullException(nameof(reviewRepo));
        _listingBuilder = listingBuilder ?? throw new ArgumentNullException(nameof(listingBuilder));
        _backgroundJobClient = backgroundJobClient ?? throw new ArgumentNullException(nameof(backgroundJobClient));
        _scraperHubContext = scraperHubContext ?? throw new ArgumentNullException(nameof(scraperHubContext));
        _domainEvents = domainEvents ?? throw new ArgumentNullException(nameof(domainEvents));
        _outboxNotifier = outboxNotifier ?? throw new ArgumentNullException(nameof(outboxNotifier));
        _analysisOrchestrator = analysisOrchestrator ?? throw new ArgumentNullException(nameof(analysisOrchestrator));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _urlPatternLearning = urlPatternLearning; // Optional — null-safe usage in Approve/Reject
    }

    public async Task<ExtractionReviewDto> ApproveAsync(int reviewId, int userId, ApproveExtractionRequest request)
    {
        var review = await _reviewRepo.GetByIdWithRelationsAsync(reviewId);

        if (review == null)
            throw new KeyNotFoundException($"Review {reviewId} not found");

        BoatListing? newListing = null;

        // If no BoatListing exists, create one from the extraction data
        if (review.BoatListing == null)
        {
            _logger.LogInformation("Review {ReviewId} has no associated BoatListing - creating one from extraction data", reviewId);

            newListing = await _listingBuilder.CreateListingFromExtractionAsync(review);
            if (newListing == null)
            {
                throw new InvalidOperationException($"Review {reviewId} has no extraction data to create a listing from");
            }

            // CRITICAL: Do NOT set review.BoatListing = newListing here!
            // This would cause EF tracking conflicts. We set the FK AFTER save.
        }

        review.Status = ReviewStatus.Approved;
        review.ReviewedAt = DateTime.UtcNow;
        review.ReviewedByUserId = userId;
        review.ReviewNotes = request.ReviewNotes;
        review.UpdatedAt = DateTime.UtcNow;

        // V2 alert pipeline: track whether this is a re-activation of a
        // previously-inactive listing so we can emit ListingReturned after save.
        // See plan harmonic-singing-reef Section 2.1.
        var wasInactive = review.BoatListing != null
            && (!review.BoatListing.IsActive || review.BoatListing.IsDeleted);
        var hadCorrections = request.FieldCorrections != null && request.FieldCorrections.Any();

        // For existing listings, apply corrections directly
        if (review.BoatListing != null)
        {
            if (hadCorrections)
            {
                review.FieldCorrectionsJson = JsonSerializer.Serialize(request.FieldCorrections!);
                review.FieldsEditedCount = request.FieldCorrections!.Count;
                _listingBuilder.ApplyFieldCorrectionsToListing(review.BoatListing, request.FieldCorrections);
            }

            // Activate the existing listing
            review.BoatListing.IsActive = true;
            review.BoatListing.LastUpdatedDate = DateTime.UtcNow;

            // Stage domain events for existing-listing branch — committed by
            // the SaveChangesAsync below (atomic with the listing mutation).
            if (wasInactive)
            {
                _domainEvents.Stage(
                    CatalogEventType.ListingReturned,
                    boatListingId: review.BoatListing.Id,
                    payloadJson: JsonSerializer.Serialize(new
                    {
                        approvedViaReviewId = reviewId,
                        approvedByUserId = userId
                    }));
            }
            if (hadCorrections)
            {
                _domainEvents.Stage(
                    CatalogEventType.ListingUpdated,
                    boatListingId: review.BoatListing.Id,
                    payloadJson: JsonSerializer.Serialize(new
                    {
                        changedFields = request.FieldCorrections!.Select(fc => fc.FieldName).ToArray(),
                        source = "review_approval",
                        reviewId
                    }));
            }
        }
        // For new listings, apply corrections to the new listing
        else if (newListing != null)
        {
            if (hadCorrections)
            {
                review.FieldCorrectionsJson = JsonSerializer.Serialize(request.FieldCorrections!);
                review.FieldsEditedCount = request.FieldCorrections!.Count;
                _listingBuilder.ApplyFieldCorrectionsToListing(newListing, request.FieldCorrections);
            }

            // Listing is already set as active in CreateListingFromExtractionAsync
            // ListingCreated event is staged AFTER the first save below, once
            // newListing.Id is assigned.
        }

        // SINGLE SaveChangesAsync for all changes (review status + listing if new)
        await _reviewRepo.SaveChangesAsync();

        // Wake the matcher for the existing-listing branch. The new-listing
        // branch has a second save below (after FK assignment) that will also
        // KickDrain. KickDrain is idempotent and cheap (single signal set),
        // so double-signaling is harmless.
        if (review.BoatListing != null)
            _outboxNotifier.KickDrain();

        // AFTER SAVE: Now listing.Id is assigned if it was a new listing
        if (newListing != null)
        {
            // Set the FK now that listing has an Id
            review.BoatListingId = newListing.Id;

            // V2 alert pipeline: stage ListingCreated now that we have the Id.
            // The second SaveChangesAsync below commits the FK update + this
            // event atomically. See plan harmonic-singing-reef Section 2.1.
            _domainEvents.Stage(
                CatalogEventType.ListingCreated,
                boatListingId: newListing.Id,
                payloadJson: JsonSerializer.Serialize(new
                {
                    title = newListing.Title,
                    price = newListing.Price,
                    currency = newListing.Currency,
                    year = newListing.Year,
                    make = newListing.Make,
                    model = newListing.Model,
                    lengthOverall = newListing.LengthOverall,
                    source = newListing.Source,
                    dealScore = newListing.DealScore,
                    marketPosition = newListing.MarketPosition?.ToString()
                }));

            // Save the FK update (and the staged ListingCreated event)
            await _reviewRepo.SaveChangesAsync();

            // Wake the matcher so it picks this event up without waiting for
            // its next polling tick — matches the latency characteristic of
            // the legacy ProcessImmediatePriceChangeAsync fast path.
            _outboxNotifier.KickDrain();

            _logger.LogInformation("Created BoatListing {ListingId} - {Title} from extraction capture {CaptureId}",
                newListing.Id, newListing.Title, review.ExtractionCaptureId);

            // Enqueue background jobs AFTER save (they need listing.Id)
            if (newListing.Images != null && newListing.Images.Any())
            {
                _logger.LogInformation("Enqueueing image processing for listing {ListingId} with {ImageCount} images",
                    newListing.Id, newListing.Images.Count);
                _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
                    job => job.ProcessListingImagesAsync(newListing.Id));
            }

            // Broadcast the new listing via SignalR (external communication)
            await _listingBuilder.BroadcastNewListingAsync(newListing);

            // Enqueue auto-enrichment for the new listing
            // Note: IJobCancellationToken is injected by Hangfire at runtime; null is a placeholder
            _backgroundJobClient.Enqueue<AutoEnrichmentBackgroundJob>(
                job => job.RunEnrichmentPipelineAsync(newListing.Id, null!));

            // Enqueue comprehensive AI analysis (orchestrator dedupes if a
            // run is already queued/in-flight). Low priority — page-load
            // requests trump background warmup.
            try
            {
                await _analysisOrchestrator.RequestAnalysisAsync(
                    newListing.Id,
                    DTOs.Boats.Analysis.AnalysisReason.NewListing,
                    requestingAspNetUserId: null,
                    DTOs.Boats.Analysis.AnalysisPriority.Low);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex,
                    "Failed to enqueue AI analysis for new listing {ListingId}", newListing.Id);
            }
        }

        _logger.LogInformation("Approved review {ReviewId}, listing {ListingId}", reviewId, review.BoatListingId);

        // URL pattern learning feedback loop — record that the source URL of
        // this extraction was a genuine boat detail page. This strengthens
        // the URL template's score/category in the pattern cache so future
        // crawls of the same site short-circuit LLM scoring for matching URLs.
        if (_urlPatternLearning != null)
        {
            var sourceUrl = review.ExtractionCapture?.SourceUrl;
            if (!string.IsNullOrEmpty(sourceUrl))
            {
                try
                {
                    await _urlPatternLearning.RecordPositiveOutcomeAsync(
                        sourceUrl,
                        source: $"extraction_review_approve_{reviewId}");
                    _logger.LogDebug(
                        "URL pattern positive outcome recorded for review {ReviewId} source URL {Url}",
                        reviewId, sourceUrl);
                }
                catch (Exception patternEx)
                {
                    // Never block an approval on pattern learning failure.
                    _logger.LogWarning(
                        patternEx,
                        "URL pattern learning failed for review {ReviewId} source URL {Url}",
                        reviewId, sourceUrl);
                }
            }
        }

        // Fixture promotion — opt-in via request.PromoteToFixture. Runs AFTER
        // all saves so we know the listing has a real Id. A failure here never
        // blocks approval; it just means no fixture row is created.
        if (request.PromoteToFixture == true)
        {
            var listingForFixture = newListing ?? review.BoatListing;
            if (listingForFixture != null && listingForFixture.Id > 0)
            {
                await _listingBuilder.TryEnqueueFixturePromotionAsync(review, listingForFixture, userId);
            }
        }

        // Emit SignalR event for review approved
        try
        {
            await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ReviewApproved, new
            {
                reviewId = reviewId,
                listingId = newListing?.Id ?? review.BoatListingId,
                approvedBy = userId,
                approvedAt = DateTime.UtcNow
            });
            _logger.LogDebug("Emitted ReviewApproved SignalR event for review {ReviewId}", reviewId);
        }
        catch (Exception hubEx)
        {
            _logger.LogWarning(hubEx, "Failed to emit ReviewApproved SignalR event for review {ReviewId}", reviewId);
        }

        return ExtractionReviewMapping.MapToDto(review, _logger);
    }

    public async Task<ExtractionReviewDto> RejectAsync(int reviewId, int userId, RejectExtractionRequest request)
    {
        var review = await _reviewRepo.GetByIdWithRelationsAsync(reviewId);

        if (review == null)
            throw new KeyNotFoundException($"Review {reviewId} not found");

        review.Status = ReviewStatus.Rejected;
        review.ReviewedAt = DateTime.UtcNow;
        review.ReviewedByUserId = userId;
        review.ReviewNotes = request.ReviewNotes;
        review.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(request.RejectionCategory))
        {
            review.RejectionCategory = request.RejectionCategory;
        }

        if (request.AffectedFields != null && request.AffectedFields.Count > 0)
        {
            review.AffectedFieldsJson = JsonSerializer.Serialize(request.AffectedFields);
        }

        await _reviewRepo.SaveChangesAsync();

        _logger.LogInformation(
            "Rejected extraction review {ReviewId} by user {UserId}. Category: {Category}, Affected Fields: {Fields}",
            reviewId, userId,
            request.RejectionCategory ?? "unspecified",
            request.AffectedFields != null ? string.Join(", ", request.AffectedFields) : "none");

        // Enqueue adaptive learning feedback processing (external job queue - appropriate for service)
        _backgroundJobClient.Enqueue<ExtractionFeedbackLearningJob>(
            job => job.ProcessRejectionFeedbackAsync(reviewId));

        // URL pattern learning feedback loop — only "not_a_listing" rejections
        // affect URL ranking. Other categories (parsing_error, wrong_currency,
        // low_quality_data, wrong_field_value, wrong_element, missing_data) are
        // page-structure extraction problems, NOT URL-classification problems.
        // Demoting a URL template because the LLM mis-extracted a price field
        // would be a category error.
        if (_urlPatternLearning != null
            && string.Equals(request.RejectionCategory, "not_a_listing", StringComparison.OrdinalIgnoreCase))
        {
            var sourceUrl = review.ExtractionCapture?.SourceUrl;
            if (!string.IsNullOrEmpty(sourceUrl))
            {
                try
                {
                    await _urlPatternLearning.RecordNegativeOutcomeAsync(
                        sourceUrl,
                        source: $"extraction_review_reject_not_a_listing_{reviewId}");
                    _logger.LogDebug(
                        "URL pattern negative outcome recorded for review {ReviewId} source URL {Url}",
                        reviewId, sourceUrl);
                }
                catch (Exception patternEx)
                {
                    _logger.LogWarning(
                        patternEx,
                        "URL pattern learning failed for rejection of review {ReviewId} source URL {Url}",
                        reviewId, sourceUrl);
                }
            }
        }

        // Emit SignalR event for review rejected
        try
        {
            await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ReviewRejected, new
            {
                reviewId = reviewId,
                rejectedBy = userId,
                reason = request.RejectionCategory ?? request.ReviewNotes,
                rejectedAt = DateTime.UtcNow
            });
            _logger.LogDebug("Emitted ReviewRejected SignalR event for review {ReviewId}", reviewId);
        }
        catch (Exception hubEx)
        {
            _logger.LogWarning(hubEx, "Failed to emit ReviewRejected SignalR event for review {ReviewId}", reviewId);
        }

        return ExtractionReviewMapping.MapToDto(review, _logger);
    }

    public async Task<ExtractionReviewDto> EditFieldsAsync(int reviewId, int userId, EditExtractionRequest request)
    {
        var review = await _reviewRepo.GetByIdWithRelationsAsync(reviewId);

        if (review == null)
            throw new KeyNotFoundException($"Review {reviewId} not found");

        review.FieldCorrectionsJson = JsonSerializer.Serialize(request.FieldCorrections);
        review.FieldsEditedCount = request.FieldCorrections.Count;
        review.Status = ReviewStatus.NeedsEdit;
        review.UpdatedAt = DateTime.UtcNow;

        await _reviewRepo.SaveChangesAsync();

        _logger.LogInformation("Edited fields for review {ReviewId}, {Count} corrections", reviewId, request.FieldCorrections.Count);

        return ExtractionReviewMapping.MapToDto(review, _logger);
    }
}
