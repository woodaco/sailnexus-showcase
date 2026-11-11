using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using SailNexus.Data;
using SailNexus.DTOs.Users;
using SailNexus.Managers.Abstract;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Models.Subscription;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Boats.CloudStorage;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;

namespace SailNexus.Managers.Concrete;

public class UserManager : IUserManager
{
    // Timing-attack mitigation delay range (ms) — mirrors typical
    // token-generation + email-dispatch latency so attackers can't
    // distinguish "user exists" from "user does not exist" branches.
    private const int TimingEqualizationMinMs = 180;
    private const int TimingEqualizationMaxMs = 320;

    private readonly IUserRepository _userRepository;
    private readonly UserManager<ApplicationUser> _identityUserManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly SailboatNexusContext _context;
    private readonly IConfiguration _configuration;
    private readonly ITransactionalEmailService _notificationService;
    private readonly ICloudImageUploader _imageStorageService;
    private readonly IEmailService _emailService;
    private readonly IJwtTokenService _jwtTokenService;
    private readonly IRefreshTokenStore _refreshTokenStore;
    private readonly IJwtRevocationStore _jwtRevocationStore;
    private readonly IAuthTokenIssuer _authTokenIssuer;
    private readonly ISignInPolicy _signInPolicy;
    private readonly IAuthSessionTrackingService _sessionTracking;
    private readonly IAccountAccessPolicy _accountAccess;
    private readonly ILogger<UserManager> _logger;

    public UserManager(
        IUserRepository userRepository,
        UserManager<ApplicationUser> identityUserManager,
        SignInManager<ApplicationUser> signInManager,
        SailboatNexusContext context,
        IConfiguration configuration,
        ITransactionalEmailService notificationService,
        ICloudImageUploader imageStorageService,
        IEmailService emailService,
        IJwtTokenService jwtTokenService,
        IRefreshTokenStore refreshTokenStore,
        IJwtRevocationStore jwtRevocationStore,
        IAuthTokenIssuer authTokenIssuer,
        ISignInPolicy signInPolicy,
        IAuthSessionTrackingService sessionTracking,
        IAccountAccessPolicy accountAccess,
        ILogger<UserManager> logger)
    {
        _userRepository = userRepository;
        _identityUserManager = identityUserManager;
        _signInManager = signInManager;
        _context = context;
        _configuration = configuration;
        _notificationService = notificationService;
        _imageStorageService = imageStorageService;
        _emailService = emailService;
        _jwtTokenService = jwtTokenService;
        _refreshTokenStore = refreshTokenStore;
        _jwtRevocationStore = jwtRevocationStore;
        _authTokenIssuer = authTokenIssuer;
        _signInPolicy = signInPolicy;
        _sessionTracking = sessionTracking;
        _accountAccess = accountAccess;
        _logger = logger;
    }

    /// <summary>
    /// S19: whether the caller's access token was a "remember me" one, so the session that
    /// replaces it keeps the same lifetimes. A remember-me token outlives the configured
    /// standard access-token lifetime; nothing else in the token records the choice.
    /// </summary>
    private bool IsRememberMeLifetime(TimeSpan? callerTokenLifetime)
    {
        if (callerTokenLifetime is not { } lifetime) return false;
        var standard = TimeSpan.TryParse(_configuration["Jwt:AccessTokenExpiry"], System.Globalization.CultureInfo.InvariantCulture, out var configured)
            ? configured
            : TimeSpan.FromMinutes(30);
        return lifetime > standard;
    }

    /// <summary>W2-2: helper computing the refresh-token TTL from config.</summary>
    private TimeSpan ResolveRefreshTokenTtl(bool rememberMe)
    {
        if (rememberMe)
        {
            return _configuration.GetValue<TimeSpan?>("Jwt:RememberMeRefreshTokenExpiry")
                ?? TimeSpan.FromDays(90);
        }
        var days = Convert.ToDouble(_configuration["Jwt:RefreshTokenExpiryDays"] ?? "7");
        return TimeSpan.FromDays(days);
    }

