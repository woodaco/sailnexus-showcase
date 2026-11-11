using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Filters;
using SailNexus.Services;
using SailNexus.Services.Users;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace SailNexus.Controllers.Users;

/// <summary>
/// API controller for Multi-Factor Authentication (MFA) operations.
/// Provides endpoints for MFA setup, enabling, disabling, and validation.
///
/// The validate and validate-recovery endpoints are called during the login flow
/// after the initial login returns RequiresMfa=true. On successful validation,
/// these endpoints return a full TokenRefreshResponse with JWT access token,
/// refresh token, and user data so the frontend can complete authentication.
/// </summary>
[ApiController]
[Route("api/mfa")]
[Authorize]
public class MfaController : ApiControllerBase
{
    /// <summary>
    /// Cookie name for the trusted-device token. Read on /api/auth/login
    /// to short-circuit the MFA challenge for known devices.
    /// </summary>
    public const string TrustedDeviceCookieName = "trusted_device";

    /// <summary>
    /// Default lifetime for a trusted-device cookie. 30 days matches
    /// industry-standard "Remember this device" UX (Google, GitHub,
    /// Microsoft).
    /// </summary>
    public static readonly TimeSpan TrustedDeviceTtl = TimeSpan.FromDays(30);

    private readonly IMfaService _mfaService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserService _userService;
    private readonly ITrustedDeviceService _trustedDeviceService;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly IHostEnvironment _env;
    private readonly ILogger<MfaController> _logger;

    public MfaController(
        IMfaService mfaService,
        IJwtTokenService jwtTokenService,
        UserManager<ApplicationUser> userManager,
        IUserService userService,
        ITrustedDeviceService trustedDeviceService,
        IAuthTokenIssuer authTokenIssuer,
        IAccountAccessPolicy accountAccess,
        IHostEnvironment env,
        ILogger<MfaController> logger)
    {
        _mfaService = mfaService;
        _jwtTokenService = jwtTokenService;
        _userManager = userManager;
        _userService = userService;
        _trustedDeviceService = trustedDeviceService;
        _authTokenIssuer = authTokenIssuer;
        _accountAccess = accountAccess;
        _env = env;
        _logger = logger;
    }

    [HttpGet("setup")]
    [ProducesResponseType(typeof(ApiResponse<MfaSetupResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status500InternalServerError)]
    public async Task<ActionResult<ApiResponse<MfaSetupResponse>>> GetSetup()
    {
        try
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<MfaSetupResponse>.Unauthorized("User not authenticated"));
            }

