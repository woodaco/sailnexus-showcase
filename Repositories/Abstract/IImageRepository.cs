using SailNexus.Models.Boats;
using SailNexus.Models.Listings;

namespace SailNexus.Repositories.Abstract;

/// <summary>
/// Combined repository for <see cref="BoatImage"/> (via inheritance) and
/// <see cref="ListingImage"/> (via the specialized methods below).
/// </summary>
public interface IImageRepository : IGenericRepository<BoatImage>
{
    // Listing images

    Task<BoatListing?> GetListingWithImagesAsync(int listingId, CancellationToken cancellationToken = default);

    Task<List<BoatListing>> GetListingsWithImagesAsync(List<int> listingIds, CancellationToken cancellationToken = default);

    Task<int> GetTotalImageCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Count of images with local paths.</summary>
    Task<int> GetDownloadedImageCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Count of images using content-addressable storage.</summary>
    Task<int> GetStoredImageCountAsync(CancellationToken cancellationToken = default);

    Task<ListingImage> AddListingImageAsync(ListingImage image, CancellationToken cancellationToken = default);

    new Task SaveChangesAsync(CancellationToken cancellationToken = default);

    Task<long> GetTotalImageSizeInBytesAsync(CancellationToken cancellationToken = default);

    Task<ListingImage> CreateImageAsync(ListingImage image, CancellationToken cancellationToken = default);

    /// <summary>Ordered by primary status and display order.</summary>
    Task<List<ListingImage>> GetImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default);

    /// <summary>Returns the image only when it exists and is active.</summary>
    Task<ListingImage?> GetImageByIdAsync(int imageId, CancellationToken cancellationToken = default);

    Task<ListingImage> UpdateImageAsync(ListingImage image, CancellationToken cancellationToken = default);

    /// <summary>Soft delete — sets the image inactive.</summary>
    Task<bool> DeleteImageAsync(int imageId, CancellationToken cancellationToken = default);

    Task<bool> DeleteImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default);

    Task<bool> ImageExistsAsync(string url, int listingId, CancellationToken cancellationToken = default);

    Task<List<ListingImage>> GetPrimaryImagesAsync(List<int> listingIds, CancellationToken cancellationToken = default);

    Task<int> GetImageCountByListingIdAsync(int listingId, CancellationToken cancellationToken = default);

    // Boat images

    Task<Boat?> GetBoatWithImagesAsync(int boatId, CancellationToken cancellationToken = default);

    Task<List<Boat>> GetBoatsWithImagesAsync(List<int> boatIds, CancellationToken cancellationToken = default);

    Task<List<BoatImage>> GetImagesByBoatIdAsync(int boatId, CancellationToken cancellationToken = default);

    Task<bool> DeleteImagesByBoatIdAsync(int boatId, CancellationToken cancellationToken = default);

    Task<bool> BoatImageExistsAsync(string url, int boatId);

    Task<List<BoatImage>> GetPrimaryBoatImagesAsync(List<int> boatIds);

    Task<int> GetImageCountByBoatIdAsync(int boatId);

    Task<int> GetTotalBoatImageCountAsync();

    Task<int> GetDownloadedBoatImageCountAsync();

    Task<long> GetTotalBoatImageSizeInBytesAsync(CancellationToken cancellationToken = default);

    /// <summary>Listing images that have a storage error (failed downloads).</summary>
    Task<List<ListingImage>> GetFailedListingImagesAsync(CancellationToken cancellationToken = default);

    Task<List<ListingImage>> GetFailedListingImagesByListingIdAsync(int listingId, CancellationToken cancellationToken = default);
}
