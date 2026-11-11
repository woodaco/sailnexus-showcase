using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Listings;
using SailNexus.Services.Integration;

namespace SailNexus.Jobs;

/// <summary>
/// Background job that analyzes boat listing images using vision LLM (LLaVA):
/// 1. Classifies images (Exterior, Interior, Cockpit, etc.)
/// 2. Scores image quality (0-100)
/// 3. Generates AI alt text for accessibility
/// 4. Auto-sets primary image and reorders by quality
///
/// Delegates shared vision service communication and result processing
/// to ImageAnalysisShared. See also BoatImageAnalysisJob for boat model images.
/// </summary>
public class ImageAnalysisJob
{
    private readonly SailboatNexusContext _context;
    private readonly IPythonScraperHttpClient _pythonClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ImageAnalysisJob> _logger;
    private readonly IServiceDiscoveryService _serviceDiscovery;

    public ImageAnalysisJob(
        SailboatNexusContext context,
        IPythonScraperHttpClient pythonClient,
        IConfiguration configuration,
        ILogger<ImageAnalysisJob> logger,
        IServiceDiscoveryService serviceDiscovery)
    {
        _context = context;
        _pythonClient = pythonClient;
        _configuration = configuration;
        _logger = logger;
        _serviceDiscovery = serviceDiscovery;
    }

