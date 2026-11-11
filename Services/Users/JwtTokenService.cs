using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace SailNexus.Services.Users;

/// <summary>
/// Secure JWT token service with security features
/// </summary>
public interface IJwtTokenService
{
    /// <summary>
    /// Generate access token with claims
    /// </summary>
    /// <param name="sessionId">S18: the session (refresh-token family) the token belongs to, written as
    /// the <c>sid</c> claim that logout and session revoke act on.</param>
    Task<string> GenerateAccessTokenAsync(ApplicationUser user, IList<string> roles, bool rememberMe = false, Guid? sessionId = null);

    /// <summary>
    /// Generate a short-lived MFA-pending token with minimal claims (sub, email, mfa_pending).
    /// This token must NOT include roles or full access claims.
    /// Used during the MFA verification flow before the user has completed 2FA.
    /// </summary>
    Task<string> GenerateMfaTokenAsync(ApplicationUser user);

    // W2-2: GenerateRefreshToken removed from this interface — refresh
    // tokens are now minted by IRefreshTokenStore (hashed, rotation +
    // reuse detection). JwtTokenService still owns access-token issuance.

    Task<ClaimsPrincipal?> ValidateTokenAsync(string token);

    ClaimsPrincipal? GetPrincipalFromExpiredToken(string token);

    /// <summary>
    /// Revoke refresh token
    /// </summary>
    Task RevokeRefreshTokenAsync(string refreshToken);

    Task<bool> IsRefreshTokenValidAsync(string refreshToken);

    /// <summary>
    /// Generate token for password reset
    /// </summary>
    string GeneratePasswordResetToken(string userId);

    bool ValidatePasswordResetToken(string token, string userId);

    /// <summary>
    /// Generate token for email verification
    /// </summary>
    string GenerateEmailVerificationToken(string userId);

    bool ValidateEmailVerificationToken(string token, string userId);

    string? ValidateMfaToken(string mfaToken);
}

public class JwtTokenService : IJwtTokenService
{
    private readonly JwtConfiguration _jwtConfig;
    private readonly ILogger<JwtTokenService> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly IRevokedTokenRepository _revokedTokenRepository;
    private readonly IHttpContextAccessor _httpContextAccessor;

    // Token-shape constants
    private const int MfaTokenExpiryMinutes = 5;
    private const int PasswordResetTokenExpiryHours = 1;
    private const int EmailVerificationTokenExpiryHours = 24;
    private const int RefreshTokenByteLength = 64;
    private const int UserAgentHashPrefixLength = 16;
    private const int MfaTokenClockSkewMinutes = 1;
    private const char OpaqueTokenSeparator = '.';
    private const int OpaqueTokenPartCount = 2;

    // Custom claim type / value constants
    private const string ClaimUserId = "user_id";
    private const string ClaimEmailVerified = "email_verified";
    private const string ClaimAccountActive = "account_active";
    private const string ClaimIpAddress = "ip_address";
    private const string ClaimUserAgentHash = "user_agent_hash";
    private const string ClaimMfaPending = "mfa_pending";
    private const string ClaimTokenType = "token_type";
    private const string TokenTypeMfa = "mfa";

    /// <summary>
    /// S14: true when <paramref name="principal"/> came from an MFA-pending
    /// token (<see cref="GenerateMfaTokenAsync"/>). Such a token shares the
    /// session tokens' issuer, audience and key, so bearer authentication
    /// must refuse it explicitly — it only ever travels in the
    /// <c>X-MFA-Token</c> header to <c>/api/mfa/validate*</c>, which parses
    /// it with <see cref="ValidateMfaToken"/>.
    /// </summary>
    public static bool IsMfaPendingPrincipal(System.Security.Claims.ClaimsPrincipal? principal) =>
        principal != null
        && (principal.HasClaim(ClaimTokenType, TokenTypeMfa) || principal.HasClaim(ClaimMfaPending, FlagTrue));
    private const string FlagTrue = "true";
    private const string UnknownValue = "unknown";

    // Opaque token payload field names
    private const string PayloadUserId = "UserId";
    private const string PayloadPurpose = "Purpose";
    private const string PayloadTimestamp = "Timestamp";

    // Opaque token purposes
    private const string PurposePasswordReset = "password_reset";
    private const string PurposeEmailVerification = "email_verification";

