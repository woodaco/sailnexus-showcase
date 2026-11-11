using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin: per-user audit/notification surface — login-history pulled from
/// the AdminAudit table and triggered-alert history pulled from
/// <see cref="IAdminUserManager"/>. The login-history feed is the single
/// source of truth (there is no separate LoginHistory entity).
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserHistoryAndAlertsController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserAdminService _userAdminService;
    private readonly IAdminUserManager _adminUserManager;
    private readonly ILogger<UserHistoryAndAlertsController> _logger;

    public UserHistoryAndAlertsController(
        UserManager<ApplicationUser> userManager,
        IUserAdminService userAdminService,
        IAdminUserManager adminUserManager,
        ILogger<UserHistoryAndAlertsController> logger)
    {
        _userManager = userManager;
        _userAdminService = userAdminService;
        _adminUserManager = adminUserManager;
        _logger = logger;
    }

    /// <summary>
    /// Admin/SuperAdmin: paginated login history for a user. Sourced from
    /// AdminAudit rows whose Action contains "Login" or
    /// "AdminImpersonationStart" (the audit table is the single source of
    /// truth — there is no separate LoginHistory entity).
    /// </summary>
    [HttpGet("{userId}/login-history")]
    public async Task<ActionResult<ApiResponse<PagedResult<LoginHistoryDto>>>> GetLoginHistory(
        string userId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(userId);
            if (identityUser == null)
            {
                return NotFound(new { error = $"User with ID {userId} not found" });
            }

            var result = await _userAdminService.GetLoginHistoryAsync(userId, page, pageSize, ct);
            return Ok(ApiResponse<PagedResult<LoginHistoryDto>>.Ok(result, "Login history retrieved"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting login history for user {UserId}", userId);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get login history", "INTERNAL_ERROR"));
        }
    }

    [HttpGet("{id}/alerts")]
    [ProducesResponseType(typeof(ApiResponse<PagedResult<AdminUserAlertDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<PagedResult<AdminUserAlertDto>>>> GetUserAlerts(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
                return NotFound(new { error = $"User with ID {id} not found" });

            var result = await _adminUserManager.GetAlertsAsync(id);
            var paged = result.ToPagedResult(page, pageSize);
            return Ok(ApiResponse<PagedResult<AdminUserAlertDto>>.Ok(paged, "Alerts retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting alerts for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get user alerts", "INTERNAL_ERROR"));
        }
    }
}