    /// <summary>
    /// Analyze all images for a specific listing using vision LLM
    /// </summary>
    // Router owns retry/failover — the Python LlmRouter walks the full
    // worker list before returning a failure, so a Hangfire retry would
    // re-try a request the router has already fully exhausted.
    [AutomaticRetry(Attempts = 0)]
    [Queue("analysis")]
    public async Task AnalyzeListingImagesAsync(int listingId)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(AnalyzeListingImagesAsync));
            return;
        }

        var enabled = _configuration.GetValue<bool>("ImageAnalysis:Enabled", true);
        if (!enabled)
        {
            _logger.LogDebug("Image analysis is disabled, skipping listing {ListingId}", listingId);
            return;
        }

        _logger.LogInformation("Starting image analysis for listing {ListingId}", listingId);

        try
        {
            var listing = await _context.BoatListings
                .Include(l => l.Images)
                .FirstOrDefaultAsync(l => l.Id == listingId);

            if (listing == null)
            {
                _logger.LogWarning("Listing {ListingId} not found, skipping analysis", listingId);
                return;
            }

            var imagesToAnalyze = listing.Images
                .Where(img => img.IsStored &&
                              !img.IsAnalyzed &&
                              !string.IsNullOrEmpty(img.ContentHash))
                .ToList();

            if (!imagesToAnalyze.Any())
            {
                _logger.LogInformation("Listing {ListingId} has no images to analyze", listingId);
                return;
            }

            _logger.LogInformation("Analyzing {ImageCount} images for listing {ListingId} - {Title}",
                imagesToAnalyze.Count, listingId, listing.Title);

            var imageRequests = imagesToAnalyze.Select(img => new ImageAnalysisShared.ImageRequest
            {
                Url = img.ContentUrl ?? img.Url,
                ContentHash = img.ContentHash
            }).ToList();

            var analysisResults = await ImageAnalysisShared.CallVisionServiceAsync(
                _pythonClient, _configuration, _logger, listingId, "listing", imageRequests);

            if (analysisResults == null || !analysisResults.Success)
            {
                _logger.LogWarning("Vision analysis failed for listing {ListingId}: {Error}",
                    listingId, analysisResults?.Error ?? "Unknown error");
                return;
            }

            var (successCount, bestPrimaryIndex) = ImageAnalysisShared.ApplyAnalysisResults(
                analysisResults.Results ?? new List<ImageAnalysisShared.ImageAnalysisResult>(),
                imagesToAnalyze,
                (image, result) =>
                {
                    image.ImageType = result.ImageType;
                    image.QualityScore = result.QualityScore;
                    image.AiGeneratedAltText = result.Description;
                    image.IsPrimaryCandidate = result.IsPrimaryCandidate;
                    image.AnalysisConfidence = result.Confidence;
                    image.FocalPointX = result.FocalPointX;
                    image.FocalPointY = result.FocalPointY;
                    image.IsAnalyzed = true;
                    image.AnalyzedDate = DateTime.UtcNow;
                    image.LastUpdatedDate = DateTime.UtcNow;
                });

            var autoSetPrimary = _configuration.GetValue<bool>("ImageAnalysis:AutoSetPrimary", true);
            var autoReorder = _configuration.GetValue<bool>("ImageAnalysis:AutoReorderImages", true);

            if (autoSetPrimary && bestPrimaryIndex.HasValue)
            {
                SetPrimaryImage(listing, imagesToAnalyze[bestPrimaryIndex.Value]);
            }

            if (autoReorder)
            {
                ImageAnalysisShared.ReorderImagesByQualityAndType(
                    listing.Images.ToList(),
                    img => img.IsActive,
                    img => img.IsPrimary,
                    img => img.ImageType,
                    img => img.QualityScore,
                    (img, order) => img.DisplayOrder = order);
            }

            await _context.SaveChangesAsync();

            await UpdateMainImageUrlAsync(listing);

            _logger.LogInformation("Image analysis complete for listing {ListingId}: {Success}/{Total} analyzed",
                listingId, successCount, imagesToAnalyze.Count);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing images for listing {ListingId}", listingId);
            throw; // Re-throw for Hangfire retry
        }
    }

    /// <summary>
    /// Analyze images for multiple listings in batch
    /// </summary>
    [AutomaticRetry(Attempts = 1)]
    [Queue("analysis")]
    public async Task AnalyzeBatchImagesAsync(List<int> listingIds)
    {
        if (!_serviceDiscovery.IsServiceReadyCached("python-scraper"))
        {
            _logger.LogInformation("Skipping {Job}: python-scraper not ready", nameof(AnalyzeBatchImagesAsync));
            return;
        }

        _logger.LogInformation("Starting batch image analysis for {Count} listings", listingIds.Count);

        var successCount = 0;
        var failCount = 0;

        foreach (var listingId in listingIds)
        {
            try
            {
                await AnalyzeListingImagesAsync(listingId);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to analyze images for listing {ListingId}", listingId);
                failCount++;
            }
        }

        _logger.LogInformation("Batch image analysis completed: {Success} successful, {Failed} failed",
            successCount, failCount);
    }

    private void SetPrimaryImage(BoatListing listing, ListingImage newPrimary)
    {
        foreach (var img in listing.Images.Where(i => i.IsPrimary))
        {
            img.IsPrimary = false;
        }

        newPrimary.IsPrimary = true;
        newPrimary.DisplayOrder = 0;

        _logger.LogInformation("Set primary image for listing {ListingId}: {ImageId} (type: {Type}, quality: {Quality})",
            listing.Id, newPrimary.Id, newPrimary.ImageType, newPrimary.QualityScore);
    }

    /// <summary>
    /// Update the listing's MainImageUrl to use the best image.
    /// Uses ExecuteUpdateAsync to sidestep the BoatListing.RowVersion
    /// concurrency token — BoatSeeder and other writers may be updating
    /// this row in parallel.
    /// </summary>
    private async Task UpdateMainImageUrlAsync(BoatListing listing)
    {
        var mainImage = listing.Images
            .Where(img => img.IsStored && !string.IsNullOrEmpty(img.ContentHash))
            .OrderBy(img => img.IsPrimary ? 0 : 1)
            .ThenBy(img => img.DisplayOrder)
            .FirstOrDefault();

        if (mainImage == null)
            return;

        var newUrl = $"/api/images/{mainImage.ContentHash}";
        await _context.BoatListings
            .Where(b => b.Id == listing.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.MainImageUrl, newUrl));
    }
}
