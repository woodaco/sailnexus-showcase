using Hangfire;
using SailNexus.DTOs.Boats;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Audit;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Implementation of <see cref="IListingImageAnalysisManager"/>. Lifted
/// from <c>ImageManager.Boats.cs</c> (listing-side analysis methods)
/// as part of T-0688.
/// </summary>
public sealed class ListingImageAnalysisManager : IListingImageAnalysisManager
{
    private readonly IImageRepository _imageRepository;
    private readonly IContentAddressablePaths _imagePaths;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IAuditTrailService _auditTrailService;
    private readonly ILogger<ListingImageAnalysisManager> _logger;

    public ListingImageAnalysisManager(
        IImageRepository imageRepository,
        IContentAddressablePaths imagePaths,
        IBackgroundJobClient backgroundJobClient,
        IAuditTrailService auditTrailService,
        ILogger<ListingImageAnalysisManager> logger)
    {
        _imageRepository = imageRepository;
        _imagePaths = imagePaths;
        _backgroundJobClient = backgroundJobClient;
        _auditTrailService = auditTrailService;
        _logger = logger;
    }

    public async Task<ImageAnalysisJobResponse> AnalyzeAndReorderImagesAsync(int listingId)
    {
        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null)
        {
            return new ImageAnalysisJobResponse
            {
                ListingId = listingId,
                IsQueued = false,
                Message = "Listing not found"
            };
        }

        var storedImages = listing.Images
            .Where(img => img.IsActive && img.IsStored && !string.IsNullOrEmpty(img.ContentHash))
            .ToList();

        var pendingAnalysis = storedImages.Count(img => !img.IsAnalyzed);
        var alreadyAnalyzed = storedImages.Count(img => img.IsAnalyzed);

        if (!storedImages.Any())
        {
            return new ImageAnalysisJobResponse
            {
                ListingId = listingId,
                IsQueued = false,
                ImagesPendingAnalysis = 0,
                ImagesAlreadyAnalyzed = 0,
                Message = "No stored images available for analysis"
            };
        }

        var jobId = _backgroundJobClient.Enqueue<ImageAnalysisJob>(
            job => job.AnalyzeListingImagesAsync(listingId));

        _logger.LogInformation("Enqueued image analysis job {JobId} for listing {ListingId}: {Pending} pending, {Analyzed} already analyzed",
            jobId, listingId, pendingAnalysis, alreadyAnalyzed);

        await _auditTrailService.LogActionAsync("ANALYZE_IMAGES", "BoatListing", listingId, "System", null,
            new { JobId = jobId, PendingImages = pendingAnalysis }, "Triggered image analysis");

        return new ImageAnalysisJobResponse
        {
            ListingId = listingId,
            JobId = jobId,
            IsQueued = true,
            ImagesPendingAnalysis = pendingAnalysis,
            ImagesAlreadyAnalyzed = alreadyAnalyzed,
            Message = pendingAnalysis > 0
                ? $"Analysis job queued for {pendingAnalysis} images"
                : "Re-analysis job queued (all images already analyzed)"
        };
    }

    public async Task<ImageAnalysisStatusResponse> GetImageAnalysisStatusAsync(int listingId)
    {
        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null) throw new ArgumentException("Listing not found");

        var activeImages = listing.Images.Where(img => img.IsActive && img.IsStored).ToList();
        var analyzedCount = activeImages.Count(img => img.IsAnalyzed);
        var primaryImage = activeImages.FirstOrDefault(img => img.IsPrimary);

        var imageInfos = activeImages
            .OrderBy(img => img.DisplayOrder)
            .Select(img => new ImageAnalysisInfo
            {
                Id = img.Id,
                Url = !string.IsNullOrEmpty(img.ContentHash)
                    ? _imagePaths.GetImageUrl(img.ContentHash, "original")
                    : img.Url,
                ContentHash = img.ContentHash,
                IsAnalyzed = img.IsAnalyzed,
                ImageType = img.ImageType,
                QualityScore = img.QualityScore,
                AiGeneratedAltText = img.AiGeneratedAltText,
                IsPrimary = img.IsPrimary,
                IsPrimaryCandidate = img.IsPrimaryCandidate,
                AnalysisConfidence = img.AnalysisConfidence,
                DisplayOrder = img.DisplayOrder,
                AnalyzedDate = img.AnalyzedDate
            })
            .ToList();

        return new ImageAnalysisStatusResponse
        {
            ListingId = listingId,
            TotalImages = activeImages.Count,
            AnalyzedImages = analyzedCount,
            PendingImages = activeImages.Count - analyzedCount,
            IsFullyAnalyzed = activeImages.Count > 0 && analyzedCount == activeImages.Count,
            AnalysisProgress = activeImages.Count > 0 ? (double)analyzedCount / activeImages.Count * 100 : 0,
            PrimaryImage = primaryImage != null ? imageInfos.FirstOrDefault(i => i.Id == primaryImage.Id) : null,
            Images = imageInfos
        };
    }
}
