using Hangfire;
using SailNexus.DTOs.Boats;
using SailNexus.Jobs;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Repositories.Abstract;

namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Implementation of <see cref="IListingImageRetryManager"/>. Lifted from
/// <c>ImageManager.Boats.cs</c> (retry helpers live in the listing
/// retry-flow, not boat) as part of T-0688.
/// </summary>
public sealed class ListingImageRetryManager : IListingImageRetryManager
{
    private readonly IImageRepository _imageRepository;
    private readonly IBackgroundJobClient _backgroundJobClient;
    private readonly ILogger<ListingImageRetryManager> _logger;

    public ListingImageRetryManager(
        IImageRepository imageRepository,
        IBackgroundJobClient backgroundJobClient,
        ILogger<ListingImageRetryManager> logger)
    {
        _imageRepository = imageRepository;
        _backgroundJobClient = backgroundJobClient;
        _logger = logger;
    }

    public async Task<ImageRetryResponse> RetryFailedImagesAsync(CancellationToken cancellationToken = default)
    {
        var failedImages = await _imageRepository.GetFailedListingImagesAsync();

        if (!failedImages.Any())
        {
            return new ImageRetryResponse
            {
                ImagesCleared = 0,
                ListingsQueued = 0,
                Message = "No failed images found"
            };
        }

        foreach (var image in failedImages)
        {
            image.StorageError = null;
            image.LastUpdatedDate = DateTime.UtcNow;
        }

        await _imageRepository.SaveChangesAsync(cancellationToken);

        var listingIds = failedImages.Select(img => img.BoatListingId).Distinct().ToList();
        foreach (var listingId in listingIds)
        {
            _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
                job => job.ProcessListingImagesAsync(listingId));
        }

        _logger.LogInformation("Retry failed images: cleared {ImagesCleared} errors, queued {ListingsQueued} listings",
            failedImages.Count, listingIds.Count);

        return new ImageRetryResponse
        {
            ImagesCleared = failedImages.Count,
            ListingsQueued = listingIds.Count,
            Message = $"Cleared {failedImages.Count} errors and queued {listingIds.Count} listings for reprocessing"
        };
    }

    public async Task<ImageRetryResponse> RetryFailedListingImagesAsync(int listingId, CancellationToken cancellationToken = default)
    {
        var failedImages = await _imageRepository.GetFailedListingImagesByListingIdAsync(listingId);

        if (!failedImages.Any())
        {
            return new ImageRetryResponse
            {
                ImagesCleared = 0,
                ListingsQueued = 0,
                Message = $"No failed images found for listing {listingId}"
            };
        }

        foreach (var image in failedImages)
        {
            image.StorageError = null;
            image.LastUpdatedDate = DateTime.UtcNow;
        }

        await _imageRepository.SaveChangesAsync(cancellationToken);

        _backgroundJobClient.Enqueue<ListingImageProcessingJob>(
            job => job.ProcessListingImagesAsync(listingId));

        _logger.LogInformation("Retry failed images for listing {ListingId}: cleared {ImagesCleared} errors",
            listingId, failedImages.Count);

        return new ImageRetryResponse
        {
            ImagesCleared = failedImages.Count,
            ListingsQueued = 1,
            Message = $"Cleared {failedImages.Count} errors and queued listing {listingId} for reprocessing"
        };
    }
}
