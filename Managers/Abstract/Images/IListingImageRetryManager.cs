using SailNexus.DTOs.Boats;

namespace SailNexus.Managers.Abstract.Images;

/// <summary>
/// Failed-image retry surface. Lifted from the god <c>IImageManager</c>
/// as part of the T-0688 image-trio split.
/// </summary>
public interface IListingImageRetryManager
{
    Task<ImageRetryResponse> RetryFailedImagesAsync(CancellationToken cancellationToken = default);
    Task<ImageRetryResponse> RetryFailedListingImagesAsync(int listingId, CancellationToken cancellationToken = default);
}
