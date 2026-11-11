using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Images;

/// <summary>
/// Read-side surface for listing-image metadata. Lifted from the
/// god <c>IImageManager</c> as part of the T-0688 image-trio split.
/// </summary>
public interface IListingImageQueryManager
{
    Task<ListingImagesResponse> GetListingImagesAsync(int listingId);
    Task<ImageProcessingStatusResponse> GetImageProcessingStatusAsync(int listingId);
    Task<ImageStatsResponse> GetImageStatsAsync();
}