    public JwtTokenService(
        IOptions<JwtConfiguration> jwtConfig,
        ILogger<JwtTokenService> logger,
        IServiceProvider serviceProvider,
        IRevokedTokenRepository revokedTokenRepository,
        IHttpContextAccessor httpContextAccessor)
    {
        _jwtConfig = jwtConfig.Value;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _revokedTokenRepository = revokedTokenRepository;
        _httpContextAccessor = httpContextAccessor;
    }

    public Task<string> GenerateAccessTokenAsync(ApplicationUser user, IList<string> roles, bool rememberMe = false, Guid? sessionId = null)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.UserName ?? string.Empty),
            new(ClaimTypes.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64),
            new(ClaimUserId, user.Id),
            new(ClaimEmailVerified, user.EmailConfirmed.ToString().ToLower()),
            new(ClaimAccountActive, user.IsActive.ToString().ToLower())
        };

        if (sessionId is { } sid)
        {
            claims.Add(new Claim(SessionClaims.SessionId, sid.ToString()));
        }

        // Add role claims. JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap
        // rewrites ClaimTypes.Role → short "role" key during serialization, so
        // this single claim per role produces the JWT payload the frontend expects.
        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        // Note: Profile data (FirstName, LastName, TimeZone, PreferredCurrency) is now stored
        // in User entity in SailboatNexusContext, not ApplicationUser. These claims should be
        // fetched from User profile when needed, or the caller should pass a separate User entity.
        // For simplicity, these optional claims are omitted from the JWT - profile data can be
        // fetched via the /api/user/profile endpoint if needed by the frontend.

        // Security claims for audit
        claims.Add(new Claim(ClaimIpAddress, GetCurrentIpAddress()));
        claims.Add(new Claim(ClaimUserAgentHash, GetUserAgentHash()));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.Add(rememberMe ? _jwtConfig.RememberMeAccessTokenExpiry : _jwtConfig.AccessTokenExpiry),
            Issuer = _jwtConfig.Issuer,
            Audience = _jwtConfig.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature),
            NotBefore = DateTime.UtcNow,
            IssuedAt = DateTime.UtcNow
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        var tokenString = tokenHandler.WriteToken(token);

        _logger.LogInformation("Access token generated for user {UserId} (rememberMe={RememberMe})", user.Id, rememberMe);

        return Task.FromResult(tokenString);
    }

    public Task<string> GenerateMfaTokenAsync(ApplicationUser user)
    {
        var tokenHandler = new JwtSecurityTokenHandler();
        var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

        // Minimal claims: only identity and MFA-pending flag. NO roles, NO access claims.
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(DateTime.UtcNow).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64),
            new(ClaimMfaPending, FlagTrue),
            new(ClaimTokenType, TokenTypeMfa)
        };

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = DateTime.UtcNow.AddMinutes(MfaTokenExpiryMinutes), // Short-lived
            Issuer = _jwtConfig.Issuer,
            Audience = _jwtConfig.Audience,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(key),
                SecurityAlgorithms.HmacSha256Signature),
            NotBefore = DateTime.UtcNow,
            IssuedAt = DateTime.UtcNow
        };

        var token = tokenHandler.CreateToken(tokenDescriptor);
        var tokenString = tokenHandler.WriteToken(token);

        _logger.LogInformation("MFA-pending token generated for user {UserId} ({ExpiryMinutes} min expiry, no roles)", user.Id, MfaTokenExpiryMinutes);

        return Task.FromResult(tokenString);
    }

    // W2-2: GenerateRefreshToken removed. Refresh tokens are now minted
    // by IRefreshTokenStore.IssueAsync which generates a CSPRNG raw token
    // and persists only its SHA-256 hash. The raw token is returned to
    // the caller exactly once.

    public async Task<ClaimsPrincipal?> ValidateTokenAsync(string token)
    {
        try
        {
            if (await _revokedTokenRepository.IsTokenRevokedAsync(token))
            {
                _logger.LogWarning("Attempted to validate revoked token");
                return null;
            }

            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _jwtConfig.Issuer,
                ValidAudience = _jwtConfig.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ClockSkew = TimeSpan.Zero, // No tolerance for clock skew
                RequireExpirationTime = true,
                RequireSignedTokens = true
            };

            var principal = tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);

            // Additional security validations
            if (validatedToken is not JwtSecurityToken jwtToken ||
                !jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
            {
                _logger.LogWarning("Invalid token algorithm or format");
                return null;
            }

            var userId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (!string.IsNullOrEmpty(userId))
            {
                using var scope = _serviceProvider.CreateScope();
                var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                var user = await userManager.FindByIdAsync(userId);

                if (user == null || !user.IsActive)
                {
                    _logger.LogWarning("Token validation failed - user inactive or not found: {UserId}", userId);
                    return null;
                }
            }

            return principal;
        }
        catch (SecurityTokenExpiredException)
        {
            _logger.LogDebug("Token validation failed - token expired");
            return null;
        }
        catch (SecurityTokenException ex)
        {
            _logger.LogWarning(ex, "Token validation failed - security token exception");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Token validation failed - unexpected error");
            return null;
        }
    }

    public ClaimsPrincipal? GetPrincipalFromExpiredToken(string token)
    {
        try
        {
            var tokenHandler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = false, // Allow expired tokens for refresh
                ValidateIssuerSigningKey = true,
                ValidIssuer = _jwtConfig.Issuer,
                ValidAudience = _jwtConfig.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ClockSkew = TimeSpan.Zero
            };

            var principal = tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);

            if (validatedToken is not JwtSecurityToken jwtToken ||
                !jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
            {
                return null;
            }

            return principal;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to get principal from expired token");
            return null;
        }
    }

    public async Task RevokeRefreshTokenAsync(string refreshToken)
    {
        await _revokedTokenRepository.RevokeTokenAsync(refreshToken, DateTime.UtcNow.Add(_jwtConfig.RefreshTokenExpiry));
        _logger.LogInformation("Refresh token revoked");
    }

    public async Task<bool> IsRefreshTokenValidAsync(string refreshToken)
    {
        return !await _revokedTokenRepository.IsTokenRevokedAsync(refreshToken);
    }

    public string GeneratePasswordResetToken(string userId)
    {
        var tokenData = new
        {
            UserId = userId,
            Purpose = PurposePasswordReset,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Nonce = Guid.NewGuid().ToString()
        };

        var tokenJson = System.Text.Json.JsonSerializer.Serialize(tokenData);
        var tokenBytes = Encoding.UTF8.GetBytes(tokenJson);

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_jwtConfig.Key));
        var signature = hmac.ComputeHash(tokenBytes);

        var fullToken = Convert.ToBase64String(tokenBytes) + OpaqueTokenSeparator + Convert.ToBase64String(signature);
        return fullToken;
    }

    public bool ValidatePasswordResetToken(string token, string userId)
    {
        try
        {
            var parts = token.Split(OpaqueTokenSeparator);
            if (parts.Length != OpaqueTokenPartCount) return false;

            var tokenBytes = Convert.FromBase64String(parts[0]);
            var signature = Convert.FromBase64String(parts[1]);

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_jwtConfig.Key));
            var computedSignature = hmac.ComputeHash(tokenBytes);

            if (!signature.SequenceEqual(computedSignature)) return false;

            var tokenJson = Encoding.UTF8.GetString(tokenBytes);
            var tokenData = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(tokenJson);

            if (tokenData == null) return false;

            // Validate user ID
            if (!tokenData.TryGetValue(PayloadUserId, out var userIdObj) ||
                userIdObj?.ToString() != userId) return false;

            if (!tokenData.TryGetValue(PayloadPurpose, out var purposeObj) ||
                purposeObj?.ToString() != PurposePasswordReset) return false;

            // Validate timestamp
            if (!tokenData.TryGetValue(PayloadTimestamp, out var timestampObj) ||
                !long.TryParse(timestampObj?.ToString(), out var timestamp)) return false;

            var tokenTime = DateTimeOffset.FromUnixTimeSeconds(timestamp);
            if (DateTimeOffset.UtcNow - tokenTime > TimeSpan.FromHours(PasswordResetTokenExpiryHours)) return false;

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Password-reset token validation failed unexpectedly");
            return false;
        }
    }

    public string GenerateEmailVerificationToken(string userId)
    {
        var tokenData = new
        {
            UserId = userId,
            Purpose = PurposeEmailVerification,
            Timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            Nonce = Guid.NewGuid().ToString()
        };

        var tokenJson = System.Text.Json.JsonSerializer.Serialize(tokenData);
        var tokenBytes = Encoding.UTF8.GetBytes(tokenJson);

        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_jwtConfig.Key));
        var signature = hmac.ComputeHash(tokenBytes);

        var fullToken = Convert.ToBase64String(tokenBytes) + OpaqueTokenSeparator + Convert.ToBase64String(signature);
        return fullToken;
    }

    public bool ValidateEmailVerificationToken(string token, string userId)
    {
        try
        {
            var parts = token.Split(OpaqueTokenSeparator);
            if (parts.Length != OpaqueTokenPartCount) return false;

            var tokenBytes = Convert.FromBase64String(parts[0]);
            var signature = Convert.FromBase64String(parts[1]);

            using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(_jwtConfig.Key));
            var computedSignature = hmac.ComputeHash(tokenBytes);

            if (!signature.SequenceEqual(computedSignature)) return false;

            var tokenJson = Encoding.UTF8.GetString(tokenBytes);
            var tokenData = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(tokenJson);

            if (tokenData == null) return false;

            // Validate user ID
            if (!tokenData.TryGetValue(PayloadUserId, out var userIdObj) ||
                userIdObj?.ToString() != userId) return false;

            if (!tokenData.TryGetValue(PayloadPurpose, out var purposeObj) ||
                purposeObj?.ToString() != PurposeEmailVerification) return false;

            // Validate timestamp
            if (!tokenData.TryGetValue(PayloadTimestamp, out var timestampObj) ||
                !long.TryParse(timestampObj?.ToString(), out var timestamp)) return false;

            var tokenTime = DateTimeOffset.FromUnixTimeSeconds(timestamp);
            if (DateTimeOffset.UtcNow - tokenTime > TimeSpan.FromHours(EmailVerificationTokenExpiryHours)) return false;

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Email-verification token validation failed unexpectedly");
            return false;
        }
    }

    public string? ValidateMfaToken(string mfaToken)
    {
        try
        {
            var handler = new JwtSecurityTokenHandler();
            var key = Encoding.UTF8.GetBytes(_jwtConfig.Key);

            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = _jwtConfig.Issuer,
                ValidAudience = _jwtConfig.Audience,
                IssuerSigningKey = new SymmetricSecurityKey(key),
                ClockSkew = TimeSpan.FromMinutes(MfaTokenClockSkewMinutes), // Small tolerance for MFA flow
                RequireExpirationTime = true,
                RequireSignedTokens = true
            };

            var principal = handler.ValidateToken(mfaToken, validationParameters, out var validatedToken);

            if (validatedToken is not JwtSecurityToken jwtToken ||
                !jwtToken.Header.Alg.Equals(SecurityAlgorithms.HmacSha256, StringComparison.InvariantCultureIgnoreCase))
            {
                _logger.LogWarning("MFA token has invalid algorithm or format");
                return null;
            }

            var userId = principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
            {
                _logger.LogWarning("MFA token does not contain a user ID claim");
                return null;
            }

            if (!Guid.TryParse(userId, out _))
            {
                _logger.LogWarning("MFA token contains an invalid user ID format");
                return null;
            }

            return userId;
        }
        catch (SecurityTokenExpiredException)
        {
            _logger.LogWarning("MFA token has expired");
            return null;
        }
        catch (SecurityTokenException ex)
        {
            _logger.LogWarning(ex, "MFA token validation failed");
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to validate MFA token");
            return null;
        }
    }

    private string GetCurrentIpAddress()
    {
        return _httpContextAccessor.HttpContext?.Connection.RemoteIpAddress?.ToString() ?? UnknownValue;
    }

    private string GetUserAgentHash()
    {
        var userAgent = _httpContextAccessor.HttpContext?.Request.Headers.UserAgent.ToString() ?? UnknownValue;
        return CryptoUtility.ComputeSha256Base64(userAgent)[..UserAgentHashPrefixLength]; // Compact storage
    }
}

