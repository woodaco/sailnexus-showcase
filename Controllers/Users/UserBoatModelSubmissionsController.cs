using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Controllers;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Engines.Abstract;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// User-side boat-model submission lifecycle: create / read / update /
/// delete their own pending boat-model definitions, upload images, and
/// query the public boat-model matcher (the matcher is intentionally
/// anonymous so the SubmitListing wizard can show suggestions before the
/// user signs in). Split out of the former UserSubmissionsController
/// god-partial (T-0687 part 7/9). Lives at /api/submissions because the
/// SPA's boat-model wizard URLs (/api/submissions/boats/*) predate the
/// split — preserved byte-for-byte.
/// </summary>
[ApiController]
[Route("api/submissions")]
[Authorize]
public class UserBoatModelSubmissionsController : ApiControllerBase
{
    private readonly IUserBoatModelSubmissionService _submissionService;
    private readonly IUserService _userService;
    private readonly ILogger<UserBoatModelSubmissionsController> _logger;

    public UserBoatModelSubmissionsController(
        IUserBoatModelSubmissionService submissionService,
        IUserService userService,
        ILogger<UserBoatModelSubmissionsController> logger)
    {
        _submissionService = submissionService;
        _userService = userService;
        _logger = logger;
    }

    private async Task<int> GetUserIdAsync()
    {
        var aspNetUserId = GetCurrentUserId() ?? "";
        return await _userService.GetUserIdAsync(aspNetUserId);
    }

    [HttpPost("boats/match")]
    [AllowAnonymous] // Allow suggestions without auth for better UX
    public async Task<ActionResult<ApiResponse<List<BoatModelSuggestionDto>>>> GetBoatModelSuggestions(
        [FromBody] BoatModelMatchRequest request)
    {
        try
        {
            var suggestions = await _submissionService.GetBoatModelSuggestionsAsync(request);
            return Ok(ApiResponse<List<BoatModelSuggestionDto>>.Ok(suggestions));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat model suggestions for {Make} {Model}",
                request.Make, request.Model);
            return StatusCode(500, ApiResponse<List<BoatModelSuggestionDto>>.InternalError("An error occurred while searching for matches"));
        }
    }

    [HttpPost("boats/match/analyze")]
    public async Task<ActionResult<ApiResponse<BoatMatchingResult>>> AnalyzeBoatMatch(
        [FromBody] BoatMatchingInput input)
    {
        try
        {
            var result = await _submissionService.AnalyzeBoatMatchAsync(input);
            return Ok(ApiResponse<BoatMatchingResult>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error analyzing boat match for {Make} {Model}",
                input.Make, input.Model);
            return StatusCode(500, ApiResponse<BoatMatchingResult>.InternalError("An error occurred during analysis"));
        }
    }

    [HttpPost("boats")]
    public async Task<ActionResult<ApiResponse<SubmissionResultDto>>> SubmitBoatModel(
        [FromBody] UserSubmittedBoatModelRequest request)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<SubmissionResultDto>.Unauthorized("User not found"));
            }

            var result = await _submissionService.SubmitBoatModelAsync(request, userId);

            if (!result.Success)
            {
                return BadRequest(ApiResponse<SubmissionResultDto>.ValidationError(result.Message));
            }

            return Ok(ApiResponse<SubmissionResultDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error submitting boat model");
            return StatusCode(500, ApiResponse<SubmissionResultDto>.InternalError("An error occurred while submitting your boat model"));
        }
    }

    [HttpGet("boats/mine")]
    public async Task<ActionResult<ApiResponse<PagedResult<BoatDto>>>> GetMyBoatModels(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? status = null)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<PagedResult<BoatDto>>.Unauthorized("User not found"));
            }

            var result = await _submissionService.GetUserBoatModelsAsync(userId, page, pageSize, status);
            return Ok(ApiResponse<PagedResult<BoatDto>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user boat models");
            return StatusCode(500, ApiResponse<PagedResult<BoatDto>>.InternalError("An error occurred while retrieving your boat models"));
        }
    }

    [HttpGet("boats/{id}")]
    public async Task<ActionResult<ApiResponse<BoatDto>>> GetMyBoatModel(int id)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<BoatDto>.Unauthorized("User not found"));
            }

            var boat = await _submissionService.GetUserBoatModelByIdAsync(id, userId);
            if (boat == null)
            {
                return NotFound(ApiResponse<BoatDto>.NotFound("Boat model not found or you don't have access"));
            }

            return Ok(ApiResponse<BoatDto>.Ok(boat));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting boat model {BoatId}", id);
            return StatusCode(500, ApiResponse<BoatDto>.InternalError("An error occurred"));
        }
    }

    [HttpPut("boats/{id}")]
    public async Task<ActionResult<ApiResponse<SubmissionResultDto>>> UpdateMyBoatModel(
        int id,
        [FromBody] UserSubmittedBoatModelRequest request)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<SubmissionResultDto>.Unauthorized("User not found"));
            }

            var result = await _submissionService.UpdateUserBoatModelAsync(id, request, userId);

            if (!result.Success)
            {
                return BadRequest(ApiResponse<SubmissionResultDto>.ValidationError(result.Message));
            }

            return Ok(ApiResponse<SubmissionResultDto>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating boat model {BoatId}", id);
            return StatusCode(500, ApiResponse<SubmissionResultDto>.InternalError("An error occurred while updating your boat model"));
        }
    }

    [HttpDelete("boats/{id}")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> DeleteMyBoatModel(int id)
    {
        try
        {
            var userId = await GetUserIdAsync();
            if (userId == 0)
            {
                return Unauthorized(ApiResponse<MessageResponse>.Unauthorized("User not found"));
            }

            var success = await _submissionService.DeleteUserBoatModelAsync(id, userId);
            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Boat model not found or you don't have access"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Boat model deleted successfully")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting boat model {BoatId}", id);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred while deleting your boat model"));
        }
    }

    [HttpPost("boats/{id}/images")]
    public async Task<ActionResult<ApiResponse<List<string>>>> UploadBoatModelImages(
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

            var urls = await _submissionService.UploadBoatModelImagesAsync(id, images, userId);
            return Ok(ApiResponse<List<string>>.Ok(urls));
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound(ApiResponse<List<string>>.NotFound("Boat model not found or you don't have access"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading images for boat model {BoatId}", id);
            return StatusCode(500, ApiResponse<List<string>>.InternalError("An error occurred while uploading images"));
        }
    }
}
