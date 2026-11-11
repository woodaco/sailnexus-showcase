using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin: bulk operations across multiple users. Currently only
/// <c>POST /api/user/bulk/delete</c> (a soft delete per user, S20); future grouped operations
/// (bulk role assign, bulk lock) land here. Each target is checked by
/// <see cref="IRoleHierarchyGuard"/> (S17 / FIND-088): a SuperAdmin in the batch is skipped
/// (and the denial audited) unless the caller is a SuperAdmin.
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserBulkController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserAdminService _userAdminService;
    private readonly IRoleHierarchyGuard _roleHierarchyGuard;
    private readonly ILogger<UserBulkController> _logger;

    public UserBulkController(
        UserManager<ApplicationUser> userManager,
        IUserAdminService userAdminService,
        IRoleHierarchyGuard roleHierarchyGuard,
        ILogger<UserBulkController> logger)
    {
        _userManager = userManager;
        _userAdminService = userAdminService;
        _roleHierarchyGuard = roleHierarchyGuard;
        _logger = logger;
    }

    [HttpPost("bulk/delete")]
    public async Task<ActionResult<BulkUserOperationResult>> BulkDeleteUsers([FromBody] BulkUserDeleteRequest request)
    {
        try
        {
            var result = new BulkUserOperationResult
            {
                Total = request.UserIds.Count,
                Successful = 0,
                Failed = 0,
                Errors = new List<string>()
            };

            var adminUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "unknown";
            var adminEmail = User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value ?? "unknown";
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userAgent = Request.Headers.UserAgent.ToString();

            foreach (var userId in request.UserIds)
            {
                try
                {
                    var identityUser = await _userManager.FindByIdAsync(userId);
                    if (identityUser == null)
                    {
                        result.Failed++;
                        result.Errors.Add($"User {userId} not found");
                        continue;
                    }

                    var decision = await _roleHierarchyGuard.CheckTargetAsync(User, identityUser, RoleHierarchyOperation.Delete);
                    if (!decision.Allowed)
                    {
                        result.Failed++;
                        result.Errors.Add($"Cannot delete {identityUser.Email}: {decision.Reason}");
                        continue;
                    }

                    // S20 / FIND-080 (owner Q2): the same audited soft delete as
                    // DELETE /api/user/{id} — the account is tombstoned and every
                    // session it had ends. There is no hard-delete path.
                    await _userAdminService.SoftDeleteUserAsync(userId, adminUserId, adminEmail, ipAddress, userAgent, HttpContext.RequestAborted);
                    result.Successful++;
                }
                catch (Exception ex)
                {
                    result.Failed++;
                    result.Errors.Add($"Error deleting user {userId}: {ex.Message}");
                }
            }

            return Ok(ApiResponse<BulkUserOperationResult>.Ok(result, "Bulk delete completed"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in bulk delete users");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to perform bulk delete", "INTERNAL_ERROR"));
        }
    }
}

/// <summary>
/// Admin request body for <c>POST /api/user/bulk/delete</c>.
/// </summary>
public class BulkUserDeleteRequest
{
    public List<string> UserIds { get; set; } = new();
}

/// <summary>
/// Admin response shape for bulk-user ops — totals + per-row failure messages.
/// </summary>
public class BulkUserOperationResult
{
    public int Total { get; set; }
    public int Successful { get; set; }
    public int Failed { get; set; }
    public List<string> Errors { get; set; } = new();
}