/// <summary>
/// JWT configuration model
/// </summary>
public class JwtConfiguration
{
    public string Key { get; set; } = string.Empty;
    public string Issuer { get; set; } = string.Empty;
    public string Audience { get; set; } = string.Empty;
    public TimeSpan AccessTokenExpiry { get; set; } = TimeSpan.FromMinutes(30);
    public TimeSpan RefreshTokenExpiry { get; set; } = TimeSpan.FromDays(7);
    public TimeSpan RememberMeAccessTokenExpiry { get; set; } = TimeSpan.FromDays(30);
    public TimeSpan RememberMeRefreshTokenExpiry { get; set; } = TimeSpan.FromDays(90);
    public TimeSpan RefreshTokenGracePeriod { get; set; } = TimeSpan.FromDays(2);
    public bool RequireHttpsMetadata { get; set; } = true;
    public bool SaveToken { get; set; } = true;
    public bool ValidateActor { get; set; } = false;
    public bool ValidateAudience { get; set; } = true;
    public bool ValidateIssuer { get; set; } = true;
    public bool ValidateLifetime { get; set; } = true;
    public bool ValidateIssuerSigningKey { get; set; } = true;
    public bool ValidateTokenReplay { get; set; } = true;
}

/// <summary>
/// Repository for managing revoked tokens
/// </summary>
public interface IRevokedTokenRepository
{
    Task RevokeTokenAsync(string tokenHash, DateTime expiry);
    Task<bool> IsTokenRevokedAsync(string tokenHash);
    Task CleanupExpiredTokensAsync();
}

