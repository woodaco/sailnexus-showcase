using Microsoft.AspNetCore.SignalR;
using SailNexus.Constants;
using SailNexus.DTOs.Scrapers;
using SailNexus.Hubs;
using SailNexus.Models.Extractions;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Services.Extraction;

public sealed class ExtractionReviewWriter : IExtractionReviewWriter
{
    private readonly IExtractionReviewRepository _reviewRepo;
    private readonly IHubContext<ScraperHub> _scraperHubContext;
    private readonly ILogger<ExtractionReviewWriter> _logger;

    public ExtractionReviewWriter(
        IExtractionReviewRepository reviewRepo,
        IHubContext<ScraperHub> scraperHubContext,
        ILogger<ExtractionReviewWriter> logger)
    {
        _reviewRepo = reviewRepo ?? throw new ArgumentNullException(nameof(reviewRepo));
        _scraperHubContext = scraperHubContext ?? throw new ArgumentNullException(nameof(scraperHubContext));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<ExtractionReviewDto> CreateReviewAsync(int extractionCaptureId, double qualityScore, string qualityLevel, string? flaggedFieldsJson = null)
    {
        // IDEMPOTENCY: Check if review already exists for this capture
        var existingReview = await _reviewRepo.GetByCaptureIdAsync(extractionCaptureId);

        if (existingReview != null)
        {
            _logger.LogInformation("Returning existing review {ReviewId} for capture {CaptureId}",
                existingReview.Id, extractionCaptureId);
            return ExtractionReviewMapping.MapToDto(existingReview, _logger);
        }

        var review = new ExtractionReview
        {
            ExtractionCaptureId = extractionCaptureId,
            Status = ReviewStatus.Pending,
            QualityScore = qualityScore,
            QualityLevel = qualityLevel,
            FlaggedFieldsJson = flaggedFieldsJson,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        var created = await _reviewRepo.CreateAsync(review);

        _logger.LogInformation("Created extraction review {ReviewId} for capture {CaptureId}", created.Id, extractionCaptureId);

        // Emit SignalR event for review created
        try
        {
            await _scraperHubContext.Clients.All.SendAsync(SignalRMethods.Scraper.ReviewCreated, new
            {
                reviewId = created.Id,
                captureId = created.ExtractionCaptureId,
                qualityScore = created.QualityScore,
                qualityLevel = created.QualityLevel,
                createdAt = created.CreatedAt
            });
            _logger.LogDebug("Emitted ReviewCreated SignalR event for review {ReviewId}", created.Id);
        }
        catch (Exception hubEx)
        {
            _logger.LogWarning(hubEx, "Failed to emit ReviewCreated SignalR event for review {ReviewId}", created.Id);
        }

        return ExtractionReviewMapping.MapToDto(created, _logger);
    }

    public async Task<(bool ShouldAutoApprove, string Reason)> ShouldAutoApproveAsync(int extractionCaptureId)
    {
        var capture = await _reviewRepo.GetExtractionCaptureWithConfigAsync(extractionCaptureId);

        if (capture == null)
            return (false, "Capture not found");

        var config = capture.ScraperConfiguration;
        if (config == null)
            return (false, "No scraper configuration");

        if (config.RequireHumanReviewAlways)
            return (false, "Human review always required for this source");

        if (!config.AutoApproveEnabled)
            return (false, "Auto-approve not enabled for this source");

        if (capture.QualityScore < config.AutoApproveMinQuality)
            return (false, $"Quality score {capture.QualityScore:P0} below threshold {config.AutoApproveMinQuality:P0}");

        // Could add more checks here (e.g., confidence scores, specific field validation)

        return (true, "Quality meets auto-approve threshold");
    }

    public async Task<ExtractionReviewDto?> ProcessAutoApprovalAsync(int extractionCaptureId, double qualityScore, string qualityLevel, string? flaggedFieldsJson = null)
    {
        var (shouldAutoApprove, reason) = await ShouldAutoApproveAsync(extractionCaptureId);

        var review = await CreateReviewAsync(extractionCaptureId, qualityScore, qualityLevel, flaggedFieldsJson);

        if (shouldAutoApprove)
        {
            var entity = await _reviewRepo.GetByIdWithRelationsAsync(review.Id);

            if (entity != null)
            {
                entity.Status = ReviewStatus.AutoApproved;
                entity.AutoApproved = true;
                entity.ReviewNotes = reason;
                entity.ReviewedAt = DateTime.UtcNow;
                entity.UpdatedAt = DateTime.UtcNow;

                await _reviewRepo.SaveChangesAsync();
                _logger.LogInformation("Auto-approved review {ReviewId}: {Reason}", review.Id, reason);

                return ExtractionReviewMapping.MapToDto(entity, _logger);
            }
        }

        return review;
    }
}
