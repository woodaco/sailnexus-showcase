using SailNexus.DTOs.Boats;
using SailNexus.Managers.Abstract.Images;
using SailNexus.Repositories.Abstract;
using SailNexus.Services.Boats.ContentStorage;

namespace SailNexus.Managers.Concrete.Images;

/// <summary>
/// Implementation of <see cref="IListingImageQueryManager"/>. Lifted from
/// <c>ImageManager.Listings.cs</c> and <c>ImageManager.Boats.cs</c>
/// (GetImageStatsAsync) as part of T-0688.
/// </summary>
public sealed class ListingImageQueryManager : IListingImageQueryManager
{
    private readonly IImageRepository _imageRepository;
    private readonly IContentAddressablePaths _imagePaths;
    private readonly IContentAddressableImageAdmin _imageAdmin;

    public ListingImageQueryManager(
        IImageRepository imageRepository,
        IContentAddressablePaths imagePaths,
        IContentAddressableImageAdmin imageAdmin)
    {
        _imageRepository = imageRepository;
        _imagePaths = imagePaths;
        _imageAdmin = imageAdmin;
    }

    public async Task<ListingImagesResponse> GetListingImagesAsync(int listingId)
    {
        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null) throw new ArgumentException("Listing not found");

        var imageResponses = new List<ListingImageResponse>();
        foreach (var image in listing.Images.Where(img => img.IsActive && string.IsNullOrEmpty(img.StorageError)))
        {
            var isStored = image.IsStored && !string.IsNullOrEmpty(image.ContentHash);
            var primaryUrl = isStored
                ? _imagePaths.GetImageUrl(image.ContentHash!, "original")
                : image.Url;

            var imageResponse = new ListingImageResponse
            {
                Id = image.Id,
                Url = primaryUrl,
                AltText = image.AltText,
                Width = image.Width,
                Height = image.Height,
                SizeInBytes = image.SizeInBytes,
                IsPrimary = image.IsPrimary,
                DisplayOrder = image.DisplayOrder,
                LastUpdatedDate = image.LastUpdatedDate ?? image.CreatedDate
            };

            if (isStored)
            {
                imageResponse.ProcessedSizes = new ProcessedImageUrlsResponse
                {
                    Thumbnail = _imagePaths.GetImageUrl(image.ContentHash!, "thumbnail"),
                    Small = _imagePaths.GetImageUrl(image.ContentHash!, "small"),
                    Medium = _imagePaths.GetImageUrl(image.ContentHash!, "medium"),
                    Large = _imagePaths.GetImageUrl(image.ContentHash!, "large"),
                    Original = _imagePaths.GetImageUrl(image.ContentHash!, "original")
                };
            }
            else
            {
                imageResponse.ProcessedSizes = new ProcessedImageUrlsResponse
                {
                    Thumbnail = image.Url,
                    Small = image.Url,
                    Medium = image.Url,
                    Large = image.Url,
                    Original = image.Url
                };
            }

            imageResponses.Add(imageResponse);
        }

        return new ListingImagesResponse
        {
            ListingId = listingId,
            Images = imageResponses.OrderBy(img => img.DisplayOrder).ToList(),
            TotalImages = imageResponses.Count
        };
    }

    public async Task<ImageProcessingStatusResponse> GetImageProcessingStatusAsync(int listingId)
    {
        var listing = await _imageRepository.GetListingWithImagesAsync(listingId);
        if (listing == null) throw new ArgumentException("Listing not found");

        var activeImages = listing.Images.Where(img => img.IsActive).ToList();
        var totalImages = activeImages.Count;
        var storedImages = activeImages.Count(img => img.IsStored);

        return new ImageProcessingStatusResponse
        {
            ListingId = listingId,
            TotalImages = totalImages,
            DownloadedImages = storedImages,
            ProcessedImages = storedImages,
            IsFullyProcessed = totalImages > 0 && storedImages == totalImages,
            ProcessingProgress = totalImages > 0 ? (double)storedImages / totalImages * 100 : 0
        };
    }

    public async Task<ImageStatsResponse> GetImageStatsAsync()
    {
        var totalImages = await _imageRepository.GetTotalImageCountAsync();
        var storedImages = await _imageRepository.GetStoredImageCountAsync();
        var totalSizeBytes = await _imageRepository.GetTotalImageSizeInBytesAsync();
        _ = totalSizeBytes; // Preserved for behavioural parity — old code reads the value into a local before overriding with storage stats.

        var storageStats = await _imageAdmin.GetStorageStatsAsync();

        return new ImageStatsResponse
        {
            TotalImages = totalImages,
            DownloadedImages = storedImages,
            ProcessedImages = storedImages,
            TotalSizeBytes = storageStats.TotalSizeBytes,
            DownloadProgress = totalImages > 0 ? (double)storedImages / totalImages * 100 : 0,
            ProcessingProgress = totalImages > 0 ? (double)storedImages / totalImages * 100 : 0
        };
    }
}