    public async Task<LoginResponse> LoginAsync(UserLoginRequest request)
    {
        _logger.LogInformation("Login attempt initiated for email: {Email}", request.Email);

        try
        {
            // Look up user by email first for matching
            var user = await _identityUserManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                _logger.LogWarning("Login failed: no user found with email {Email}", request.Email);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Invalid email or password",
                    ErrorCode = "INVALID_CREDENTIALS"
                };
            }

            _logger.LogInformation("Found user {UserId} for email {Email}, attempting sign-in", user.Id, request.Email);

            // Block sign-in for disabled accounts BEFORE password validation. Identity's
            // PasswordSignInAsync only enforces IsNotAllowed for unconfirmed-email cases —
            // it has no notion of our "disabled" flag, so a disabled account would
            // otherwise authenticate and receive a fully usable JWT.
            // S20 / FIND-080: the one account-state truth decides (IsActive, IsDeleted,
            // lockout). A lockout answers exactly as PasswordSignInAsync would, without
            // ever checking the password.
            var access = await _accountAccess.CanSignInAsync(user, AccountAccessPurpose.NewSession);
            if (access == AccountAccess.LockedOut)
            {
                _logger.LogWarning("Login failed: user {UserId} is locked out", user.Id);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Account is locked out. Please try again later.",
                    ErrorCode = "ACCOUNT_LOCKED"
                };
            }
            if (access != AccountAccess.Allowed)
            {
                _logger.LogWarning("Login blocked: account {Access} for user {UserId}", access, user.Id);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Account is disabled. Please contact support.",
                    ErrorCode = "ACCOUNT_DISABLED"
                };
            }

            // Use the user object overload for reliable sign-in (avoids userName vs email mismatch)
            var result = await _signInManager.PasswordSignInAsync(
                user,
                request.Password,
                request.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                // S14: the same post-first-factor decision OAuth sign-in uses.
                // The trusted-device cookie is an HTTP concern the controller
                // re-applies; here the password alone never satisfies MFA.
                var decision = await _signInPolicy.DecideAsync(user, trustedDeviceToken: null);
                switch (decision.Requirement)
                {
                    case SignInRequirement.MfaSetup:
                        _logger.LogInformation("User {UserId} has 2FA required but not yet enabled, blocking login until setup", user.Id);
                        return new LoginResponse
                        {
                            Success = false,
                            Message = "Two-factor authentication setup is required before you can log in. Please contact your administrator or set up 2FA.",
                            ErrorCode = "MFA_SETUP_REQUIRED",
                            RequiresTwoFactor = true
                        };
                    case SignInRequirement.AccountDisabled:
                        return new LoginResponse
                        {
                            Success = false,
                            Message = "Account is disabled. Please contact support.",
                            ErrorCode = "ACCOUNT_DISABLED"
                        };
                    case SignInRequirement.AccountLocked:
                        return new LoginResponse
                        {
                            Success = false,
                            Message = "Account is locked out. Please try again later.",
                            ErrorCode = "ACCOUNT_LOCKED"
                        };
                    case SignInRequirement.MfaChallenge:
                        // MFA is enrolled: mint no session here (it would be a
                        // live refresh token nobody receives). Only the limited
                        // MFA-pending token leaves this method.
                        _logger.LogInformation("Two-factor authentication required for user ID: {UserId}", user.Id);
                        return new LoginResponse
                        {
                            Token = null!,
                            MfaToken = await _signInPolicy.CreateMfaChallengeTokenAsync(user),
                            User = await MapToUserDto(user),
                            Success = true,
                            RequiresTwoFactor = true,
                            Message = "Two-factor authentication required"
                        };
                }

                // W2-11: single source of truth for minting session tokens.
                var session = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
                {
                    User = user,
                    RememberMe = request.RememberMe,
                });

                user.LastLoginDate = DateTime.UtcNow;
                await _identityUserManager.UpdateAsync(user);

                var userDto = await MapToUserDto(user);
                userDto.Token = session.AccessToken;

                _logger.LogInformation("Login successful for user ID: {UserId}", user.Id);

                return new LoginResponse
                {
                    Token = session.AccessToken,
                    RefreshToken = session.RawRefreshToken,
                    User = userDto,
                    Success = true,
                    Message = "Login successful"
                };
            }
            else if (result.RequiresTwoFactor)
            {
                // Generate a short-lived, limited MFA-pending token with NO roles or access claims.
                // This token can ONLY be used for the MFA verification endpoint, not for API access.
                var mfaToken = await _jwtTokenService.GenerateMfaTokenAsync(user);
                var userDto = await MapToUserDto(user);

                _logger.LogInformation("Two-factor authentication required for user ID: {UserId}", user.Id);

                return new LoginResponse
                {
                    Token = null!, // No full access token until MFA is verified
                    MfaToken = mfaToken, // Limited token for MFA verification only
                    User = userDto,
                    Success = true,
                    RequiresTwoFactor = true,
                    Message = "Two-factor authentication required"
                };
            }
            else if (result.IsLockedOut)
            {
                _logger.LogWarning("Login failed: user {UserId} is locked out", user.Id);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Account is locked out. Please try again later.",
                    ErrorCode = "ACCOUNT_LOCKED"
                };
            }
            else if (result.IsNotAllowed)
            {
                _logger.LogWarning("Login failed: sign-in not allowed for user {UserId} (EmailConfirmed={EmailConfirmed})",
                    user.Id, user.EmailConfirmed);
                return new LoginResponse
                {
                    Success = false,
                    Message = "Sign-in is not allowed. Please verify your email address.",
                    ErrorCode = "SIGNIN_NOT_ALLOWED"
                };
            }

            _logger.LogWarning("Login failed: invalid password for user {UserId}", user.Id);
            return new LoginResponse
            {
                Success = false,
                Message = "Invalid email or password",
                ErrorCode = "INVALID_CREDENTIALS"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during login attempt for email: {Email}", request.Email);
            return new LoginResponse
            {
                Success = false,
                Message = "Login failed",
                ErrorCode = "LOGIN_ERROR"
            };
        }
    }

    public async Task<RegisterResponse> RegisterAsync(UserRegistrationRequest request, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Registration attempt initiated");

        try
        {
            var existingUser = await _identityUserManager.FindByEmailAsync(request.Email);
            if (existingUser != null)
            {
                _logger.LogWarning("Registration failed - user already exists with ID: {UserId}", existingUser.Id);
                return new RegisterResponse
                {
                    Success = false,
                    Message = "User already exists",
                    ErrorCode = "USER_EXISTS"
                };
            }

            // Create identity user (auth only - no profile data)
            var user = new ApplicationUser
            {
                Email = request.Email,
                UserName = request.Email,
                CreatedAt = DateTime.UtcNow,
                EmailConfirmed = false, // User must verify via emailed token
                IsActive = true
            };

            var result = await _identityUserManager.CreateAsync(user, request.Password);

            if (result.Succeeded)
            {
                // Create User profile in main database and assign role.
                // If either step fails, roll back the identity user to prevent orphaned records.
                try
                {
                    var userProfile = new User
                    {
                        AspNetUserId = user.Id,
                        Email = request.Email,
                        FirstName = request.FirstName,
                        LastName = request.LastName,
                        DisplayName = $"{request.FirstName} {request.LastName}".Trim(),
                        IsActive = true,
                        CreatedDate = DateTime.UtcNow
                    };
                    _context.Users.Add(userProfile);
                    await _context.SaveChangesAsync(cancellationToken);

                    // Add user to default role
                    await _identityUserManager.AddToRoleAsync(user, "User");
                }
                catch (Exception ex)
                {
                    // Roll back the identity user to prevent orphaned identity without profile/role
                    _logger.LogError(ex, "Registration post-creation steps failed for user {UserId}. Rolling back identity user.", user.Id);
                    try
                    {
                        await _identityUserManager.DeleteAsync(user);
                        _logger.LogInformation("Successfully rolled back identity user {UserId} after registration failure", user.Id);
                    }
                    catch (Exception rollbackEx)
                    {
                        _logger.LogCritical(rollbackEx, "CRITICAL: Failed to roll back identity user {UserId} after registration failure. Manual cleanup required.", user.Id);
                    }
                    throw;
                }

                // Send email-verification token. Non-critical: a failed send
                // does not roll back registration — the user can request a
                // resend via /api/auth/resend-verification.
                try
                {
                    if (!string.IsNullOrWhiteSpace(user.Email))
                    {
                        var verificationToken = await _identityUserManager.GenerateEmailConfirmationTokenAsync(user);
                        var verificationSent = await _emailService.SendEmailVerificationAsync(
                            user.Email, verificationToken, user.Id);
                        if (!verificationSent)
                        {
                            _logger.LogWarning("Failed to send email verification on registration for user ID: {UserId}", user.Id);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error sending email verification on registration for user ID: {UserId}", user.Id);
                }

                // Send welcome email (non-critical, don't roll back on failure).
                // ApplicationUser doesn't carry a FirstName column — that lives
                // on the app-level User profile record created alongside it.
                // Use the email local-part as a fallback greeting.
                try
                {
                    if (!string.IsNullOrWhiteSpace(user.Email))
                    {
                        var greeting = user.Email.Contains('@')
                            ? user.Email.Split('@')[0]
                            : "there";
                        await _notificationService.SendWelcomeEmailAsync(user.Email, greeting);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Failed to send welcome email to user ID: {UserId}", user.Id);
                }

                var userDto = await MapToUserDto(user);
                _logger.LogInformation("Registration successful for user ID: {UserId}", user.Id);

                return new RegisterResponse
                {
                    Success = true,
                    Message = "Registration successful",
                    User = userDto
                };
            }

            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            _logger.LogWarning("Registration failed. Errors: {Errors}", errors);

            return new RegisterResponse
            {
                Success = false,
                Message = "Registration failed",
                ErrorCode = "REGISTRATION_FAILED",
                Errors = result.Errors.Select(e => e.Description).ToList()
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during registration attempt");
            return new RegisterResponse
            {
                Success = false,
                Message = "Registration failed",
                ErrorCode = "REGISTRATION_ERROR"
            };
        }
    }

    public async Task<TokenRefreshResponse> RefreshTokenAsync(RefreshTokenRequest request)
    {
        _logger.LogInformation("Refresh token attempt");

        try
        {
            // W2-2: hashed-store rotation with reuse detection. RotateAsync
            // is atomic (consume + issue in one transaction) and revokes
            // the whole family if a consumed token is presented again.
            var rotation = await _refreshTokenStore.RotateAsync(
                request.RefreshToken,
                ResolveRefreshTokenTtl(rememberMe: false));

            switch (rotation.Status)
            {
                case RefreshRotationStatus.Rotated:
                    break;
                case RefreshRotationStatus.ReuseDetected:
                    _logger.LogWarning(
                        "Refresh token reuse detected for user {UserId}; family revoked",
                        rotation.AspNetUserId);
                    // W2-3: refresh-token reuse means an attacker has at minimum
                    // one valid (or recently-valid) access token in hand. Burn
                    // every outstanding access token for this user too.
                    if (!string.IsNullOrEmpty(rotation.AspNetUserId))
                    {
                        await _jwtRevocationStore.RevokeAllForUserAsync(
                            rotation.AspNetUserId, DateTime.UtcNow, "refresh_reuse_detected");
                    }
                    return new TokenRefreshResponse
                    {
                        Success = false,
                        Message = "Refresh token has been revoked. Please log in again.",
                        ErrorCode = "REFRESH_TOKEN_REUSED",
                    };
                case RefreshRotationStatus.Expired:
                case RefreshRotationStatus.Revoked:
                case RefreshRotationStatus.Unknown:
                default:
                    return new TokenRefreshResponse
                    {
                        Success = false,
                        Message = "Invalid or expired refresh token",
                        ErrorCode = "INVALID_TOKEN",
                    };
            }

            var user = await _identityUserManager.FindByIdAsync(rotation.AspNetUserId!);

            // S20 / FIND-080: a refresh continues a session, so the account must
            // still be allowed one. The rotation already happened — end the
            // session it just extended (family + sid) so nothing outlives the
            // refusal. A failed-attempt lockout does not end a live session.
            var access = await _accountAccess.CanSignInAsync(user, AccountAccessPurpose.ContinueSession);
            if (access != AccountAccess.Allowed)
            {
                var familyId = rotation.NewToken!.FamilyId;
                await _refreshTokenStore.RevokeFamilyAsync(familyId, "account_inactive");
                await _jwtRevocationStore.RevokeSessionAsync(familyId, "account_inactive");
                _logger.LogWarning("Refresh refused: account {Access} for user {UserId}", access, rotation.AspNetUserId);
                return user == null
                    ? new TokenRefreshResponse
                    {
                        Success = false,
                        Message = "Invalid or expired refresh token",
                        ErrorCode = "INVALID_TOKEN",
                    }
                    : new TokenRefreshResponse
                    {
                        Success = false,
                        Message = "Account is disabled. Please contact support.",
                        ErrorCode = "ACCOUNT_DISABLED",
                    };
            }

            // S18: the rotated token stays in its family, so the new access
            // token keeps the session's sid and session revoke still reaches it.
            var sessionId = rotation.NewToken!.FamilyId;
            var roles = await _identityUserManager.GetRolesAsync(user);
            var accessToken = await _jwtTokenService.GenerateAccessTokenAsync(user, roles, sessionId: sessionId);

            _logger.LogInformation("Token refreshed successfully for user ID: {UserId}", user.Id);

            var userDto = await MapToUserDto(user);

            return new TokenRefreshResponse
            {
                Success = true,
                Token = accessToken,
                RefreshToken = rotation.NewToken!.RawToken,
                User = userDto,
                SessionId = sessionId,
                Message = "Token refreshed successfully"
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during token refresh");
            return new TokenRefreshResponse
            {
                Success = false,
                Message = "Token refresh failed",
                ErrorCode = "REFRESH_ERROR"
            };
        }
    }

    public async Task<SessionTokensDto> ChangePasswordAsync(
        string userId,
        PasswordChangeRequest request,
        TimeSpan? callerTokenLifetime = null,
        string? ipAddress = null)
    {
        _logger.LogInformation("Password change attempt for user: {UserId}", userId);

        try
        {
            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null)
            {
                throw new ArgumentException("User not found");
            }

            var result = await _identityUserManager.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword);

            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Password change failed: {errors}");
            }

            // S19 / FIND-078: every session of the user ends — the caller's too, since its
            // tokens were minted under the old password — each by its refresh family and its
            // sid. Then the caller gets a NEW session, returned to the SPA, so the actor stays
            // signed in while every other device is signed out.
            var revoked = await _sessionTracking.RevokeAllSessionsAsync(userId, "password_changed");

            // Access tokens minted before S18 carry no sid, so only a per-user cutoff reaches
            // them. It sits a whole second before the current one: the JWT iat is unix seconds
            // and the middleware rejects iat <= cutoff, so the new session's token (iat >= this
            // second) is never caught by it — the old cutoff = now did catch it, which was the
            // 401 storm of FIND-078.
            var nowSecond = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            await _jwtRevocationStore.RevokeAllForUserAsync(userId, nowSecond.AddSeconds(-1).UtcDateTime, "password_changed");

            var session = await _authTokenIssuer.IssueAsync(new IssueAuthTokenRequest
            {
                User = user,
                RememberMe = IsRememberMeLifetime(callerTokenLifetime),
                IpAddress = ipAddress,
            });

            _logger.LogInformation(
                "Password changed for user {UserId}: {Count} sessions revoked, caller moved to session {SessionId}",
                userId, revoked, session.SessionId);

            return new SessionTokensDto
            {
                Token = session.AccessToken,
                RefreshToken = session.RawRefreshToken,
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing password for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<UserDto> GetUserProfileAsync(string userId)
    {
        _logger.LogDebug("Getting user profile for user: {UserId}", userId);

        try
        {
            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null)
            {
                throw new ArgumentException("User not found");
            }

            return await MapToUserDto(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user profile for user: {UserId}", userId);
            throw;
        }
    }

    public async Task UpdateUserProfileAsync(string userId, UserDto userDto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Updating user profile for user: {UserId}", userId);

        try
        {
            // Update profile in main database (User entity)
            var profile = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == userId, cancellationToken);
            if (profile == null)
            {
                throw new ArgumentException("User profile not found");
            }

            profile.FirstName = userDto.FirstName;
            profile.LastName = userDto.LastName;
            profile.DisplayName = $"{userDto.FirstName} {userDto.LastName}".Trim();

            // Update phone and location if provided
            if (userDto.Phone != null)
            {
                profile.Phone = userDto.Phone;
            }
            if (userDto.Location != null)
            {
                profile.Location = userDto.Location;
            }
            if (userDto.Bio != null)
            {
                profile.Bio = userDto.Bio;
            }
            if (userDto.BoatingExperience != null)
            {
                profile.BoatingExperience = userDto.BoatingExperience;
            }
            // For the list fields, null means "leave unchanged"; a list (even empty)
            // is a full replacement persisted as a JSON string array.
            if (userDto.PreferredBoatTypes != null)
            {
                profile.PreferredBoatTypes = System.Text.Json.JsonSerializer.Serialize(userDto.PreferredBoatTypes);
            }
            if (userDto.SailingCertifications != null)
            {
                profile.SailingCertifications = System.Text.Json.JsonSerializer.Serialize(userDto.SailingCertifications);
            }

            // Handle avatar upload if provided
            if (!string.IsNullOrEmpty(userDto.Avatar) && userDto.Avatar.StartsWith("data:image/"))
            {
                // Convert data URI to temporary file
                var tempPath = Path.GetTempFileName();
                try
                {
                    var base64Data = userDto.Avatar.Split(',')[1];
                    var imageBytes = Convert.FromBase64String(base64Data);
                    await File.WriteAllBytesAsync(tempPath, imageBytes);

                    var blobName = $"{userId}_{DateTime.UtcNow:yyyyMMddHHmmss}.jpg";
                    var uploadResult = await _imageStorageService.UploadImageAsync(tempPath, "avatars", blobName);
                    if (uploadResult.Success)
                    {
                        profile.ProfileImageUrl = uploadResult.PublicUrl;
                    }
                }
                finally
                {
                    // Clean up the temporary file
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("User profile updated successfully for user: {UserId}", userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user profile for user: {UserId}", userId);
            throw;
        }
    }

    public async Task SendPasswordResetEmailAsync(string email)
    {
        _logger.LogInformation("Password reset email request initiated");

        try
        {
            var user = await _identityUserManager.FindByEmailAsync(email);
            if (user != null)
            {
                _logger.LogInformation("Sending password reset email for user ID: {UserId}", user.Id);
                var token = await _identityUserManager.GeneratePasswordResetTokenAsync(user);
                var emailSent = await _emailService.SendPasswordResetAsync(email, token);

                if (emailSent)
                {
                    _logger.LogInformation("Password reset email sent successfully for user ID: {UserId}", user.Id);
                }
                else
                {
                    _logger.LogWarning("Failed to send password reset email for user ID: {UserId}", user.Id);
                }
            }
            else
            {
                _logger.LogWarning("Password reset requested for non-existent user");
                // Equalize response time with the send-email branch to prevent
                // timing-based account enumeration. Range mirrors typical
                // token-generation + email-dispatch latency.
                await Task.Delay(System.Random.Shared.Next(TimingEqualizationMinMs, TimingEqualizationMaxMs));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error sending password reset email");
            throw;
        }
    }

    public async Task<bool> ResetPasswordAsync(string userId, string token, string newPassword)
    {
        _logger.LogInformation("Resetting password for user: {UserId}", userId);

        try
        {
            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null) return false;

            var result = await _identityUserManager.ResetPasswordAsync(user, token, newPassword);
            if (result.Succeeded)
            {
                // W2-3: a successful reset proves possession of the email,
                // not the prior password — every existing session must die.
                await _jwtRevocationStore.RevokeAllForUserAsync(userId, DateTime.UtcNow, "password_reset");
                await _refreshTokenStore.RevokeAllForUserAsync(userId, "password_reset");
            }
            return result.Succeeded;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password for user: {UserId}", userId);
            return false;
        }
    }

    public async Task<bool> VerifyEmailAsync(string userId, string token)
    {
        _logger.LogInformation("Verifying email for user: {UserId}", userId);

        try
        {
            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null) return false;

            var result = await _identityUserManager.ConfirmEmailAsync(user, token);
            return result.Succeeded;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error verifying email for user: {UserId}", userId);
            return false;
        }
    }

    public async Task ResendEmailVerificationAsync(string email)
    {
        _logger.LogInformation("Email verification resend request initiated");

        try
        {
            var user = await _identityUserManager.FindByEmailAsync(email);
            if (user != null && !user.EmailConfirmed)
            {
                _logger.LogInformation("Resending email verification for user ID: {UserId}", user.Id);
                var token = await _identityUserManager.GenerateEmailConfirmationTokenAsync(user);
                var emailSent = await _emailService.SendEmailVerificationAsync(email, token, user.Id);

                if (emailSent)
                {
                    _logger.LogInformation("Email verification sent successfully for user ID: {UserId}", user.Id);
                }
                else
                {
                    _logger.LogWarning("Failed to send email verification for user ID: {UserId}", user.Id);
                }
            }
            else if (user == null)
            {
                _logger.LogWarning("Email verification requested for non-existent user");
                // Equalize response time with the send-email branch to prevent
                // timing-based account enumeration.
                await Task.Delay(System.Random.Shared.Next(TimingEqualizationMinMs, TimingEqualizationMaxMs));
            }
            else
            {
                _logger.LogInformation("Email verification skipped - already confirmed for user ID: {UserId}", user.Id);
                // Equalize response time with the send-email branch.
                await Task.Delay(System.Random.Shared.Next(TimingEqualizationMinMs, TimingEqualizationMaxMs));
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resending email verification");
            throw;
        }
    }

    public async Task<bool> EnableTwoFactorAuthAsync(string userId)
    {
        _logger.LogInformation("Enabling 2FA for user: {UserId}", userId);

        try
        {
            var user = await _identityUserManager.FindByIdAsync(userId);
            if (user == null) return false;

            await _identityUserManager.SetTwoFactorEnabledAsync(user, true);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enabling 2FA for user: {UserId}", userId);
            return false;
        }
    }

    // Private helper methods

    private async Task<UserDto> MapToUserDto(ApplicationUser user, CancellationToken cancellationToken = default)
    {
        var roles = await _identityUserManager.GetRolesAsync(user);
        var rolesList = roles.ToList();

        // Get profile data from User entity in main database
        var profile = await _context.Users.FirstOrDefaultAsync(u => u.AspNetUserId == user.Id, cancellationToken);

        // Determine subscription based on roles + the user's UserSubscriptions row.
        // Admins and SuperAdmins have full access regardless of actual subscription.
        // Without the active-subscription lookup, every non-admin user — including
        // seeded Pro users — gets Plan = "free", which gates Pro-only pages
        // (market-analysis, recommendations, …) on the frontend even though
        // /api/subscription/status separately reports the real plan.
        var isAdmin = rolesList.Contains("Admin") || rolesList.Contains("SuperAdmin");
        string subscriptionPlan;
        string subscriptionStatus = "active";
        List<string> subscriptionFeatures;
        if (isAdmin)
        {
            subscriptionPlan = "admin";
            subscriptionFeatures = new List<string>
            {
                "ai_features", "sms", "export_csv", "export_full", "scrapers", "api_access", "unlimited",
            };
        }
        else if (profile != null)
        {
            // S02 review: the same "which row counts" rule as enforcement —
            // active or trialing with the period still running, newest first —
            // so the profile never shows Free to a trial the limits treat as Pro,
            // nor a plan whose period has already ended.
            var activeSub = await _context.UserSubscriptions
                .Where(s => s.UserId == profile.Id)
                .ActiveSubscriptions()
                .NewestFirst()
                .Select(s => new { s.PlanId, s.Status })
                .FirstOrDefaultAsync(cancellationToken);
            subscriptionPlan = activeSub?.PlanId ?? "free";
            subscriptionStatus = activeSub?.Status ?? "active";
            subscriptionFeatures = new List<string>();
        }
        else
        {
            subscriptionPlan = "free";
            subscriptionFeatures = new List<string>();
        }
        var subscription = new DTOs.Common.UserSubscriptionDto
        {
            Plan = subscriptionPlan,
            Status = subscriptionStatus,
            Features = subscriptionFeatures,
        };

        // Compute status based on Identity fields
        var isLockedOut = await _identityUserManager.IsLockedOutAsync(user);
        string status = "Active";
        if (isLockedOut || !user.IsActive)
            status = "Disabled";
        else if (!user.EmailConfirmed)
            status = "Pending";

        // Compute live stats — counts must agree with the dashboard view of the same user.
        var stats = new DTOs.Analytics.UserStatsDto
        {
            MemberSince = profile?.CreatedDate ?? user.CreatedAt,
            LastActive = user.LastLoginDate.ToString("o")
        };

        // Time on platform = total active session duration in hours, summed from
        // real UserSession rows (CreatedAt -> LastActivity). Previously never
        // assigned, so the profile always showed "0 hours".
        var sessionSpans = await _context.UserSessions
            .Where(s => s.UserId == user.Id)
            .Select(s => new { s.CreatedAt, s.LastActivity })
            .ToListAsync(cancellationToken);
        stats.TimeOnPlatform = (int)Math.Round(
            sessionSpans.Sum(s => Math.Max(0, (s.LastActivity - s.CreatedAt).TotalHours)));

        if (profile != null)
        {
            stats.FavoriteBoats = await _context.UserFavorites
                .CountAsync(uf => uf.UserId == profile.Id, cancellationToken);
            stats.PriceAlerts = await _context.AlertSubscriptions
                .CountAsync(a => a.UserId == profile.Id && a.IsActive && a.DeletedAt == null, cancellationToken);
            // Lifetime search activity (matches the dashboard "Total Searches"
            // card's "lifetime search activity" hint). Previously this counted
            // SavedSearches — identical to the separate "Saved Searches" card and
            // misleading. SearchActivity.UserId is the ASP.NET id, like UserSessions.
            stats.TotalSearches = await _context.SearchActivities
                .CountAsync(s => s.UserId == user.Id, cancellationToken);
        }

        return new UserDto
        {
            Id = user.Id,
            Email = user.Email ?? "",
            FirstName = profile?.FirstName ?? "",
            LastName = profile?.LastName ?? "",
            Avatar = profile?.ProfileImageUrl,
            Phone = profile?.Phone,
            Location = profile?.Location,
            Bio = profile?.Bio,
            BoatingExperience = profile?.BoatingExperience,
            PreferredBoatTypes = DeserializeStringList(profile?.PreferredBoatTypes),
            SailingCertifications = DeserializeStringList(profile?.SailingCertifications),
            CreatedDate = profile?.CreatedDate ?? user.CreatedAt,
            LastLoginDate = user.LastLoginDate,
            MinPrice = profile?.MinPrice ?? 0,
            MaxPrice = profile?.MaxPrice ?? 1000000,
            MinLength = profile?.MinLength ?? 30,
            MaxLength = profile?.MaxLength ?? 80,
            MinYear = profile?.MinYear ?? 1970,
            MaxYear = profile?.MaxYear ?? DateTime.Now.Year + 1,
            PreferredLocations = profile?.PreferredLocations ?? "",
            PreferredMakes = profile?.PreferredMakes ?? "",
            OnlyBluewaterCapable = profile?.OnlyBluewaterCapable ?? false,
            MinBluewaterRating = profile?.MinBluewaterRating ?? 0,
            EmailAlerts = profile?.EmailAlerts ?? true,
            SMSAlerts = profile?.SMSAlerts ?? false,
            PushNotifications = profile?.PushNotifications ?? true,
            Roles = rolesList,
            Status = status,
            IsActive = user.IsActive,
            Subscription = subscription,
            Stats = stats
        };
    }

    /// <summary>
    /// Deserialize a JSON string-array column (e.g. PreferredBoatTypes) into a list,
    /// tolerating null/empty/malformed values by returning an empty list.
    /// </summary>
    private static List<string> DeserializeStringList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<string>();
        try
        {
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch (System.Text.Json.JsonException)
        {
            return new List<string>();
        }
    }
}
