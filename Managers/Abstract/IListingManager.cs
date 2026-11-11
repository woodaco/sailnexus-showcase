using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Models.Listings;

namespace SailNexus.Managers.Abstract;

public interface IListingManager
{
    // Search operations
    Task<PagedResult<BoatListing>> SearchListingsAsync(SearchRequest request, string? currentUserId = null, string? userIpAddress = null);

    // CRUD operations
    Task<BoatListing> CreateListingAsync(CreateListingRequest request, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default);
    Task<BoatListing> UpdateListingAsync(int id, UpdateListingRequest request, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default);
    Task<BoatListing> GetListingAsync(int id, string? currentUserId = null);
    Task<bool> DeleteListingAsync(int id, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default);

    // Image operations
    Task<List<ListingImage>> UploadListingImagesAsync(int listingId, List<byte[]> imageData, string userId, string? userIpAddress = null, CancellationToken cancellationToken = default);
}
