using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract;
using SailNexus.Models.Auth;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin: per-user activity surface — paginated user listing for the
/// admin grid, per-user activity feed, and per-user favorited-listings.
/// Login-history + alerts live in <see cref="UserHistoryAndAlertsController"/>.
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserActivityController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAdminUserManager _adminUserManager;
    private readonly ILogger<UserActivityController> _logger;

    public UserActivityController(
        UserManager<ApplicationUser> userManager,
        IAdminUserManager adminUserManager,
        ILogger<UserActivityController> logger)
    {
        _userManager = userManager;
        _adminUserManager = adminUserManager;
        _logger = logger;
    }

    [HttpGet("paginated")]
    [ProducesResponseType(typeof(PaginatedUsersDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<PaginatedUsersDto>> GetPaginatedUsers(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        [FromQuery] string sort = "createdAt",
        [FromQuery] string order = "desc",
        [FromQuery] string? role = null,
        [FromQuery] bool? active = null,
        [FromQuery] bool? hasAlerts = null,
        [FromQuery] string? search = null)
    {
        try
        {
            var result = await _adminUserManager.GetPaginatedUsersAsync(
                page, pageSize, sort, order, role, active, hasAlerts, search);
            return Ok(ApiResponse<PaginatedUsersDto>.Ok(result, "Users retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting paginated users");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get users", "INTERNAL_ERROR"));
        }
    }

    [HttpGet("{id}/activity")]
    [ProducesResponseType(typeof(AdminUserActivityResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserActivityResponseDto>> GetUserActivity(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
                return NotFound(new { error = $"User with ID {id} not found" });

            var result = await _adminUserManager.GetActivityAsync(id, page, pageSize);
            return Ok(ApiResponse<AdminUserActivityResponseDto>.Ok(result, "Activity retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting activity for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get user activity", "INTERNAL_ERROR"));
        }
    }

    [HttpGet("{id}/favorites")]
    [ProducesResponseType(typeof(AdminUserFavoritesResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AdminUserFavoritesResponseDto>> GetUserFavorites(
        string id,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25)
    {
        try
        {
            var identityUser = await _userManager.FindByIdAsync(id);
            if (identityUser == null)
                return NotFound(new { error = $"User with ID {id} not found" });

            var result = await _adminUserManager.GetFavoritesAsync(id, page, pageSize);
            return Ok(ApiResponse<AdminUserFavoritesResponseDto>.Ok(result, "Favorites retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting favorites for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get user favorites", "INTERNAL_ERROR"));
        }
    }
}