public class RevokedTokenRepository : IRevokedTokenRepository
{
    private readonly IServiceProvider _serviceProvider;
    private readonly ILogger<RevokedTokenRepository> _logger;
    private const string CacheKeyPrefix = "revoked_token:";

    public RevokedTokenRepository(
        IServiceProvider serviceProvider,
        ILogger<RevokedTokenRepository> logger)
    {
        _serviceProvider = serviceProvider;
        _logger = logger;
    }

    public async Task RevokeTokenAsync(string tokenHash, DateTime expiry)
    {
        var hash = GetTokenHash(tokenHash);
        var cacheKey = CacheKeyPrefix + hash;

        using var scope = _serviceProvider.CreateScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<Infrastructure.ICacheService>();
        var ttl = expiry - DateTime.UtcNow;
        if (ttl > TimeSpan.Zero)
        {
            await cacheService.SetAsync(cacheKey, true, ttl);
        }

        // Persist to database so revocations survive restarts
        try
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SailNexus.Data.SailboatNexusContext>();

            var existing = await dbContext.RevokedTokens
                .FirstOrDefaultAsync(t => t.TokenHash == hash);

            if (existing == null)
            {
                dbContext.RevokedTokens.Add(new SailNexus.Models.Security.RevokedToken
                {
                    TokenHash = hash,
                    RevokedAt = DateTime.UtcNow,
                    ExpiresAt = expiry
                });
                await dbContext.SaveChangesAsync();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist token revocation to database. Token is revoked in-memory only");
        }

        _logger.LogInformation("Token revoked and cached until {Expiry}", expiry);
    }

