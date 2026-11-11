using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Constants;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Admin-side MFA management for a target user: status lookup, reset,
/// and require/remove-requirement toggles. End-user MFA setup
/// (validate/enable/disable/recovery-codes) lives in
/// <see cref="MfaController"/> under <c>/api/mfa/*</c> — there is no URL
/// overlap (admin ops are namespaced under <c>/api/user/{id}/2fa/*</c>).
/// The writes ask <see cref="IRoleHierarchyGuard"/> first (S17 / FIND-088): only a SuperAdmin
/// changes a SuperAdmin's second factor.
/// </summary>
[ApiController]
[Route("api/user")]
[Authorize(Roles = RoleNames.AdminOrSuperAdmin)]
public class UserMfaController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IMfaService _mfaService;
    private readonly IRoleHierarchyGuard _roleHierarchyGuard;
    private readonly ILogger<UserMfaController> _logger;

    public UserMfaController(
        UserManager<ApplicationUser> userManager,
        IMfaService mfaService,
        IRoleHierarchyGuard roleHierarchyGuard,
        ILogger<UserMfaController> logger)
    {
        _userManager = userManager;
        _mfaService = mfaService;
        _roleHierarchyGuard = roleHierarchyGuard;
        _logger = logger;
    }

    [HttpGet("{id}/2fa/status")]
    [ProducesResponseType(typeof(User2faStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<User2faStatusResponse>> GetUser2faStatus(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var mfaStatus = await _mfaService.GetMfaStatusAsync(id);

            var response = new User2faStatusResponse
            {
                UserId = id,
                Email = user.Email ?? "",
                IsEnabled = mfaStatus.IsEnabled,
                EnabledAt = mfaStatus.EnabledAt,
                LastUsedAt = mfaStatus.LastUsedAt,
                RemainingRecoveryCodes = mfaStatus.RemainingRecoveryCodes
            };
            return Ok(ApiResponse<User2faStatusResponse>.Ok(response, "2FA status retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting 2FA status for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to get 2FA status", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/2fa/reset")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reset2fa(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.ResetTwoFactor);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            // Check if 2FA is actually enabled
            var mfaStatus = await _mfaService.GetMfaStatusAsync(id);
            if (!mfaStatus.IsEnabled)
            {
                return BadRequest(ApiResponse<object>.Fail("2FA is not enabled for this user", "VALIDATION_ERROR"));
            }

            // W2-5: use IMfaService.ForceDisableAsync, which deletes the
            // MfaSetup row that MfaService.IsMfaEnabledAsync actually reads.
            // The prior path only touched ASP.NET Identity's flag, leaving
            // the MfaSetup row intact — so IsMfaEnabledAsync still returned
            // true and the user was still challenged on next login.
            await _mfaService.ForceDisableAsync(id);
            await _userManager.SetTwoFactorEnabledAsync(user, false);
            await _userManager.ResetAuthenticatorKeyAsync(user);

            _logger.LogInformation("Admin reset 2FA for user {UserId} ({Email})", id, user.Email);

            return Ok(ApiResponse<object>.Ok(new { }, "2FA has been reset successfully. The user will need to set up 2FA again."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting 2FA for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to reset 2FA", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/2fa/require")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Require2fa(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.ChangeTwoFactorRequirement);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            // Store the requirement in a custom claim or user property
            // For now, we'll use ASP.NET Identity's TwoFactorEnabled flag
            // The user will be prompted to complete 2FA setup on next login
            user.TwoFactorRequired = true;
            await _userManager.UpdateAsync(user);

            _logger.LogInformation("Admin required 2FA for user {UserId} ({Email})", id, user.Email);

            return Ok(ApiResponse<object>.Ok(new { }, "2FA is now required for this user. They will be prompted to set it up on next login."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error requiring 2FA for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to require 2FA", "INTERNAL_ERROR"));
        }
    }

    [HttpPost("{id}/2fa/remove-requirement")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Remove2faRequirement(string id)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound(new { error = $"User with ID {id} not found" });
            }

            var decision = await _roleHierarchyGuard.CheckTargetAsync(User, user, RoleHierarchyOperation.ChangeTwoFactorRequirement);
            if (!decision.Allowed)
            {
                return decision.ToForbiddenResult();
            }

            user.TwoFactorRequired = false;
            await _userManager.UpdateAsync(user);

            _logger.LogInformation("Admin removed 2FA requirement for user {UserId} ({Email})", id, user.Email);

            return Ok(ApiResponse<object>.Ok(new { }, "2FA requirement has been removed for this user."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error removing 2FA requirement for user {UserId}", id);
            return StatusCode(500, ApiResponse<object>.Fail("Failed to remove 2FA requirement", "INTERNAL_ERROR"));
        }
    }
}

/// <summary>
/// Admin response shape for <c>GET /api/user/{id}/2fa/status</c>.
/// </summary>
public class User2faStatusResponse
{
    public string UserId { get; set; } = "";
    public string Email { get; set; } = "";
    public bool IsEnabled { get; set; }
    public DateTime? EnabledAt { get; set; }
    public DateTime? LastUsedAt { get; set; }
    public int RemainingRecoveryCodes { get; set; }
}