            var setupResponse = await _mfaService.GenerateSetupCodeAsync(userId);
            return Ok(ApiResponse<MfaSetupResponse>.Ok(setupResponse, "MFA setup data generated"));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "MFA setup failed - user not found");
            return NotFound(ApiResponse<MfaSetupResponse>.NotFound(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating MFA setup");
            return StatusCode(500, ApiResponse<MfaSetupResponse>.InternalError("An error occurred while generating MFA setup"));
        }
    }

    [HttpGet("status")]
    [ProducesResponseType(typeof(ApiResponse<MfaStatusResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<MfaStatusResponse>>> GetStatus()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<MfaStatusResponse>.Unauthorized("User not authenticated"));
        }

        var status = await _mfaService.GetMfaStatusAsync(userId);
        return Ok(ApiResponse<MfaStatusResponse>.Ok(status, "MFA status retrieved"));
    }

    /// <summary>
    /// Enable MFA for the authenticated user after verification.
    /// Requires a valid TOTP code from the authenticator app to confirm setup.
    /// </summary>
    /// <param name="request">Request containing the 6-digit verification code</param>
    /// <returns>Result of the enable operation with recovery codes</returns>
    [HttpPost("enable")]
    [ProducesResponseType(typeof(RecoveryCodesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<RecoveryCodesResponse>>> Enable([FromBody] EnableMfaRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<RecoveryCodesResponse>.ValidationError("Invalid request"));
        }

        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<RecoveryCodesResponse>.Unauthorized("User not authenticated"));
        }

        try
        {
            var success = await _mfaService.EnableMfaAsync(userId, request.Code);
            if (!success)
            {
                return BadRequest(ApiResponse<RecoveryCodesResponse>.ValidationError("Invalid verification code. Please try again."));
            }

            // Get recovery codes to return to the user
            var recoveryCodes = await _mfaService.GenerateRecoveryCodesAsync(userId);

            _logger.LogInformation("MFA enabled for user {UserId}", userId);

            return Ok(ApiResponse<RecoveryCodesResponse>.Ok(new RecoveryCodesResponse
            {
                RecoveryCodes = recoveryCodes,
                Message = "MFA has been enabled. Store these recovery codes in a safe place. Each code can only be used once."
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enabling MFA for user {UserId}", userId);
            return StatusCode(500, ApiResponse<RecoveryCodesResponse>.InternalError("An error occurred while enabling MFA"));
        }
    }

    /// <summary>
    /// Disable MFA for the authenticated user.
    /// Requires a valid TOTP code or recovery code for verification.
    /// </summary>
    /// <param name="request">Request containing the verification code (TOTP or recovery code)</param>
    /// <returns>Result of the disable operation</returns>
    [HttpPost("disable")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<MfaDisableResponse>>> Disable([FromBody] DisableMfaRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<MfaDisableResponse>.ValidationError("Invalid request"));
        }

        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<MfaDisableResponse>.Unauthorized("User not authenticated"));
        }

        try
        {
            var success = await _mfaService.DisableMfaAsync(userId, request.Code);
            if (!success)
            {
                return BadRequest(ApiResponse<MfaDisableResponse>.ValidationError("Invalid verification code. Please try again."));
            }

            _logger.LogInformation("MFA disabled for user {UserId}", userId);

            return Ok(ApiResponse<MfaDisableResponse>.Ok(new MfaDisableResponse("MFA has been disabled successfully.")));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error disabling MFA for user {UserId}", userId);
            return StatusCode(500, ApiResponse<MfaDisableResponse>.InternalError("An error occurred while disabling MFA"));
        }
    }

    /// <summary>
    /// Validate a TOTP code during login.
    /// This endpoint is used for the MFA step in the authentication flow.
    /// On success, returns a full TokenRefreshResponse with JWT tokens and user data
    /// so the frontend can complete authentication.
    /// On failure, returns an error with remaining attempts / lockout info.
    /// </summary>
    /// <param name="request">Request containing the 6-digit TOTP code</param>
    /// <returns>Full auth response on success, error details on failure</returns>
    [HttpPost("validate")]
    [AllowAnonymous] // Allow during login flow before full authentication
    [MfaRateLimit]
    [ProducesResponseType(typeof(ApiResponse<TokenRefreshResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<TokenRefreshResponse>>> Validate([FromBody] ValidateMfaRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<TokenRefreshResponse>.ValidationError("Invalid request"));
        }

        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            // Check for temporary MFA token in header (set during login flow)
            // This is a JWT token, not a userId - we need to extract the sub claim
            var mfaToken = Request.Headers["X-MFA-Token"].FirstOrDefault();
            if (string.IsNullOrEmpty(mfaToken))
            {
                return Unauthorized(ApiResponse<TokenRefreshResponse>.Unauthorized("User identification required for MFA validation"));
            }

            userId = ExtractUserIdFromMfaToken(mfaToken);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<TokenRefreshResponse>.Unauthorized("Invalid MFA token"));
            }
        }

        try
        {
            // W2-16: refuse validation when MFA is not actually enabled
            // for this user. ValidateTotpCodeAsync will happily accept an
            // enroll-stage cached secret (set by /api/mfa/setup but never
            // confirmed via /api/mfa/enable). Without this guard a stale
            // MFA token could mint full session tokens for a user who is
            // mid-enrollment.
            if (!await _mfaService.IsMfaEnabledAsync(userId))
            {
                return Unauthorized(ApiResponse<TokenRefreshResponse>.Unauthorized("MFA is not enabled for this account"));
            }

            // Cache-backed (Redis) lockout — enforced before consulting the TOTP verifier
            // so a locked account can't keep burning DB roundtrips. Threshold: 5 failed
            // attempts in a rolling 15-minute window; lockout: 15 minutes.
            // S20 / FIND-080: completing MFA is a sign-in; the account can have been
            // disabled, deleted or locked since the password step.
            if (await RefuseInactiveAccountAsync(userId) is { } refused)
            {
                return refused;
            }

            var preState = await _mfaService.GetMfaLockoutStateAsync(userId);
            if (preState.IsLockedOut)
            {
                return BuildLockedOutResponse(preState);
            }

            var result = await _mfaService.ValidateTotpCodeAsync(userId, request.Code);

            if (result.IsValid)
            {
                await _mfaService.ClearMfaLockoutAsync(userId);
                await _mfaService.RecordSuccessfulVerificationAsync(userId);

                // Issue trusted-device cookie iff the user opted in. We do
                // this BEFORE generating the auth tokens so a failure in
                // cookie issuance never silently denies trust without a
                // log entry.
                if (request.RememberDevice)
                {
                    await IssueTrustedDeviceCookieAsync(userId, HttpContext.RequestAborted);
                }

                // Generate full auth tokens so the frontend can complete login
                var authResponse = await GenerateAuthResponseAsync(userId);
                if (authResponse == null)
                {
                    return StatusCode(500, ApiResponse<TokenRefreshResponse>.InternalError("Failed to generate authentication tokens"));
                }

                return Ok(ApiResponse<TokenRefreshResponse>.Ok(authResponse, "MFA validation successful"));
            }

            var postState = await _mfaService.RegisterFailedMfaAttemptAsync(userId);
            if (postState.IsLockedOut)
            {
                return BuildLockedOutResponse(postState);
            }

            // Validation failed - return error with attempts info
            var errorMessage = result.ErrorMessage ?? "Invalid code. Please try again.";
            errorMessage = $"{errorMessage} {postState.RemainingAttempts} attempts remaining";

            return Ok(ApiResponse<TokenRefreshResponse>.Fail(errorMessage));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating MFA code for user {UserId}", userId);
            return StatusCode(500, ApiResponse<TokenRefreshResponse>.InternalError("An error occurred during MFA validation"));
        }
    }

    /// <summary>
    /// Validate a recovery code as an alternative to TOTP during login.
    /// Each recovery code can only be used once.
    /// On success, returns a full TokenRefreshResponse with JWT tokens and user data
    /// so the frontend can complete authentication.
    /// </summary>
    /// <param name="request">Request containing the recovery code</param>
    /// <returns>Full auth response on success, error details on failure</returns>
    [HttpPost("validate-recovery")]
    [AllowAnonymous] // Allow during login flow
    [MfaRateLimit]
    [ProducesResponseType(typeof(ApiResponse<TokenRefreshResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ApiResponse<TokenRefreshResponse>>> ValidateRecoveryCode([FromBody] ValidateRecoveryCodeRequest request)
    {
        if (!ModelState.IsValid)
        {
            return BadRequest(ApiResponse<TokenRefreshResponse>.ValidationError("Invalid request"));
        }

        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            // Check for temporary MFA token in header (set during login flow)
            // This is a JWT token, not a userId - we need to extract the sub claim
            var mfaToken = Request.Headers["X-MFA-Token"].FirstOrDefault();
            if (string.IsNullOrEmpty(mfaToken))
            {
                return Unauthorized(ApiResponse<TokenRefreshResponse>.Unauthorized("User identification required for recovery code validation"));
            }

            userId = ExtractUserIdFromMfaToken(mfaToken);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized(ApiResponse<TokenRefreshResponse>.Unauthorized("Invalid MFA token"));
            }
        }

        try
        {
            // Same cache-backed lockout as TOTP — recovery-code attempts share the
            // counter so an attacker can't bypass lockout by alternating endpoints.
            // S20 / FIND-080: completing MFA is a sign-in; the account can have been
            // disabled, deleted or locked since the password step.
            if (await RefuseInactiveAccountAsync(userId) is { } refused)
            {
                return refused;
            }

            var preState = await _mfaService.GetMfaLockoutStateAsync(userId);
            if (preState.IsLockedOut)
            {
                return BuildLockedOutResponse(preState);
            }

            var result = await _mfaService.ValidateRecoveryCodeAsync(userId, request.Code);

            if (result.IsValid)
            {
                await _mfaService.ClearMfaLockoutAsync(userId);
                await _mfaService.RecordSuccessfulVerificationAsync(userId);

                if (request.RememberDevice)
                {
                    await IssueTrustedDeviceCookieAsync(userId, HttpContext.RequestAborted);
                }

                // Generate full auth tokens so the frontend can complete login
                var authResponse = await GenerateAuthResponseAsync(userId);
                if (authResponse == null)
                {
                    return StatusCode(500, ApiResponse<TokenRefreshResponse>.InternalError("Failed to generate authentication tokens"));
                }

                return Ok(ApiResponse<TokenRefreshResponse>.Ok(authResponse, "Recovery code validation successful"));
            }

            var postState = await _mfaService.RegisterFailedMfaAttemptAsync(userId);
            if (postState.IsLockedOut)
            {
                return BuildLockedOutResponse(postState);
            }

            // Validation failed
            var errorMessage = result.ErrorMessage ?? "Invalid recovery code. Please try again.";
            return Ok(ApiResponse<TokenRefreshResponse>.Fail(errorMessage));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating recovery code for user {UserId}", userId);
            return StatusCode(500, ApiResponse<TokenRefreshResponse>.InternalError("An error occurred during recovery code validation"));
        }
    }

    /// <summary>
    /// Generate new recovery codes, replacing existing ones.
    /// Requires MFA to be enabled. The frontend calls this from the settings page
    /// where the user is already authenticated, so no TOTP verification is required here.
    /// </summary>
    /// <returns>New recovery codes</returns>
    [HttpPost("recovery-codes")]
    [ProducesResponseType(typeof(RecoveryCodesResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<RecoveryCodesResponse>>> GenerateRecoveryCodes()
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
        {
            return Unauthorized(ApiResponse<RecoveryCodesResponse>.Unauthorized("User not authenticated"));
        }

        try
        {
            // Generate new recovery codes
            var recoveryCodes = await _mfaService.GenerateRecoveryCodesAsync(userId);

            _logger.LogInformation("New recovery codes generated for user {UserId}", userId);

            return Ok(ApiResponse<RecoveryCodesResponse>.Ok(new RecoveryCodesResponse
            {
                RecoveryCodes = recoveryCodes,
                Message = "New recovery codes have been generated. Previous codes are now invalid. Store these codes in a safe place."
            }));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<RecoveryCodesResponse>.ValidationError(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating recovery codes for user {UserId}", userId);
            return StatusCode(500, ApiResponse<RecoveryCodesResponse>.InternalError("An error occurred while generating recovery codes"));
        }
    }

    [HttpGet("required")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(object), StatusCodes.Status200OK)]
    public IActionResult IsMfaRequired([FromQuery] string email)
    {
        // W2-18: always return `required:false` to prevent user enumeration.
        // The prior path returned the user's actual TwoFactorEnabled flag,
        // letting an attacker probe "does this email exist + has MFA". The
        // SPA already handles MFA via the 401 + WWW-Authenticate response
        // from POST /login (which carries an mfaToken when MFA is required);
        // a separate yes/no probe was never load-bearing.
        _ = email; // kept for SPA-shape compatibility; intentionally unused
        return Ok(ApiResponse<MfaRequiredResponse>.Ok(new MfaRequiredResponse(false)));
    }

    /// <summary>
    /// Extracts the user ID (sub claim) from a JWT MFA token.
    /// The MFA token is fully validated (signature, issuer, audience, lifetime)
    /// to prevent token forgery attacks.
    /// </summary>
    /// <summary>
    /// Builds an HTTP 423 Locked response for an MFA-locked account, including a
    /// Retry-After header (seconds) so clients can back off automatically.
    /// </summary>
    private ActionResult<ApiResponse<TokenRefreshResponse>> BuildLockedOutResponse(MfaLockoutState state)
    {
        var retryAfterSeconds = (int)Math.Ceiling((state.RetryAfter ?? MfaService.MfaLockoutDuration).TotalSeconds);
        if (retryAfterSeconds < 1) retryAfterSeconds = 1;
        Response.Headers["Retry-After"] = retryAfterSeconds.ToString();

        var endTime = state.LockoutEndTime?.ToString("u") ?? "later";
        var message = $"Too many failed MFA attempts. Account is locked. Try again at {endTime} UTC.";

        return StatusCode(StatusCodes.Status423Locked, new ApiResponse<TokenRefreshResponse>
        {
            Success = false,
            Message = message,
            Data = null,
        });
    }

    /// <summary>S20: 403 with the sign-in error code when the account may not start a session; otherwise null.</summary>
    private async Task<ObjectResult?> RefuseInactiveAccountAsync(string userId)
    {
        var user = await _userManager.FindByIdAsync(userId);
        var access = await _accountAccess.CanSignInAsync(user, AccountAccessPurpose.NewSession, HttpContext.RequestAborted);
        if (access == AccountAccess.Allowed)
        {
            return null;
        }

        _logger.LogWarning("MFA sign-in refused for user {UserId}: account {Access}", userId, access);
        return access == AccountAccess.LockedOut
            ? StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                "Account is locked out. Please try again later.", "ACCOUNT_LOCKED"))
            : StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                "Account is disabled. Please contact support.", "ACCOUNT_DISABLED"));
    }

    private string? ExtractUserIdFromMfaToken(string mfaToken)
    {
        return _jwtTokenService.ValidateMfaToken(mfaToken);
    }

    /// <summary>
    /// Generates a full authentication response (JWT tokens + user data) for a user.
    /// Called after successful MFA validation to complete the login flow.
    /// </summary>
    private async Task<TokenRefreshResponse?> GenerateAuthResponseAsync(string userId)
    {
        try
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                _logger.LogWarning("User {UserId} not found during MFA auth response generation", userId);
                return null;
            }

            // W2-11: single source for minting session tokens.
            var session = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
            {
                User = user,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            });

            user.LastLoginDate = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            // Look up the application User profile to get real FirstName/LastName
            var userProfile = await _userService.GetUserAsync(user.Id);
            var firstName = userProfile?.FirstName ?? string.Empty;
            var lastName = userProfile?.LastName ?? string.Empty;

            return new TokenRefreshResponse
            {
                Token = session.AccessToken,
                RefreshToken = session.RawRefreshToken,
                User = new UserDto
                {
                    Id = user.Id,
                    Email = user.Email ?? string.Empty,
                    FirstName = firstName,
                    LastName = lastName
                },
                RequiresMfa = false
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to generate auth response for user {UserId}", userId);
            return null;
        }
    }

    // ── Trusted-device management ───────────────────────────────────────

    /// <summary>
    /// List trusted devices for the authenticated user. Used by the
    /// security settings page so the user can review and revoke
    /// "remembered" devices.
    /// </summary>
    [HttpGet("trusted-devices")]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<TrustedDeviceDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<IReadOnlyList<TrustedDeviceDto>>>> ListTrustedDevices(
        CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(ApiResponse<IReadOnlyList<TrustedDeviceDto>>.Unauthorized("User not authenticated"));

        var devices = await _trustedDeviceService.ListAsync(userId, ct);
        return Ok(ApiResponse<IReadOnlyList<TrustedDeviceDto>>.Ok(devices, "Trusted devices retrieved"));
    }

    /// <summary>
    /// Revoke trust from a single device. Idempotent — revoking an
    /// already-revoked device returns success.
    /// </summary>
    [HttpDelete("trusted-devices/{id:guid}")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ApiResponse<object>>> RevokeTrustedDevice(Guid id, CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));

        var ok = await _trustedDeviceService.RevokeAsync(userId, id, ct);
        if (!ok)
            return NotFound(ApiResponse<object>.Fail("Trusted device not found", "NOT_FOUND"));

        return Ok(ApiResponse<object>.Ok(new { id }, "Trusted device revoked"));
    }

    /// <summary>
    /// Revoke trust from every device. Useful for "I lost my laptop"
    /// flows.
    /// </summary>
    [HttpDelete("trusted-devices")]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<ApiResponse<object>>> RevokeAllTrustedDevices(CancellationToken ct)
    {
        var userId = GetCurrentUserId();
        if (string.IsNullOrEmpty(userId))
            return Unauthorized(ApiResponse<object>.Unauthorized("User not authenticated"));

        var revoked = await _trustedDeviceService.RevokeAllAsync(userId, ct);
        // Also clear the caller's own cookie so the current browser
        // doesn't keep presenting a now-revoked token.
        Response.Cookies.Delete(TrustedDeviceCookieName, new CookieOptions { Path = "/" });
        return Ok(ApiResponse<object>.Ok(new { revoked }, $"Revoked {revoked} trusted devices"));
    }

    /// <summary>
    /// Generate, persist, and Set-Cookie a trusted-device token for the
    /// caller. <c>Secure</c> is relaxed to <c>SameAsRequest</c> in test
    /// environments so the e2e stack (which uses plain HTTP between
    /// Playwright and the backend) can round-trip the cookie.
    /// </summary>
    private async Task IssueTrustedDeviceCookieAsync(string userId, CancellationToken ct)
    {
        var userAgent = Request.Headers.UserAgent.ToString();
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        var raw = await _trustedDeviceService.RegisterAsync(userId, userAgent, ip, TrustedDeviceTtl, ct);

        Response.Cookies.Append(TrustedDeviceCookieName, raw, new CookieOptions
        {
            HttpOnly = true,
            Secure = _env.IsAnyTestEnvironment() ? Request.IsHttps : true,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = DateTimeOffset.UtcNow.Add(TrustedDeviceTtl),
            MaxAge = TrustedDeviceTtl,
        });
    }
}

public record MfaDisableResponse(string Message);
public record MfaRequiredResponse(bool Required);
