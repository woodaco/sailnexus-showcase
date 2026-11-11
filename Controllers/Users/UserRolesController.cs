using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.Infrastructure.Logging;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using System.Security.Claims;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin: account-state admin ops for a target user — role assignment,
/// lock/unlock, and password reset (direct + email-link). Listing of
/// available roles also lives here since the admin UI shows them in the
/// same role-editor surface. Every write on a target first asks
/// <see cref="IRoleHierarchyGuard"/> (S17 / FIND-088): only a SuperAdmin grants or revokes
/// Admin/SuperAdmin or touches a SuperAdmin account, and nobody adds roles to themselves.
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserRolesController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly IConfiguration _configuration;
    private readonly ITransactionalEmailService _notificationService;
    private readonly IAdminAuditWriter _auditWriter;
    private readonly IRoleHierarchyGuard _roleHierarchyGuard;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly ILogger<UserRolesController> _logger;

    public UserRolesController(
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        IConfiguration configuration,
        ITransactionalEmailService notificationService,
        IAdminAuditWriter auditWriter,
        IRoleHierarchyGuard roleHierarchyGuard,
        IAccountAccessPolicy accountAccess,
        ILogger<UserRolesController> logger)
    {
        _userManager = userManager;
        _roleManager = roleManager;
        _configuration = configuration;
        _notificationService = notificationService;
        _auditWriter = auditWriter;
        _roleHierarchyGuard = roleHierarchyGuard;
        _accountAccess = accountAccess;
        _logger = logger;
    }

    [HttpGet("roles")]
    public async Task<ActionResult<ApiResponse<List<string>>>> GetAvailableRoles()
    {
        try
        {
            var roles = await _roleManager.Roles.Select(r => r.Name).ToListAsync();
            var roleList = roles.Where(r => r != null).Select(r => r!).ToList();
            return Ok(ApiResponse<List<string>>.Ok(roleList, "Roles retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting roles");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get roles", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/roles")]
    public async Task<IActionResult> UpdateUserRoles(string id, [FromBody] List<string> roles)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckRoleAssignmentAsync(User, user, roles);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);

            foreach (var roleName in roles)
            {
                if (await _roleManager.RoleExistsAsync(roleName))
                {
                    await _userManager.AddToRoleAsync(user, roleName);
                }
            }

            return Ok(ApiResponse<object>.Ok(new { }, "Roles updated successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating roles for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to update roles", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/reset-password")]
    public async Task<IActionResult> ResetPassword(string id, [FromBody] AdminResetPasswordRequest request)
    {
        // W2-14: identify the calling admin for audit purposes — captured
        // up front so it's available in every branch including the catch.
        var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "unknown";
        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "unknown";
        var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var userAgent = Request.Headers.UserAgent.ToString();

        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                await _auditWriter.LogAdminActionAsync(
                    adminId, adminEmail,
                    action: "AdminPasswordReset",
                    entityType: "User",
                    details: $"Admin password reset attempted for unknown user id {id}",
                    ipAddress: ipAddress, userAgent: userAgent,
                    isSuccessful: false, errorMessage: "user_not_found");
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.ResetPassword);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, request.NewPassword);

            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                await _auditWriter.LogAdminActionAsync(
                    adminId, adminEmail,
                    action: "AdminPasswordReset",
                    entityType: "User",
                    details: $"Admin password reset failed for {user.Email} (id={id}): {errors}",
                    ipAddress: ipAddress, userAgent: userAgent,
                    isSuccessful: false, errorMessage: errors);
                return BadRequest(ApiResponse<object>.Fail(errors, "VALIDATION_ERROR"));
            }

            // W2-14: audit + courtesy notification to the target user so a
            // hijacked admin account can't silently take over user
            // passwords. The email path is best-effort — even if SMTP is
            // down the admin op succeeds and the audit row records it.
            await _auditWriter.LogAdminActionAsync(
                adminId, adminEmail,
                action: "AdminPasswordReset",
                entityType: "User",
                details: $"Admin reset password for {user.Email} (id={id})",
                ipAddress: ipAddress, userAgent: userAgent,
                isSuccessful: true);

            try
            {
                if (!string.IsNullOrEmpty(user.Email))
                {
                    await _notificationService.SendEmailAsync(
                        user.Email,
                        "Your SailNexus password was reset by an administrator",
                        $"<p>Hello,</p><p>An administrator ({adminEmail}) reset the password on your SailNexus account on {DateTime.UtcNow:u} UTC.</p><p>If you did not request this, contact support immediately.</p>",
                        $"An administrator ({adminEmail}) reset the password on your SailNexus account on {DateTime.UtcNow:u} UTC. If you did not request this, contact support immediately.");
                }
            }
            catch (Exception emailEx)
            {
                _logger.LogWarning(emailEx, "Failed to notify user {Email} of admin password reset", user.Email);
            }

            return Ok(ApiResponse<object>.Ok(new { }, "Password reset successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password for user {UserId}", id);
            await _auditWriter.LogAdminActionAsync(
                adminId, adminEmail,
                action: "AdminPasswordReset",
                entityType: "User",
                details: $"Admin password reset threw for user id {id}",
                ipAddress: ipAddress, userAgent: userAgent,
                isSuccessful: false, errorMessage: ex.Message);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to reset password", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/send-password-reset")]
    public async Task<IActionResult> SendPasswordResetEmail(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.SendPasswordReset);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            // Generate password reset token
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);

            var frontendBaseUrl = _configuration["App:FrontendUrl"] ?? "https://localhost:5173";
            var encodedToken = Uri.EscapeDataString(token);
            var resetLink = $"{frontendBaseUrl}/reset-password?token={encodedToken}&email={Uri.EscapeDataString(user.Email ?? "")}";

            var emailSent = await _notificationService.SendEmailAsync(
                user.Email ?? "",
                "Password Reset Request - SailNexus",
                $"<h2>Password Reset</h2><p>Click the link below to reset your password:</p><p><a href=\"{resetLink}\">Reset Password</a></p><p>This link expires in 1 hour.</p><p>If you did not request this, please ignore this email.</p>",
                $"Reset your password by visiting: {resetLink}\n\nThis link expires in 1 hour. If you did not request this, please ignore this email.");

            if (!emailSent)
            {
                _logger.LogWarning("Failed to send password reset email to {Email}", user.Email);
                return StatusCode(503, new { error = "Email service is unavailable. Please try again later." });
            }

            _logger.LogInformation("Password reset email sent to user {Email}", LogRedaction.MaskEmail(user.Email));
            return Ok(ApiResponse<object>.Ok(new { }, "Password reset email sent successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending password reset email for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to send password reset email", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/lock")]
    public async Task<IActionResult> LockUser(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.Lock);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            user.IsActive = false;
            await _userManager.UpdateAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.MaxValue);

            // S20 / FIND-080: a lock ends access everywhere — every session of the
            // user (row, refresh family, sid) and the cached account state.
            await _accountAccess.RevokeAccessAsync(user.Id, "admin_locked", HttpContext.RequestAborted);

            return Ok(ApiResponse<object>.Ok(new { }, "User locked successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error locking user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to lock user", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/unlock")]
    public async Task<IActionResult> UnlockUser(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.Unlock);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            user.IsActive = true;
            await _userManager.UpdateAsync(user);
            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);
            // S20: the cached "disabled" must not outlive the unlock.
            _accountAccess.Invalidate(user.Id);

            return Ok(ApiResponse<object>.Ok(new { }, "User unlocked successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unlocking user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to unlock user", "INTERNAL_ERROR"));
        }
    }
}

/// <summary>
/// Admin request body for <c>POST /api/user/{id}/reset-password</c> —
/// direct password override (no email round-trip).
/// </summary>
public class AdminResetPasswordRequest
{
    public string NewPassword { get; set; } = "";
}
