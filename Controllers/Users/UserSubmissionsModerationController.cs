using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.Controllers;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Services;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin moderation actions on user-submitted listings + boat models:
/// pending queue, single approve/reject, and the absolute-route bulk
/// moderation endpoints under /api/moderation/*. Every action is gated
/// at the controller level to Admin/SuperAdmin/Moderator. Split out of
/// the former UserSubmissionsController god-partial (T-0687 part 7/9).
/// </summary>
[ApiController]
[Route("api/submissions")]
[Authorize(Roles = RoleNames.AdminSuperAdminOrModerator)]
public class UserSubmissionsModerationController : ApiControllerBase
{
    private readonly IUserSubmissionModerationService _submissionService;
    private readonly IUserService _userService;
    private readonly ILogger<UserSubmissionsModerationController> _logger;

    public UserSubmissionsModerationController(
        IUserSubmissionModerationService submissionService,
        IUserService userService,
        ILogger<UserSubmissionsModerationController> logger)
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

    [HttpGet("admin/pending")]
    public async Task<ActionResult<ApiResponse<PagedResult<PendingSubmissionDto>>>> GetPendingSubmissions(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] bool listingsOnly = false,
        [FromQuery] bool? systemDiscoveredOnly = null)
    {
        try
        {
            var result = await _submissionService.GetPendingSubmissionsAsync(page, pageSize, listingsOnly, systemDiscoveredOnly);
            return Ok(ApiResponse<PagedResult<PendingSubmissionDto>>.Ok(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting pending submissions");
            return StatusCode(500, ApiResponse<PagedResult<PendingSubmissionDto>>.InternalError("An error occurred"));
        }
    }

    [HttpPost("admin/approve")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> ApproveSubmission(
        [FromBody] ModerationRequest request)
    {
        try
        {
            var adminUserId = await GetUserIdAsync();
            var success = await _submissionService.ApproveSubmissionAsync(
                request.EntityId, request.IsListing, adminUserId, request.Notes);

            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Submission not found or already processed"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Submission approved")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error approving submission {EntityId}", request.EntityId);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred"));
        }
    }

    [HttpPost("admin/reject")]
    public async Task<ActionResult<ApiResponse<MessageResponse>>> RejectSubmission(
        [FromBody] ModerationRequest request)
    {
        try
        {
            if (string.IsNullOrEmpty(request.Notes))
            {
                return BadRequest(ApiResponse<MessageResponse>.ValidationError("Rejection notes are required"));
            }

            var adminUserId = await GetUserIdAsync();
            var success = await _submissionService.RejectSubmissionAsync(
                request.EntityId, request.IsListing, adminUserId, request.Notes);

            if (!success)
            {
                return NotFound(ApiResponse<MessageResponse>.NotFound("Submission not found or already processed"));
            }

            return Ok(ApiResponse<MessageResponse>.Ok(new MessageResponse("Submission rejected")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error rejecting submission {EntityId}", request.EntityId);
            return StatusCode(500, ApiResponse<MessageResponse>.InternalError("An error occurred"));
        }
    }

    [HttpPost("/api/moderation/bulk-approve")]
    [ProducesResponseType(typeof(ApiResponse<BulkModerationResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BulkModerationResultDto>>> BulkApproveModeration(
        [FromBody] BulkApproveModerationRequest request,
        CancellationToken ct)
    {
        if (request?.Items is null || request.Items.Count == 0)
        {
            return BadRequest(ApiResponse<BulkModerationResultDto>.ValidationError("items is required"));
        }

        var adminUserId = await GetUserIdAsync();
        if (adminUserId == 0)
        {
            return Unauthorized(ApiResponse<BulkModerationResultDto>.Unauthorized("User not found"));
        }

        var succeeded = new List<int>();
        var failures = new List<BulkModerationFailureDto>();

        foreach (var item in request.Items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var ok = await _submissionService.ApproveSubmissionAsync(
                    item.EntityId, item.IsListing, adminUserId, request.Notes);
                if (ok)
                {
                    succeeded.Add(item.EntityId);
                }
                else
                {
                    failures.Add(new BulkModerationFailureDto(
                        item.EntityId, item.IsListing, "NotFound",
                        "Submission not found or already processed"));
                }
            }
            catch (InvalidOperationException ex)
            {
                failures.Add(new BulkModerationFailureDto(
                    item.EntityId, item.IsListing, "Conflict", ex.Message));
            }
            catch (ArgumentException ex)
            {
                failures.Add(new BulkModerationFailureDto(
                    item.EntityId, item.IsListing, "BadRequest", ex.Message));
            }
        }

        return Ok(ApiResponse<BulkModerationResultDto>.Ok(new BulkModerationResultDto(
            succeeded.Count, failures.Count, succeeded, failures)));
    }

    [HttpPost("/api/moderation/bulk-reject")]
    [ProducesResponseType(typeof(ApiResponse<BulkModerationResultDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<ApiResponse<BulkModerationResultDto>>> BulkRejectModeration(
        [FromBody] BulkRejectModerationRequest request,
        CancellationToken ct)
    {
        if (request?.Items is null || request.Items.Count == 0)
        {
            return BadRequest(ApiResponse<BulkModerationResultDto>.ValidationError("items is required"));
        }
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return BadRequest(ApiResponse<BulkModerationResultDto>.ValidationError("reason is required"));
        }

        var adminUserId = await GetUserIdAsync();
        if (adminUserId == 0)
        {
            return Unauthorized(ApiResponse<BulkModerationResultDto>.Unauthorized("User not found"));
        }

        var succeeded = new List<int>();
        var failures = new List<BulkModerationFailureDto>();

        foreach (var item in request.Items)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var ok = await _submissionService.RejectSubmissionAsync(
                    item.EntityId, item.IsListing, adminUserId, request.Reason);
                if (ok)
                {
                    succeeded.Add(item.EntityId);
                }
                else
                {
                    failures.Add(new BulkModerationFailureDto(
                        item.EntityId, item.IsListing, "NotFound",
                        "Submission not found or already processed"));
                }
            }
            catch (InvalidOperationException ex)
            {
                failures.Add(new BulkModerationFailureDto(
                    item.EntityId, item.IsListing, "Conflict", ex.Message));
            }
            catch (ArgumentException ex)
            {
                failures.Add(new BulkModerationFailureDto(
                    item.EntityId, item.IsListing, "BadRequest", ex.Message));
            }
        }

        return Ok(ApiResponse<BulkModerationResultDto>.Ok(new BulkModerationResultDto(
            succeeded.Count, failures.Count, succeeded, failures)));
    }
}

// Request/result DTOs for submission moderation. Kept alongside the
// moderation controller (the only producer/consumer of these shapes).
public class ModerationRequest
{
    public int EntityId { get; set; }
    public bool IsListing { get; set; } = true;
    public string? Notes { get; set; }
}

public sealed record BulkModerationItem(int EntityId, bool IsListing);

public sealed record BulkApproveModerationRequest(
    IReadOnlyList<BulkModerationItem> Items,
    string? Notes);

public sealed record BulkRejectModerationRequest(
    IReadOnlyList<BulkModerationItem> Items,
    string Reason);

public sealed record BulkModerationFailureDto(
    int EntityId,
    bool IsListing,
    string Code,
    string Message);

public sealed record BulkModerationResultDto(
    int SuccessCount,
    int FailureCount,
    IReadOnlyList<int> Succeeded,
    IReadOnlyList<BulkModerationFailureDto> Failures);
