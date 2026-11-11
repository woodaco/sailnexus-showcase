using Hangfire;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.Listings;
using SailNexus.Services.Boats;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Jobs;

// Note: After images are stored, the ImageAnalysisJob should be enqueued to analyze them.
// This is done at the end of ProcessListingImagesAsync.

/// <summary>
/// Background job that processes images for boat listings using content-addressable storage:
/// 1. Downloads images from extracted URLs
/// 2. Stores using content hash (automatic deduplication)
/// 3. Updates ListingImage records with content hash and storage path
/// 4. Responsive sizes are generated on-demand when requested
/// </summary>
public class ListingImageProcessingJob
{
    private readonly SailboatNexusContext _context;
    private readonly IContentAddressableImageDownloader _imageStorage;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly IConfiguration _configuration;
    private readonly ILogger<ListingImageProcessingJob> _logger;

    public ListingImageProcessingJob(
        SailboatNexusContext context,
        IContentAddressableImageDownloader imageStorage,
        IBackgroundJobClient backgroundJobClient,
        IConfiguration configuration,
        ILogger<ListingImageProcessingJob> logger)
    {
        _context = context;
        _imageStorage = imageStorage;
        _backgroundJobClient = backgroundJobClient;
        _configuration = configuration;
        _logger = logger;
    }

    /// <summary>
    /// Process all images for a specific listing using content-addressable storage
    /// </summary>
    [AutomaticRetry(Attempts = 3, DelaysInSeconds = new[] { 30, 60, 120 })]
    [Queue("images")]
    public async Task ProcessListingImagesAsync(int listingId)
    {
        // Per-listing atomic cooldown claim: one UPDATE whose WHERE clause
        // gates on "never started or started outside the cooldown window."
        // SQL row-level locking guarantees only one concurrent worker sees
        // rowsAffected > 0 — the losers get 0 and skip cleanly. A separate
        // check + update would be a TOCTOU race.
        var cooldownCutoff = DateTime.UtcNow.AddMinutes(-10);
        var claimed = await _context.BoatListings
            .Where(b => b.Id == listingId
                        && (b.ImageProcessingStartedAt == null || b.ImageProcessingStartedAt < cooldownCutoff))
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.ImageProcessingStartedAt, DateTime.UtcNow));
        if (claimed == 0)
        {
            _logger.LogInformation(
                "📸 Skipping listing {ListingId} — another worker claimed image processing within the cooldown window",
                listingId);
            return;
        }

        _logger.LogInformation("📸 Starting image processing job for listing {ListingId}", listingId);

        try
        {
            // Load listing with images
            var listing = await _context.BoatListings
                .Include(l => l.Images)
                .FirstOrDefaultAsync(l => l.Id == listingId);

            if (listing == null)
            {
                _logger.LogWarning("Listing {ListingId} not found, skipping image processing", listingId);
                return;
            }

            // Get images that haven't been stored yet
            var imagesToProcess = listing.Images
                .Where(img => !img.IsStored && !string.IsNullOrEmpty(img.Url))
                .ToList();

            if (!imagesToProcess.Any())
            {
                _logger.LogInformation("Listing {ListingId} has no images to process (already stored or no URLs)", listingId);
                return;
            }

            _logger.LogInformation("📸 Processing {ImageCount} images for listing {ListingId} - {Title}",
                imagesToProcess.Count, listingId, listing.Title);

            int successCount = 0;
            int failCount = 0;
            int duplicateCount = 0;

            // Process each image using content-addressable storage
            foreach (var image in imagesToProcess)
            {
                try
                {
                    // Optimize CDN URLs for full resolution before downloading
                    var optimizedUrl = ImageUrlOptimizer.Optimize(image.Url);
                    var result = await _imageStorage.DownloadAndStoreAsync(optimizedUrl, listing.SourceUrl);

                    if (result.Success)
                    {
                        // Update the ListingImage record
                        image.ContentHash = result.ContentHash;
                        image.StoragePath = result.StoragePath;
                        image.IsStored = true;
                        image.SizeInBytes = result.SizeBytes;
                        image.Width = result.Width;
                        image.Height = result.Height;
                        image.FileFormat = result.FileFormat;
                        image.MimeType = result.MimeType;
                        image.ProcessedDate = DateTime.UtcNow;
                        image.LastUpdatedDate = DateTime.UtcNow;
                        image.StorageError = null;

                        if (result.IsDuplicate)
                        {
                            duplicateCount++;
                            _logger.LogDebug("📸 Image deduplicated: {Url} -> {Hash}", image.Url, result.ContentHash);
                        }
                        else
                        {
                            _logger.LogDebug("📸 Image stored: {Url} -> {Hash}", image.Url, result.ContentHash);
                        }

                        successCount++;
                    }
                    else
                    {
                        image.StorageError = result.Error;
                        image.LastUpdatedDate = DateTime.UtcNow;
                        failCount++;
                        _logger.LogWarning("📸 Failed to store image: {Url} - {Error}", image.Url, result.Error);
                    }
                }
                catch (Exception ex)
                {
                    image.StorageError = ex.Message;
                    image.LastUpdatedDate = DateTime.UtcNow;
                    failCount++;
                    _logger.LogWarning(ex, "📸 Exception processing image: {Url}", image.Url);
                }
            }

            // Save all changes
            await _context.SaveChangesAsync();

            // Update the main image URL to use content hash
            await UpdateMainImageUrlAsync(listing);

            _logger.LogInformation("📸 Image processing complete for listing {ListingId}: {Success} stored ({Dedup} deduped), {Failed} failed",
                listingId, successCount, duplicateCount, failCount);

            // Enqueue image analysis job if any images were stored and analysis is enabled
            if (successCount > 0)
            {
                var analysisEnabled = _configuration.GetValue<bool>("ImageAnalysis:Enabled", true);
                if (analysisEnabled)
                {
                    _backgroundJobClient.Enqueue<ImageAnalysisJob>(
                        job => job.AnalyzeListingImagesAsync(listingId));
                    _logger.LogInformation("📸 Enqueued image analysis job for listing {ListingId}", listingId);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing images for listing {ListingId}", listingId);
            throw; // Re-throw for Hangfire retry
        }
    }

    /// <summary>
    /// Update the listing's MainImageUrl to use the content hash URL.
    /// Uses ExecuteUpdateAsync to sidestep the RowVersion concurrency token —
    /// BoatSeeder and other writers may be touching this row in parallel.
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

        _logger.LogDebug("📸 Updated main image URL for listing {ListingId}: {Url}",
            listing.Id, newUrl);
    }

    /// <summary>
    /// Process images for multiple listings in batch
    /// </summary>
    [AutomaticRetry(Attempts = 2)]
    [Queue("images")]
    public async Task ProcessBatchImagesAsync(List<int> listingIds)
    {
        _logger.LogInformation("Starting batch image processing for {Count} listings", listingIds.Count);

        var successCount = 0;
        var failCount = 0;

        foreach (var listingId in listingIds)
        {
            try
            {
                await ProcessListingImagesAsync(listingId);
                successCount++;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to process images for listing {ListingId}, continuing with batch", listingId);
                failCount++;
                // Continue with other listings - don't fail entire batch
            }
        }

        _logger.LogInformation("Batch image processing completed: {Success} successful, {Failed} failed",
            successCount, failCount);
    }
}
