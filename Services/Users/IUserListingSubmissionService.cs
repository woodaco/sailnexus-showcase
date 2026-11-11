using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;

namespace SailNexus.Services.Users;

/// <summary>
/// User-side boat-listing submission lifecycle. Narrow slice of the
/// former IUserSubmissionService god-interface (T-0688 Wave D). Backs
/// the /api/submissions/listings/* surface on
/// UserSubmissionsController.
/// </summary>
public interface IUserListingSubmissionService
{
    /// <summary>
    /// Submit a new boat listing.
    /// </summary>
    Task<SubmissionResultDto> SubmitListingAsync(UserSubmittedListingRequest request, int userId);

    Task<SubmissionResultDto> UpdateUserListingAsync(int listingId, UserSubmittedListingRequest request, int userId);

    Task<bool> DeleteUserListingAsync(int listingId, int userId);

    Task<PagedResult<BoatListingDto>> GetUserListingsAsync(int userId, int page = 1, int pageSize = 20, string? status = null);

    Task<BoatListingDto?> GetUserListingByIdAsync(int listingId, int userId);

    /// <summary>
    /// Upload images for a user-submitted listing.
    /// </summary>
    Task<List<string>> UploadListingImagesAsync(int listingId, List<Microsoft.AspNetCore.Http.IFormFile> images, int userId);

    Task<bool> DeleteListingImageAsync(int listingId, int imageId, int userId);

    Task<bool> SetPrimaryImageAsync(int listingId, int imageId, int userId);
}