    public async Task<bool> IsTokenRevokedAsync(string tokenHash)
    {
        var hash = GetTokenHash(tokenHash);
        var cacheKey = CacheKeyPrefix + hash;

        using var scope = _serviceProvider.CreateScope();
        var cacheService = scope.ServiceProvider.GetRequiredService<Infrastructure.ICacheService>();

        // Fast-path: check Redis cache first
        var cached = await cacheService.GetAsync<bool?>(cacheKey);
        if (cached == true)
        {
            return true;
        }

        // Slow-path: check database
        try
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SailNexus.Data.SailboatNexusContext>();

            var revoked = await dbContext.RevokedTokens
                .AnyAsync(t => t.TokenHash == hash && t.ExpiresAt > DateTime.UtcNow);

            if (revoked)
            {
                var entry = await dbContext.RevokedTokens
                    .FirstAsync(t => t.TokenHash == hash);
                var ttl = entry.ExpiresAt - DateTime.UtcNow;
                if (ttl > TimeSpan.Zero)
                {
                    await cacheService.SetAsync(cacheKey, true, ttl);
                }
            }

            return revoked;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to check token revocation in database. Falling back to cache-only check");
            return false;
        }
    }

    public async Task CleanupExpiredTokensAsync()
    {
        try
        {
            using var scope = _serviceProvider.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<SailNexus.Data.SailboatNexusContext>();

            var expiredTokens = await dbContext.RevokedTokens
                .Where(t => t.ExpiresAt < DateTime.UtcNow)
                .ToListAsync();

            if (expiredTokens.Count > 0)
            {
                dbContext.RevokedTokens.RemoveRange(expiredTokens);
                await dbContext.SaveChangesAsync();
                _logger.LogInformation("Cleaned up {Count} expired revoked token records", expiredTokens.Count);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to clean up expired revoked tokens from database");
        }
    }

    private static string GetTokenHash(string token) => CryptoUtility.ComputeSha256Base64(token);
}
