using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Images;

/// <summary>
/// Write-side surface for listing-image processing — download / store /
/// upload. Lifted from the god <c>IImageManager</c> as part of the T-0688
/// image-trio split.
/// </summary>
public interface IListingImageProcessingManager
{
    Task<ImageProcessingResponse> ProcessListingImagesAsync(int listingId, CancellationToken cancellationToken = default);
    Task<BulkProcessImagesResponse> BulkProcessImagesAsync(List<int> listingIds, int? maxConcurrent);
    Task UploadImagesAsync(int listingId, List<IFormFile> images, string userId);
}
