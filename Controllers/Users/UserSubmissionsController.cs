using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Controllers;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// User-side listing-submission lifecycle: create / read / update / delete
/// their own pending listings, upload images, view their submission summary.
/// Split out of the former UserSubmissionsController god-partial (T-0687
/// part 7/9). Sibling controllers in this file family:
///   - UserBoatModelSubmissionsController     (boats/* submissions)
///   - UserSubmissionsModerationController    (admin moderation actions)
///   - UserSubmissionsCaptureController       (admin DOM-capture viewer)
/// </summary>
[ApiController]
[Route("api/submissions")]
[Authorize]
public class UserSubmissionsController : ApiControllerBase
{
    private readonly IUserListingSubmissionService _listingSubmissionService;
    private readonly IUserSubmissionSummaryService _summaryService;
    private readonly IUserService _userService;
    private readonly ILogger<UserSubmissionsController> _logger;

    public UserSubmissionsController(
        IUserListingSubmissionService listingSubmissionService,
        IUserSubmissionSummaryService summaryService,
        IUserService userService,
        ILogger<UserSubmissionsController> logger)
    {
        _listingSubmissionService = listingSubmissionService;
        _summaryService = summaryService;
        _userService = userService;
        _logger = logger;
    }

    private async Task<int> GetUserIdAsync()
    {
        var aspNetUserId = GetCurrentUserId() ?? "";
        return await _userService.GetUserIdAsync(aspNetUserId);
    }

    [HttpPost("listings")]
    public async Task<ActionResult<ApiResponse<SubmissionResultDto>>> SubmitListing(
        [FromBody] UserSubmittedListingRequest request)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<SubmissionResultDto>.Unauthorized("User not found"));
            }

            var result = await _listingSubmissionService.SubmitListingAsync(request, userId);

            if (!result.Success)
            {
                return BadRequest(ApiResponse<SubmissionResultDto>.ValidationError(result.Message));
            }

            return Ok(ApiResponse<SubmissionResultDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting listing");
            return StatusCode(500, ApiResponse<SubmissionResultDto>.InternalError("An error occurred while submitting your listing"));
        }
    }

    [HttpGet("listings/mine")]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatListingDto>>>> GetMyListings(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<PagedResult<BoatListingDto>>.Unauthorized("User not found"));
            }

            var result = await _listingSubmissionService.GetUserListingsAsync(userId, page, pageSize, status);
            return Ok(ApiResponse<PagedResult<BoatListingDto>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user listings");
            return StatusCode(500, ApiResponse<PagedResult<BoatListingDto>>.InternalError("An error occurred while retrieving your listings"));
        }
    }

    [HttpGet("listings/{id}")]
    public async Task<ActionResult<ApiResponse<BoatListingDto>>> GetMyListing(int id)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<BoatListingDto>.Unauthorized("User not found"));
            }

            var listing = await _listingSubmissionService.GetUserListingByIdAsync(id, userId);
            if (listing == null)
            {
                return NotFound(ApiResponse<BoatListingDto>.NotFound("Listing not found or you don't have access"));
            }

            return Ok(ApiResponse<BoatListingDto>.Ok(listing));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting listing {ListingId}", id);
            return StatusCode(500, ApiResponse<BoatListingDto>.InternalError("An error occurred"));
        }
    }

    [HttpPut("listings/{id}")]
    public async Task<ActionResult<ApiResponse<SubmissionResultDto>>> UpdateMyListing(
        int id,
        [FromBody] UserSubmittedListingRequest request)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<SubmissionResultDto>.Unauthorized("User not found"));
            }

            var result = await _listingSubmissionService.UpdateUserListingAsync(id, request, userId);

            if (!result.Success)
            {
                return BadRequest(ApiResponse<SubmissionResultDto>.ValidationError(result.Message));
            }

            return Ok(ApiResponse<SubmissionResultDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating listing {ListingId}", id);
            return StatusCode(500, ApiResponse<SubmissionResultDto>.InternalError("An error occurred while updating your listing"));
        }
    }

    [HttpDelete("listings/{id}")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> DeleteMyListing(int id)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<MessageResponse>.Unauthorized("User not found"));
            }

            var success = await _listingSubmissionService.DeleteUserListingAsync(id, userId);
            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Listing not found or you don't have access"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Listing deleted successfully")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting listing {ListingId}", id);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred while deleting your listing"));
        }
    }

    [HttpPost("listings/{id}/images")]
    public async Task<ActionResult<ApiResponse<List<string>>>> UploadListingImages(
        int id,
        [FromForm] List<IFormFile> images)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<List<string>>.Unauthorized("User not found"));
            }

            if (images == null || images.Count == 0)
            {
                return BadRequest(ApiResponse<List<string>>.ValidationError("No images provided"));
            }

            if (images.Count > 20)
            {
                return BadRequest(ApiResponse<List<string>>.ValidationError("Maximum 20 images allowed"));
            }

            var urls = await _listingSubmissionService.UploadListingImagesAsync(id, images, userId);
            return Ok(ApiResponse<List<string>>.Ok(urls));
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound(ApiResponse<List<string>>.NotFound("Listing not found or you don't have access"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading images for listing {ListingId}", id);
            return StatusCode(500, ApiResponse<List<string>>.InternalError("An error occurred while uploading images"));
        }
    }

    [HttpDelete("listings/{listingId}/images/{imageId}")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> DeleteListingImage(int listingId, int imageId)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<MessageResponse>.Unauthorized("User not found"));
            }

            var success = await _listingSubmissionService.DeleteListingImageAsync(listingId, imageId, userId);
            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Image not found or you don't have access"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Image deleted successfully")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting image {ImageId} from listing {ListingId}",
                imageId, listingId);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred while deleting the image"));
        }
    }

    [HttpPost("listings/{listingId}/images/{imageId}/primary")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> SetPrimaryImage(int listingId, int imageId)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<MessageResponse>.Unauthorized("User not found"));
            }

            var success = await _listingSubmissionService.SetPrimaryImageAsync(listingId, imageId, userId);
            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Listing or image not found"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Primary image updated")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error setting primary image {ImageId} for listing {ListingId}",
                imageId, listingId);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred"));
        }
    }

    [HttpGet("summary")]
    public async Task<ActionResult<ApiResponse<UserSubmissionSummaryDto>>> GetSubmissionSummary()
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<UserSubmissionSummaryDto>.Unauthorized("User not found"));
            }

            var summary = await _summaryService.GetUserSubmissionSummaryAsync(userId);
            return Ok(ApiResponse<UserSubmissionSummaryDto>.Ok(summary));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting submission summary");
            return StatusCode(500, ApiResponse<UserSubmissionSummaryDto>.InternalError("An error occurred"));
        }
    }
}

public record MessageResponse(string Message);
