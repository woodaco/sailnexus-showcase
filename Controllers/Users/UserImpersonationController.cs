using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// SuperAdmin: impersonate-a-user surface. Issues a short-lived JWT for
/// the target user and emits matching <c>AdminImpersonationStart</c> /
/// <c>AdminImpersonationStop</c> audit entries. The endpoints are
/// SuperAdmin-only (controller-level <see cref="AuthorizeAttribute"/>),
/// matching the original per-method gates.
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.SuperAdmin)]
public class UserImpersonationController : ControllerBase
{
    private readonly IUserAdminService _userAdminService;
    private readonly ILogger<UserImpersonationController> _logger;

    public UserImpersonationController(
        IUserAdminService userAdminService,
        ILogger<UserImpersonationController> logger)
    {
        _userAdminService = userAdminService;
        _logger = logger;
    }

    /// <summary>
    /// SuperAdmin: issue a short-lived JWT for the target user. The frontend
    /// must stash the admin's existing token under <c>admin_original_token</c>
    /// in localStorage before swapping in the returned token, so Stop can
    /// restore it. Logs an "AdminImpersonationStart" entry to AdminAudit.
    /// </summary>
    [HttpPost("{userId}/impersonate")]
    public async Task<ActionResult<ImpersonationResult>> Impersonate(string userId, CancellationToken ct)
    {
        try
        {
            var adminUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var adminEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "unknown";
            if (string.IsNullOrEmpty(adminUserId))
            {
                return Unauthorized(ApiResponse<object>.Fail("Admin identity not found", "AUTH_REQUIRED"));
            }

            // Self-impersonation is meaningless and would clobber the admin token; block it.
            if (adminUserId == userId)
            {
                return BadRequest(ApiResponse<object>.Fail("Cannot impersonate yourself", "VALIDATION_ERROR"));
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var ua = Request.Headers.UserAgent.ToString();

            var result = await _userAdminService.StartImpersonationAsync(
                userId, adminUserId, adminEmail, ip, ua, ct);

            return Ok(ApiResponse<ImpersonationResult>.Ok(result, "Impersonation token issued"));
        }
        catch (KeyNotFoundException)
        {
            return NotFound(new { error = $"User with ID {userId} not found" });
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<object>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error starting impersonation for user {UserId}", userId);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to start impersonation", "INTERNAL_ERROR"));
        }
    }

    /// <summary>
    /// SuperAdmin: clear impersonation. Logs an "AdminImpersonationStop"
    /// entry. The frontend restores the admin token from localStorage.
    /// </summary>
    [HttpPost("impersonate/stop")]
    public async Task<IActionResult> StopImpersonation([FromBody] StopImpersonationRequest? body, CancellationToken ct)
    {
        try
        {
            // The token in play here may be either the impersonation token
            // (if the admin is calling /stop while wearing the target user's
            // identity) or the admin's restored token (if the frontend
            // already swapped back). We always log under the impersonator
            // identity if the impersonation token's "impersonator_id" claim
            // is present; otherwise fall back to the current sub.
            var impersonatorId = User.FindFirst("impersonator_id")?.Value;
            var impersonatorEmail = User.FindFirst("impersonator_email")?.Value;
            var currentSub = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var currentEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;

            var adminUserId = impersonatorId ?? currentSub;
            var adminEmail = impersonatorEmail ?? currentEmail ?? "unknown";

            if (string.IsNullOrEmpty(adminUserId))
            {
                return Unauthorized(ApiResponse<object>.Fail("Admin identity not found", "AUTH_REQUIRED"));
            }

            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var ua = Request.Headers.UserAgent.ToString();

            await _userAdminService.StopImpersonationAsync(
                adminUserId, adminEmail, body?.ImpersonatedUserId, ip, ua, ct);

            return Ok(ApiResponse<object>.Ok(new { }, "Impersonation stopped"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error stopping impersonation");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to stop impersonation", "INTERNAL_ERROR"));
        }
    }
}

/// <summary>
/// Admin request body for <c>POST /api/user/impersonate/stop</c>.
/// </summary>
public class StopImpersonationRequest
{
    public string? ImpersonatedUserId { get; set; }
}
