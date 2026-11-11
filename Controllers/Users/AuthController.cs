using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Filters;
using SailNexus.Infrastructure;
using SailNexus.Infrastructure.Logging;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Services.Audit;
using SailNexus.Services.Users;

namespace SailNexus.Controllers.Users;

/// <summary>
/// Core auth flow: login / register / dev-session, logout, current-user
/// profile read/write, password change + reset, email verification,
/// token refresh, CSRF token, GDPR data export, and account
/// soft-delete. OAuth flows live in <see cref="AuthOAuthController"/>;
/// active-session listing / revocation lives in
/// <see cref="AuthSessionsController"/>. Shared session bookkeeping
/// (UA/IP/device row + sn_session_id cookie) is delegated to
/// <see cref="IAuthSessionTrackingService"/> so this controller and
/// <see cref="AuthSessionsController"/> can stay narrow without a
/// partial-class scheme or shared base class. Auth attributes are
/// applied per-endpoint — there is no class-level <c>[Authorize]</c>
/// — so anonymous and authenticated endpoints are both visible at the
/// call site (security-critical: do not loosen any of these).
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IUserManager _userManager;
    private readonly IAdminAuditWriter _adminAuditWriter;
    private readonly ILogger<AuthController> _logger;
    private readonly CsrfProtectionOptions _csrfOptions;
    private readonly ISecurityGeographyService _securityGeographyService;
    private readonly SailboatNexusContext _dbContext;
    private readonly UserManager<ApplicationUser> _identityUserManager;
    private readonly IAuthSessionTrackingService _sessionTracking;
    private readonly IRefreshTokenStore _refreshTokenStore;
    private readonly IJwtRevocationStore _jwtRevocationStore;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly ISignInPolicy _signInPolicy;
    private readonly IAccountAccessPolicy _accountAccess;

    public AuthController(
        IUserManager userManager,
        IAdminAuditWriter adminAuditWriter,
        ILogger<AuthController> logger,
        CsrfProtectionOptions csrfOptions,
        ISecurityGeographyService securityGeographyService,
        SailboatNexusContext dbContext,
        UserManager<ApplicationUser> identityUserManager,
        IAuthSessionTrackingService sessionTracking,
        IRefreshTokenStore refreshTokenStore,
        IJwtRevocationStore jwtRevocationStore,
        IAuthTokenIssuer authTokenIssuer,
        ISignInPolicy signInPolicy,
        IAccountAccessPolicy accountAccess)
    {
        _userManager = userManager;
        _adminAuditWriter = adminAuditWriter;
        _logger = logger;
        _csrfOptions = csrfOptions;
        _securityGeographyService = securityGeographyService;
        _dbContext = dbContext;
        _identityUserManager = identityUserManager;
        _sessionTracking = sessionTracking;
        _refreshTokenStore = refreshTokenStore;
        _jwtRevocationStore = jwtRevocationStore;
        _authTokenIssuer = authTokenIssuer;
        _signInPolicy = signInPolicy;
        _accountAccess = accountAccess;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [LoginRateLimit]
    public async Task<ActionResult<ApiResponse<TokenRefreshResponse>>> Login([FromBody] UserLoginRequest request)
    {
        _logger.LogInformation("Login attempt for email: {Email}", LogRedaction.MaskEmail(request?.Email));

        if (request == null || string.IsNullOrEmpty(request.Email) || string.IsNullOrEmpty(request.Password))
        {
            _logger.LogWarning("Invalid login request - missing email or password");
            // W2-9: align HTTP semantics — validation failure is 400 Bad Request,
            // not 200 OK + success=false (which audit middleware can't distinguish
            // from a real success).
            return BadRequest(ApiResponse<TokenRefreshResponse>.Fail("Email and password are required", "INVALID_REQUEST"));
        }

        try
        {
            var result = await _userManager.LoginAsync(request);
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userAgent = Request.Headers.UserAgent.ToString();

            if (result.Success && result.User != null)
            {
                // Record login location for geo anomaly detection
                try
                {
                    var loginLocation = await _securityGeographyService.RecordLoginLocationAsync(
                        result.User.Id,
                        ipAddress,
                        userAgent,
                        isSuccessful: true);

                    // Check for high-risk anomalies
                    if (loginLocation.IsFlaggedAsAnomaly && loginLocation.AnomalyScore >= 80)
                    {
                        _logger.LogWarning(
                            "High-risk login anomaly detected for user {UserId}. Score: {Score}, Reason: {Reason}",
                            result.User.Id, loginLocation.AnomalyScore, loginLocation.AnomalyReason);
                    }
                }
                catch (Exception geoEx)
                {
                    // Don't fail login if geo detection fails - just log it
                    _logger.LogWarning(geoEx, "Failed to record login location for user {UserId}", result.User.Id);
                }

                // S14: the shared post-first-factor decision (same policy as
                // OAuth sign-in), re-applied here with the browser's
                // trusted-device cookie, which UserManager cannot see.
                var identityUser = await _identityUserManager.FindByIdAsync(result.User.Id);
                if (identityUser == null)
                {
                    _logger.LogWarning("Identity user {UserId} not found after successful password check", result.User.Id);
                    return StatusCode(500, ApiResponse<TokenRefreshResponse>.Fail("Failed to issue tokens"));
                }

                Request.Cookies.TryGetValue(MfaController.TrustedDeviceCookieName, out var trustedCookie);
                var decision = await _signInPolicy.DecideAsync(identityUser, trustedCookie, HttpContext.RequestAborted);

                if (decision.Requirement == SignInRequirement.MfaSetup)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                        "Two-factor authentication setup is required before you can log in. Please contact your administrator or set up 2FA.",
                        "MFA_SETUP_REQUIRED"));
                }
                if (decision.Requirement == SignInRequirement.AccountDisabled)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                        "Account is disabled. Please contact support.", "ACCOUNT_DISABLED"));
                }
                if (decision.Requirement == SignInRequirement.AccountLocked)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                        "Account is locked out. Please try again later.", "ACCOUNT_LOCKED"));
                }

                if (decision.Requirement == SignInRequirement.MfaChallenge)
                {
                    // Only the limited MFA-pending token (5 min, no roles) leaves
                    // before the second factor; never an access token.
                    var mfaToken = !string.IsNullOrEmpty(result.MfaToken)
                        ? result.MfaToken
                        : await _signInPolicy.CreateMfaChallengeTokenAsync(identityUser);

                    return Ok(ApiResponse<TokenRefreshResponse>.Ok(new TokenRefreshResponse
                    {
                        Token = null,
                        RefreshToken = null,
                        User = result.User,
                        RequiresMfa = true,
                        MfaToken = mfaToken
                    }, "MFA verification required"));
                }

                if (decision.SatisfiedByTrustedDevice)
                {
                    // UserManager withholds the session when MFA is enrolled,
                    // so the trusted-device path mints it here — the same
                    // issuer MfaController uses after a successful validation.
                    // The issuer also records the session row (S18).
                    var trustedSession = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
                    {
                        User = identityUser,
                        RememberMe = request.RememberMe,
                        IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    });

                    identityUser.LastLoginDate = DateTime.UtcNow;
                    await _identityUserManager.UpdateAsync(identityUser);

                    return Ok(ApiResponse<TokenRefreshResponse>.Ok(new TokenRefreshResponse
                    {
                        Token = trustedSession.AccessToken,
                        RefreshToken = trustedSession.RawRefreshToken,
                        User = result.User,
                        RequiresMfa = false,
                    }, result.Message));
                }

                // Log successful login
                await _adminAuditWriter.LogAdminActionAsync(
                    result.User.Id,
                    request.Email,
                    "Login",
                    "User",
                    null,
                    "User logged in successfully",
                    ipAddress: ipAddress,
                    userAgent: userAgent,
                    isSuccessful: true);

                // S18: the session row and the sn_session_id cookie were written
                // by AuthTokenIssuer when UserManager minted the tokens, linked to
                // the sign-in's refresh family (the token's sid).

                return Ok(ApiResponse<TokenRefreshResponse>.Ok(new TokenRefreshResponse
                {
                    Token = result.Token,
                    RefreshToken = result.RefreshToken,
                    User = result.User,
                    RequiresMfa = false
                }, result.Message));
            }

            // Record failed login attempt for geo monitoring
            if (!string.IsNullOrEmpty(ipAddress))
            {
                try
                {
                    // For failed logins, we can't associate with a user, but we can track the IP
                    await _securityGeographyService.RecordLoginLocationAsync(
                        "anonymous",
                        ipAddress,
                        userAgent,
                        isSuccessful: false);
                }
                catch (Exception geoEx)
                {
                    _logger.LogWarning(geoEx, "Failed to record failed login location");
                }
            }

            // Log failed login
            await _adminAuditWriter.LogAdminActionAsync(
                "unknown",
                request.Email,
                "LoginFailed",
                "User",
                null,
                $"Login failed: {result.Message}",
                ipAddress: ipAddress,
                userAgent: userAgent,
                isSuccessful: false,
                errorMessage: result.Message);

            // Return proper HTTP status codes so audit middleware can distinguish failures
            var statusCode = result.ErrorCode switch
            {
                "ACCOUNT_LOCKED" => StatusCodes.Status403Forbidden,
                "SIGNIN_NOT_ALLOWED" => StatusCodes.Status403Forbidden,
                "MFA_SETUP_REQUIRED" => StatusCodes.Status403Forbidden,
                _ => StatusCodes.Status401Unauthorized
            };
            return StatusCode(statusCode, ApiResponse<TokenRefreshResponse>.Fail(result.Message, result.ErrorCode));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login for {Email}", request?.Email ?? "unknown");
            return StatusCode(StatusCodes.Status500InternalServerError, ApiResponse<TokenRefreshResponse>.Fail("Login failed", "LOGIN_ERROR"));
        }
    }

    [HttpPost("register")]
    [AllowAnonymous]
    [RegisterRateLimit]
    public async Task<ActionResult<ApiResponse<UserDto>>> Register([FromBody] UserRegistrationRequest request)
    {
        try
        {
            var result = await _userManager.RegisterAsync(request);

            if (result.Success)
            {
                return Ok(ApiResponse<UserDto>.Ok(result.User, result.Message));
            }

            // W2-9: use proper HTTP semantics. Validation/conflict failures are 4xx,
            // not 200+success=false.
            var statusCode = result.ErrorCode switch
            {
                "EMAIL_EXISTS" or "USERNAME_EXISTS" => StatusCodes.Status409Conflict,
                "VALIDATION_ERROR" or "INVALID_REQUEST" => StatusCodes.Status400BadRequest,
                _ => StatusCodes.Status400BadRequest,
            };
            return StatusCode(statusCode, ApiResponse<UserDto>.Fail(result.Message, result.ErrorCode,
                result.Errors?.ToArray()));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration for {Email}", request.Email);
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse<UserDto>.Fail("Registration failed", "REGISTRATION_ERROR"));
        }
    }


    /// <summary>
    /// Development-only: mint a JWT for a configured test user so autonomy
    /// Playwright sessions can drive the app as an authenticated user
    /// without going through the login form.
    ///
    /// Guarded TRIPLE:
    ///   1. <c>ASPNETCORE_ENVIRONMENT == "Development"</c> (checked at request
    ///      time, not at build time — a prod container with this assembly
    ///      deployed still returns 404)
    ///   2. Request must come from loopback (127.0.0.1/::1). External
    ///      callers get 404 even in dev.
    ///   3. The target email must appear in the <c>Autonomy:QaTestUsers</c>
    ///      allow-list in configuration. Unknown emails → 404.
    ///
    /// Returns the same shape as /api/auth/login so qa_auth.py can consume
    /// the response with no special case.
    /// </summary>
    [HttpPost("dev-session")]
    [AllowAnonymous]
    public async Task<ActionResult<ApiResponse<TokenRefreshResponse>>> MintDevSession(
        [FromBody] TestTokenRequest request)
    {
        var hostEnv = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var config = HttpContext.RequestServices.GetRequiredService<IConfiguration>();

        if (!hostEnv.IsDevelopment())
        {
            return NotFound();
        }

        var remoteIp = HttpContext.Connection.RemoteIpAddress;
        var isLoopback = remoteIp != null
            && (System.Net.IPAddress.IsLoopback(remoteIp) || remoteIp.ToString() == "::ffff:127.0.0.1");
        if (!isLoopback)
        {
            return NotFound();
        }

        var email = request?.Email?.Trim();
        if (string.IsNullOrEmpty(email))
        {
            return BadRequest(ApiResponse<TokenRefreshResponse>.Fail("email required", "INVALID_REQUEST"));
        }

        var allowed = config.GetSection("Autonomy:QaTestUsers").Get<string[]>() ?? Array.Empty<string>();
        if (!allowed.Any(a => string.Equals(a, email, StringComparison.OrdinalIgnoreCase)))
        {
            _logger.LogWarning("dev-session request for non-allowlisted email: {Email}", LogRedaction.MaskEmail(email));
            return NotFound();
        }

        try
        {
            var user = await _identityUserManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new ApplicationUser { Email = email, UserName = email, EmailConfirmed = true };
                var created = await _identityUserManager.CreateAsync(user, Guid.NewGuid().ToString() + "!Aa1");
                if (!created.Succeeded)
                {
                    var err = string.Join("; ", created.Errors.Select(e => e.Description));
                    return StatusCode(500, ApiResponse<TokenRefreshResponse>.Fail($"auto-provision failed: {err}", "PROVISION_ERROR"));
                }
            }
            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                await _identityUserManager.UpdateAsync(user);
            }

            // S20: dev-session is a sign-in like any other.
            var access = await _accountAccess.CanSignInAsync(user, AccountAccessPurpose.NewSession, HttpContext.RequestAborted);
            if (access != AccountAccess.Allowed)
            {
                _logger.LogWarning("dev-session refused for {Email}: account {Access}", LogRedaction.MaskEmail(email), access);
                return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<TokenRefreshResponse>.Fail(
                    "Account is not allowed to sign in.",
                    access == AccountAccess.LockedOut ? "ACCOUNT_LOCKED" : "ACCOUNT_DISABLED"));
            }

            // W2-11: single source for minting session tokens.
            var session = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
            {
                User = user,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            });

            user.LastLoginDate = DateTime.UtcNow;
            await _identityUserManager.UpdateAsync(user);

            _logger.LogInformation("Issued dev-session token for {Email}", LogRedaction.MaskEmail(email));
            return Ok(ApiResponse<TokenRefreshResponse>.Ok(new TokenRefreshResponse
            {
                Token = session.AccessToken,
                RefreshToken = session.RawRefreshToken,
                Success = true,
                User = new UserDto { Id = user.Id, Email = user.Email ?? email }
            }));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "dev-session failed for {Email}", LogRedaction.MaskEmail(email));
            return StatusCode(500, ApiResponse<TokenRefreshResponse>.Fail("dev-session failed", "DEV_SESSION_ERROR"));
        }
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<object>>> Logout()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var sessionId = SessionClaims.GetSessionId(User);
            if (!string.IsNullOrEmpty(userId) && sessionId is { } sid)
            {
                // S18 / FIND-098: logout ends THIS session only — its refresh
                // family and its sid. The user's other devices stay signed in;
                // signing out everywhere is the sign-out-others action.
                await _sessionTracking.EndSessionAsync(userId, sid, "logout");
                _logger.LogInformation("User {UserId} logged out of session {SessionId}", userId, sid);
            }
            else if (!string.IsNullOrEmpty(userId))
            {
                // A token minted before S18 names no session; nothing on the
                // server can tell its refresh token from the user's others, so
                // the SPA's local sign-out stands and the token ages out.
                _logger.LogInformation("User {UserId} logged out with a session-less token", userId);
            }

            return Ok(ApiResponse<object>.Ok(new { }, "Logged out successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during logout");
            return Ok(ApiResponse<object>.Fail("Logout failed", "LOGOUT_ERROR"));
        }
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserDto>>> GetCurrentUser()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Ok(ApiResponse<UserDto>.Fail("User not authenticated", "UNAUTHORIZED"));
            }

            var userDto = await _userManager.GetUserProfileAsync(userId);
            return Ok(ApiResponse<UserDto>.Ok(userDto, "User retrieved successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting current user");
            return Ok(ApiResponse<UserDto>.Fail("Failed to get user information", "GET_USER_ERROR"));
        }
    }

    [HttpPut("profile")]
    [Authorize]
    public async Task<ActionResult<ApiResponse<UserDto>>> UpdateProfile([FromBody] UpdateProfileRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Ok(ApiResponse<UserDto>.Fail("User not authenticated", "UNAUTHORIZED"));
            }

            var userDto = new UserDto
            {
                FirstName = request.FirstName ?? "",
                LastName = request.LastName ?? "",
                Email = request.Email ?? "",
                Phone = request.Phone,
                Location = request.Location,
                Bio = request.Bio,
                BoatingExperience = request.BoatingExperience,
                PreferredBoatTypes = request.PreferredBoatTypes,
                SailingCertifications = request.SailingCertifications,
                Avatar = request.Avatar
            };

            await _userManager.UpdateUserProfileAsync(userId, userDto);
            var updatedUser = await _userManager.GetUserProfileAsync(userId);

            return Ok(ApiResponse<UserDto>.Ok(updatedUser, "Profile updated successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating profile");
            return Ok(ApiResponse<UserDto>.Fail("Profile update failed", "UPDATE_ERROR"));
        }
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult> ChangePassword([FromBody] PasswordChangeRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            // S19 / FIND-078: every session ends and the caller gets a new one; the new
            // pair is the response, which the SPA stores so the actor stays signed in.
            var tokens = await _userManager.ChangePasswordAsync(
                userId,
                request,
                callerTokenLifetime: ReadCallerTokenLifetime(),
                ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString());
            return Ok(ApiResponse<SessionTokensDto>.Ok(tokens, "Password changed successfully"));
        }
        catch (ArgumentException)
        {
            return Unauthorized();
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(ApiResponse<SessionTokensDto>.Fail(ex.Message, "VALIDATION_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing password");
            return StatusCode(500, ApiResponse<SessionTokensDto>.Fail("Password change failed", "INTERNAL_ERROR"));
        }
    }

    /// <summary>The caller's access-token lifetime (exp - iat), when both claims are present.</summary>
    private TimeSpan? ReadCallerTokenLifetime()
    {
        if (long.TryParse(User.FindFirst(JwtRegisteredClaimNames.Iat)?.Value, out var iat)
            && long.TryParse(User.FindFirst(JwtRegisteredClaimNames.Exp)?.Value, out var exp)
            && exp > iat)
        {
            return TimeSpan.FromSeconds(exp - iat);
        }
        return null;
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    [PasswordResetRateLimit]
    public async Task<ActionResult<ApiResponse<object>>> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            await _userManager.SendPasswordResetEmailAsync(request.Email);

            // Always return success to prevent email enumeration attacks
            return Ok(ApiResponse<object>.Ok(new { },
                "If an account with that email exists, a password reset link has been sent."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending password reset email for {Email}", request.Email);
            return Ok(ApiResponse<object>.Ok(new { },
                "If an account with that email exists, a password reset link has been sent."));
        }
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    [PasswordResetRateLimit]
    public async Task<ActionResult<ApiResponse<object>>> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<object>.ValidationError("Invalid reset request"));
            }

            if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return BadRequest(ApiResponse<object>.ValidationError("token and newPassword are required"));
            }

            // W2-1: accept either email (canonical, what the reset link
            // embeds) or userId (legacy callers). The SPA now sends email
            // because user IDs are GUIDs the user shouldn't have to know.
            string? userIdToReset = request.UserId;
            if (string.IsNullOrWhiteSpace(userIdToReset) && !string.IsNullOrWhiteSpace(request.Email))
            {
                var resolved = await _identityUserManager.FindByEmailAsync(request.Email);
                userIdToReset = resolved?.Id;
            }

            if (string.IsNullOrWhiteSpace(userIdToReset))
            {
                // Don't reveal whether the email exists — same generic
                // "reset failed" response either way. Timing equalised by
                // ResetPasswordAsync below (best-effort).
                return BadRequest(ApiResponse<object>.Fail("Password reset failed", "RESET_ERROR"));
            }

            var result = await _userManager.ResetPasswordAsync(userIdToReset, request.Token, request.NewPassword);

            if (result)
            {
                return Ok(ApiResponse<object>.Ok(new { }, "Password reset successfully"));
            }

            // W2-9: align HTTP semantics — failed reset is 400, not 200+Fail.
            return BadRequest(ApiResponse<object>.Fail("Password reset failed", "RESET_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password");
            return StatusCode(StatusCodes.Status500InternalServerError,
                ApiResponse<object>.Fail("Password reset failed", "RESET_ERROR"));
        }
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    [EmailVerificationRateLimit]
    public async Task<ActionResult<ApiResponse<object>>> VerifyEmail([FromBody] VerifyEmailRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var isVerified = await _userManager.VerifyEmailAsync(request.UserId, request.Token);

            if (isVerified)
            {
                return Ok(ApiResponse<object>.Ok(new { }, "Email verified successfully"));
            }

            return Ok(ApiResponse<object>.Fail("Email verification failed", "VERIFY_ERROR"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verifying email");
            return Ok(ApiResponse<object>.Fail("Email verification failed", "VERIFY_ERROR"));
        }
    }

    [HttpPost("resend-verification")]
    [AllowAnonymous]
    [EmailVerificationRateLimit]
    public async Task<ActionResult<ApiResponse<object>>> ResendEmailVerification([FromBody] ResendVerificationRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            await _userManager.ResendEmailVerificationAsync(request.Email);

            // Always return success to prevent email enumeration attacks
            return Ok(ApiResponse<object>.Ok(new { },
                "If an account with that email exists, a verification email has been sent."));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resending verification email for {Email}", request.Email);
            return Ok(ApiResponse<object>.Ok(new { },
                "If an account with that email exists, a verification email has been sent."));
        }
    }

    [HttpPost("refresh-token")]
    [AllowAnonymous]
    [RefreshTokenRateLimit]
    public async Task<ActionResult<ApiResponse<TokenRefreshResponse>>> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        _logger.LogInformation("Token refresh attempt");

        if (request == null || string.IsNullOrEmpty(request.RefreshToken))
        {
            _logger.LogWarning("Invalid refresh token request");
            return Ok(ApiResponse<TokenRefreshResponse>.Fail("Invalid refresh token request", "INVALID_REQUEST"));
        }

        try
        {
            var result = await _userManager.RefreshTokenAsync(request);

            if (result.Success)
            {
                // Track UA/IP on every refresh-token issuance: bump the row of
                // the rotated family (S18: the session the token belongs to), or
                // create one for a pre-S18 family so the device shows up in
                // /api/auth/sessions and can be revoked.
                if (result.User != null && result.SessionId is { } refreshedSessionId)
                {
                    try
                    {
                        await _sessionTracking.TouchOrCaptureSessionAsync(result.User.Id, refreshedSessionId);
                    }
                    catch (Exception sessEx)
                    {
                        _logger.LogWarning(sessEx, "Failed to touch user session on refresh for {UserId}", result.User.Id);
                    }
                }

                return Ok(ApiResponse<TokenRefreshResponse>.Ok(new TokenRefreshResponse
                {
                    Token = result.Token,
                    RefreshToken = result.RefreshToken,
                    User = result.User
                }, result.Message));
            }

            return Ok(ApiResponse<TokenRefreshResponse>.Fail(result.Message, result.ErrorCode));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during token refresh");
            return Ok(ApiResponse<TokenRefreshResponse>.Fail("Token refresh failed", "REFRESH_ERROR"));
        }
    }

    /// <summary>
    /// Get CSRF token for SPA frontend.
    /// This endpoint sets the CSRF cookie and returns the token value.
    /// The frontend should call this endpoint on app initialization and store the token
    /// to include in the X-XSRF-TOKEN header for state-changing requests.
    /// </summary>
    /// <remarks>
    /// For SPA applications:
    /// 1. Call this endpoint on app initialization (e.g., in main.ts or App.svelte)
    /// 2. The endpoint sets a cookie named XSRF-TOKEN (readable by JavaScript)
    /// 3. For each POST/PUT/DELETE/PATCH request, include the token in the X-XSRF-TOKEN header
    /// 4. The CSRF middleware validates the header token against the cookie token
    ///
    /// Note: This endpoint is not needed if your SPA only uses Bearer token authentication,
    /// as Bearer tokens already provide CSRF protection (they're not automatically sent by browsers).
    /// </remarks>
    [HttpGet("csrf-token")]
    [AllowAnonymous]
    public ActionResult<ApiResponse<CsrfTokenResponse>> GetCsrfToken()
    {
        // Issue (or re-affirm) the double-submit token cookie and hand the SPA
        // the value to echo in the X-XSRF-TOKEN header. The token is a plain
        // random value with no tie to the authenticated principal, so it stays
        // valid across login / logout / impersonation — no rotation needed.
        var token = CsrfDoubleSubmit.IssueToken(HttpContext, _csrfOptions);

        return Ok(ApiResponse<CsrfTokenResponse>.Ok(new CsrfTokenResponse
        {
            Token = token,
            HeaderName = _csrfOptions.HeaderName,
            CookieName = _csrfOptions.CookieName
        }, "CSRF token generated successfully"));
    }

    [HttpGet("export-data")]
    [Authorize]
    public async Task<IActionResult> ExportData()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            // Find the user in the application database
            var user = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.AspNetUserId == userId);

            if (user == null)
            {
                return Ok(ApiResponse<object>.Fail("User not found", "NOT_FOUND"));
            }

            // Aggregate user data
            var favorites = await _dbContext.UserFavorites
                .Include(f => f.BoatListing)
                .Where(f => f.UserId == user.Id)
                .Select(f => new FavoriteExportDto
                {
                    BoatListingId = f.BoatListingId,
                    BoatName = f.BoatListing != null ? f.BoatListing.Title : null,
                    AddedDate = f.CreatedDate
                })
                .ToListAsync();

            var savedSearches = await _dbContext.SavedSearches
                .Where(s => s.UserId == user.Id)
                .Select(s => new SavedSearchExportDto
                {
                    Name = s.Name,
                    SearchCriteria = s.SearchCriteria,
                    CreatedDate = s.CreatedDate
                })
                .ToListAsync();

            // GDPR export of alert subscriptions. The new AlertSubscription
            // table stores criteria as JSON; we export name + kind + created
            // date for legibility. Full criteria JSON is intentionally not
            // exported — it would dump an opaque shape users can't interpret.
            var priceAlerts = await _dbContext.AlertSubscriptions
                .Where(s => s.UserId == user.Id && s.DeletedAt == null)
                .Select(s => new PriceAlertExportDto
                {
                    BoatListingId = null,
                    BoatName = s.Name,
                    TargetPrice = null,
                    CreatedDate = s.CreatedAt
                })
                .ToListAsync();

            var exportData = new UserDataExportDto
            {
                Profile = new UserProfileExportDto
                {
                    Email = user.Email ?? "",
                    FirstName = user.FirstName ?? "",
                    LastName = user.LastName ?? "",
                    Bio = user.Bio,
                    CreatedDate = user.CreatedDate,
                    LastLoginDate = user.LastLoginDate
                },
                Favorites = favorites,
                SavedSearches = savedSearches,
                PriceAlerts = priceAlerts,
                ExportedAt = DateTime.UtcNow
            };

            var jsonBytes = JsonSerializer.SerializeToUtf8Bytes(exportData, new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            var fileName = $"sailnexus-data-export-{DateTime.UtcNow:yyyy-MM-dd}.json";
            return File(jsonBytes, "application/json", fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error exporting user data");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to export data", "EXPORT_ERROR"));
        }
    }

    [HttpPost("revoke-other-sessions")]
    [Authorize]
    public async Task<IActionResult> RevokeOtherSessions()
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            // S19 / FIND-078 / FIND-079: every session except the caller's ends — its row, its
            // refresh family and its sid — so a token another device mints AFTER the caller's
            // dies too (the old iat-1 cutoff let it live), and the caller's own refresh token is
            // untouched (it used to be revoked with the rest, signing the actor out). The caller's
            // iat still sets a cutoff one second before it, which is the only thing that reaches a
            // pre-S18 access token with no sid; it cannot touch the caller's own tokens.
            var revokedCount = await _sessionTracking.RevokeOtherSessionsAsync(
                userId,
                SessionClaims.GetSessionId(User),
                _sessionTracking.TryReadCurrentSessionId(),
                SessionClaims.GetIssuedAtUtc(User),
                "revoke_other_sessions",
                HttpContext.RequestAborted);

            _logger.LogInformation("User {UserId} revoked {Count} other sessions", userId, revokedCount);

            return Ok(ApiResponse<object>.Ok(
                new
                {
                    message = "All other sessions have been revoked",
                    revokedCount,
                },
                "Sessions revoked successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking other sessions");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to revoke sessions", "REVOKE_ERROR"));
        }
    }

    [HttpDelete("account")]
    [Authorize]
    public async Task<IActionResult> DeleteAccount([FromBody] DeleteAccountRequest request)
    {
        try
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            if (request == null || request.ConfirmationText != "DELETE")
            {
                return Ok(ApiResponse<object>.Fail(
                    "You must type 'DELETE' to confirm account deletion",
                    "CONFIRMATION_REQUIRED"));
            }

            // S20 / FIND-080: the ApplicationUser row is the one account-state
            // truth every sign-in path reads. Self-delete used to flip only the
            // domain User.IsActive, which nothing checks, so the password still
            // signed in.
            var identityUser = await _identityUserManager.FindByIdAsync(userId);
            if (identityUser == null)
            {
                return Ok(ApiResponse<object>.Fail("User not found", "NOT_FOUND"));
            }

            // Soft-delete: deactivate the account (the row stays, so the email
            // stays taken and an administrator can restore it).
            identityUser.IsActive = false;
            var update = await _identityUserManager.UpdateAsync(identityUser);
            if (!update.Succeeded)
            {
                _logger.LogError("Self-delete failed to deactivate user {UserId}: {Errors}",
                    userId, string.Join("; ", update.Errors.Select(e => e.Description)));
                return StatusCode(500, ApiResponse<object>.Fail("Failed to delete account", "DELETE_ERROR"));
            }

            // The domain profile mirrors the flag for display only.
            var user = await _dbContext.Users
                .FirstOrDefaultAsync(u => u.AspNetUserId == userId);
            if (user != null)
            {
                user.IsActive = false;
                await _dbContext.SaveChangesAsync();
            }

            // End every session (rows, refresh families, sids) and drop the cached state.
            await _accountAccess.RevokeAccessAsync(userId, "account_deleted");

            // Log the account deletion
            var ipAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userAgent = Request.Headers.UserAgent.ToString();
            await _adminAuditWriter.LogAdminActionAsync(
                userId,
                identityUser.Email ?? "unknown",
                "AccountDeleted",
                "User",
                null,
                "User requested account deletion (soft-delete)",
                ipAddress: ipAddress,
                userAgent: userAgent,
                isSuccessful: true);

            _logger.LogInformation("User {UserId} account soft-deleted", userId);

            return Ok(ApiResponse<object>.Ok(new { }, "Account deleted successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user account");
            return StatusCode(500, ApiResponse<object>.Fail("Failed to delete account", "DELETE_ERROR"));
        }
    }
}
