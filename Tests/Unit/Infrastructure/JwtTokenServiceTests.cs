using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Moq;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Xunit;

namespace SailNexus.Tests.Unit.Infrastructure;

/// <summary>
/// tests for JwtTokenService
/// </summary>
public class JwtTokenServiceTests
{
    private readonly Mock<ILogger<JwtTokenService>> _mockLogger;
    private readonly Mock<IServiceProvider> _mockServiceProvider;
    private readonly Mock<IRevokedTokenRepository> _mockRevokedTokenRepository;
    private readonly Mock<IHttpContextAccessor> _mockHttpContextAccessor;
    private readonly JwtConfiguration _jwtConfig;
    private readonly IOptions<JwtConfiguration> _jwtOptions;

    // Plain text secret key (at least 32 characters for HMAC-SHA256)
    private const string TestSecretKey = "ThisIsAVeryLongSecretKeyForTestingPurposes1234567890";

    public JwtTokenServiceTests()
    {
        _mockLogger = new Mock<ILogger<JwtTokenService>>();
        _mockServiceProvider = new Mock<IServiceProvider>();
        _mockHttpContextAccessor = new Mock<IHttpContextAccessor>();
        _mockRevokedTokenRepository = new Mock<IRevokedTokenRepository>();

        _jwtConfig = new JwtConfiguration
        {
            Key = TestSecretKey,
            Issuer = "SailNexus-Test",
            Audience = "SailNexus-Test-Audience",
            AccessTokenExpiry = TimeSpan.FromMinutes(30),
            RefreshTokenExpiry = TimeSpan.FromDays(7)
        };

        _jwtOptions = Options.Create(_jwtConfig);

        SetupServiceProvider();
    }

    private void SetupServiceProvider()
    {
        var mockServiceScope = new Mock<IServiceScope>();
        var mockServiceScopeFactory = new Mock<IServiceScopeFactory>();
        var scopedServiceProvider = new Mock<IServiceProvider>();

        mockServiceScope.Setup(s => s.ServiceProvider).Returns(scopedServiceProvider.Object);
        mockServiceScopeFactory.Setup(f => f.CreateScope()).Returns(mockServiceScope.Object);
        _mockServiceProvider.Setup(sp => sp.GetService(typeof(IServiceScopeFactory)))
            .Returns(mockServiceScopeFactory.Object);

        // Setup UserManager mock
        var userStore = new Mock<IUserStore<ApplicationUser>>();
        var mockUserManager = new Mock<UserManager<ApplicationUser>>(
            userStore.Object, null, null, null, null, null, null, null, null);

        mockUserManager.Setup(um => um.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync(CreateTestUser());

        scopedServiceProvider.Setup(sp => sp.GetService(typeof(UserManager<ApplicationUser>)))
            .Returns(mockUserManager.Object);
    }

    private JwtTokenService CreateService()
    {
        return new JwtTokenService(
            _jwtOptions,
            _mockLogger.Object,
            _mockServiceProvider.Object,
            _mockRevokedTokenRepository.Object,
            _mockHttpContextAccessor.Object);
    }

    #region GenerateAccessTokenAsync Tests

    [Fact]
    public async Task GenerateAccessTokenAsync_WithValidUser_ShouldReturnValidJwt()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User", "Admin" };

        var token = await service.GenerateAccessTokenAsync(user, roles);

        Assert.NotNull(token);
        Assert.NotEmpty(token);

        // Verify it's a valid JWT format (header.payload.signature)
        var parts = token.Split('.');
        Assert.True(parts.Length == 3, $"JWT must have exactly 3 dot-separated parts (header.payload.signature) but got {parts.Length}: '{token}'");
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldContainUserIdClaim()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        // Assert - JWT tokens use short claim names when read directly
        // ClaimTypes.NameIdentifier maps to "nameid" in JWT, and "sub" is the standard JWT subject claim
        Assert.Contains(jwtToken.Claims, c => c.Type == JwtRegisteredClaimNames.Sub && c.Value == user.Id);
        Assert.Contains(jwtToken.Claims, c => c.Type == "user_id" && c.Value == user.Id);
        // dual claim emission ('sub' + 'user_id') is required for client compatibility — drift here breaks auth across services
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldContainEmailClaim()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        // Assert - JWT tokens use short claim names when read directly
        // ClaimTypes.Email maps to "email" in JWT (JwtRegisteredClaimNames.Email)
        Assert.Contains(jwtToken.Claims, c => c.Type == JwtRegisteredClaimNames.Email && c.Value == user.Email);
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldContainRoleClaims()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User", "Admin" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        // Assert - JwtSecurityTokenHandler.DefaultOutboundClaimTypeMap rewrites
        // ClaimTypes.Role → short "role" key during serialization, so reading the
        // token back surfaces the claim as type "role".
        Assert.Contains(jwtToken.Claims, c => c.Type == "role" && c.Value == "User");
        Assert.Contains(jwtToken.Claims, c => c.Type == "role" && c.Value == "Admin");
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldSetCorrectIssuer()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        Assert.True(_jwtConfig.Issuer == jwtToken.Issuer, $"JWT issuer must match configured value '{_jwtConfig.Issuer}' but was '{jwtToken.Issuer}'");
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldSetCorrectAudience()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        Assert.Contains(_jwtConfig.Audience, jwtToken.Audiences);
        // audience claim is enforced by ValidateTokenAsync — missing audience would silently invalidate every issued token
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldSetCorrectExpiration()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };
        var beforeGeneration = DateTime.UtcNow;

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        var expectedExpiration = beforeGeneration.Add(_jwtConfig.AccessTokenExpiry);
        Assert.InRange(jwtToken.ValidTo, expectedExpiration.AddSeconds(-5), expectedExpiration.AddSeconds(5));
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldContainUniqueJti()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };

        var token1 = await service.GenerateAccessTokenAsync(user, roles);
        var token2 = await service.GenerateAccessTokenAsync(user, roles);

        var handler = new JwtSecurityTokenHandler();
        var jwtToken1 = handler.ReadJwtToken(token1);
        var jwtToken2 = handler.ReadJwtToken(token2);

        var jti1 = jwtToken1.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value;
        var jti2 = jwtToken2.Claims.First(c => c.Type == JwtRegisteredClaimNames.Jti).Value;

        Assert.True(jti1 != jti2, $"each access token must carry a unique jti for revocation tracking, but got duplicate '{jti1}'");
    }

    [Fact]
    public async Task GenerateAccessTokenAsync_ShouldIncludeCoreClaims()
    {
        var service = CreateService();
        var user = CreateTestUser();
        // Note: FirstName, LastName, TimeZone, PreferredCurrency are now stored in User entity
        // and are no longer included in JWT. Profile data is fetched from /api/user/profile instead.

        var roles = new List<string> { "User" };

        var token = await service.GenerateAccessTokenAsync(user, roles);
        var handler = new JwtSecurityTokenHandler();
        var jwtToken = handler.ReadJwtToken(token);

        // Assert - verify core claims that ARE still included
        // Note: claim types are mapped when read - check for both original and mapped names
        Assert.Contains(jwtToken.Claims, c => c.Type == "user_id");
        Assert.Contains(jwtToken.Claims, c => c.Type == "sub" || c.Type == JwtRegisteredClaimNames.Sub);
        Assert.Contains(jwtToken.Claims, c => c.Type == "email" || c.Type == JwtRegisteredClaimNames.Email);
        Assert.Contains(jwtToken.Claims, c => c.Type == "email_verified");
        Assert.Contains(jwtToken.Claims, c => c.Type == "account_active");
    }

    #endregion

    #region ValidateTokenAsync Tests

    [Fact]
    public async Task ValidateTokenAsync_WithValidToken_ShouldReturnPrincipal()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };
        var token = await service.GenerateAccessTokenAsync(user, roles);

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(false);

        var principal = await service.ValidateTokenAsync(token);

        Assert.NotNull(principal);
        Assert.Contains(principal.Claims, c => c.Type == ClaimTypes.NameIdentifier);
        // NameIdentifier is required by [Authorize]/User.GetUserId(); missing it breaks every authenticated endpoint
    }

    [Fact]
    public async Task ValidateTokenAsync_WithRevokedToken_ShouldReturnNull()
    {
        var service = CreateService();
        var user = CreateTestUser();
        var roles = new List<string> { "User" };
        var token = await service.GenerateAccessTokenAsync(user, roles);

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var principal = await service.ValidateTokenAsync(token);

        Assert.True(principal is null, "revoked tokens MUST yield null principal — non-null return would mean revocation has no effect (security regression)");
    }

    [Fact]
    public async Task ValidateTokenAsync_WithInvalidToken_ShouldReturnNull()
    {
        var service = CreateService();
        var invalidToken = "invalid.token.here";

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(false);

        var principal = await service.ValidateTokenAsync(invalidToken);

        Assert.True(principal is null, $"malformed token '{invalidToken}' must not authenticate — non-null principal would mean signature validation is bypassed");
    }

    [Fact]
    public async Task ValidateTokenAsync_WithExpiredToken_ShouldReturnNull()
    {
        var shortExpiryConfig = new JwtConfiguration
        {
            Key = TestSecretKey,
            Issuer = "SailNexus-Test",
            Audience = "SailNexus-Test-Audience",
            AccessTokenExpiry = TimeSpan.FromMilliseconds(1), // Very short expiry
            RefreshTokenExpiry = TimeSpan.FromDays(7)
        };

        var service = new JwtTokenService(
            Options.Create(shortExpiryConfig),
            _mockLogger.Object,
            _mockServiceProvider.Object,
            _mockRevokedTokenRepository.Object,
            _mockHttpContextAccessor.Object);

        var user = CreateTestUser();
        var roles = new List<string> { "User" };
        var token = await service.GenerateAccessTokenAsync(user, roles);

        await Task.Delay(100); // Wait for token to expire

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(false);

        var principal = await service.ValidateTokenAsync(token);

        Assert.True(principal is null, "expired tokens must fail validation — non-null principal would defeat AccessTokenExpiry enforcement");
    }

    #endregion

    #region GetPrincipalFromExpiredToken Tests

    [Fact]
    public async Task GetPrincipalFromExpiredToken_WithValidExpiredToken_ShouldReturnPrincipal()
    {
        var shortExpiryConfig = new JwtConfiguration
        {
            Key = TestSecretKey,
            Issuer = "SailNexus-Test",
            Audience = "SailNexus-Test-Audience",
            AccessTokenExpiry = TimeSpan.FromMilliseconds(1),
            RefreshTokenExpiry = TimeSpan.FromDays(7)
        };

        var service = new JwtTokenService(
            Options.Create(shortExpiryConfig),
            _mockLogger.Object,
            _mockServiceProvider.Object,
            _mockRevokedTokenRepository.Object,
            _mockHttpContextAccessor.Object);

        var user = CreateTestUser();
        var roles = new List<string> { "User" };
        var token = await service.GenerateAccessTokenAsync(user, roles);

        await Task.Delay(100); // Wait for token to expire

        var principal = service.GetPrincipalFromExpiredToken(token);

        Assert.NotNull(principal);
        Assert.Contains(principal.Claims, c => c.Type == ClaimTypes.NameIdentifier);
        // refresh-token flow depends on extracting user identity from an expired access token; missing NameIdentifier breaks token rotation
    }

    [Fact]
    public void GetPrincipalFromExpiredToken_WithInvalidToken_ShouldReturnNull()
    {
        var service = CreateService();
        var invalidToken = "completely.invalid.token";

        var principal = service.GetPrincipalFromExpiredToken(invalidToken);

        Assert.True(principal is null, $"malformed token '{invalidToken}' must not yield a principal even on the expired-token path — signature must still validate");
    }

    #endregion

    #region RevokeRefreshTokenAsync Tests

    [Fact]
    public async Task RevokeRefreshTokenAsync_ShouldCallRepository()
    {
        var service = CreateService();
        var refreshToken = "test-refresh-token-value";

        _mockRevokedTokenRepository.Setup(r => r.RevokeTokenAsync(It.IsAny<string>(), It.IsAny<DateTime>()))
            .Returns(Task.CompletedTask);

        await service.RevokeRefreshTokenAsync(refreshToken);

        _mockRevokedTokenRepository.Verify(
            r => r.RevokeTokenAsync(It.IsAny<string>(), It.IsAny<DateTime>()),
            Times.Once);
    }

    #endregion

    #region IsRefreshTokenValidAsync Tests

    [Fact]
    public async Task IsRefreshTokenValidAsync_WhenNotRevoked_ShouldReturnTrue()
    {
        var service = CreateService();
        var refreshToken = "test-refresh-token-value";

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(false);

        var isValid = await service.IsRefreshTokenValidAsync(refreshToken);

        Assert.True(isValid, "freshly generated refresh token (not in revocation list) must be valid");
    }

    [Fact]
    public async Task IsRefreshTokenValidAsync_WhenRevoked_ShouldReturnFalse()
    {
        var service = CreateService();
        var refreshToken = "test-refresh-token-value";

        _mockRevokedTokenRepository.Setup(r => r.IsTokenRevokedAsync(It.IsAny<string>()))
            .ReturnsAsync(true);

        var isValid = await service.IsRefreshTokenValidAsync(refreshToken);

        Assert.False(isValid, "revoked refresh token MUST be rejected — true return would allow re-use after logout (security regression)");
    }

    #endregion

    #region GeneratePasswordResetToken Tests

    [Fact]
    public void GeneratePasswordResetToken_ShouldReturnValidToken()
    {
        var service = CreateService();
        var userId = "user-123";

        var token = service.GeneratePasswordResetToken(userId);

        Assert.NotNull(token);
        Assert.NotEmpty(token);
        Assert.Contains(".", token); // Format: base64.signature — separator is required for ValidatePasswordResetToken to split payload from HMAC
    }

    [Fact]
    public void GeneratePasswordResetToken_ShouldReturnUniqueTokens()
    {
        var service = CreateService();
        var userId = "user-123";

        var token1 = service.GeneratePasswordResetToken(userId);
        var token2 = service.GeneratePasswordResetToken(userId);

        Assert.True(token1 != token2, "same-user reset tokens must include nonce/timestamp entropy — duplicate output would let an old reset link still work after the user requests a new one");
    }

    #endregion

    #region ValidatePasswordResetToken Tests

    [Fact]
    public void ValidatePasswordResetToken_WithValidToken_ShouldReturnTrue()
    {
        var service = CreateService();
        var userId = "user-123";
        var token = service.GeneratePasswordResetToken(userId);

        var isValid = service.ValidatePasswordResetToken(token, userId);

        Assert.True(isValid, $"freshly generated reset token must validate against the same userId '{userId}' that generated it");
    }

    [Fact]
    public void ValidatePasswordResetToken_WithWrongUserId_ShouldReturnFalse()
    {
        var service = CreateService();
        var userId = "user-123";
        var wrongUserId = "user-456";
        var token = service.GeneratePasswordResetToken(userId);

        var isValid = service.ValidatePasswordResetToken(token, wrongUserId);

        Assert.False(isValid, $"reset token issued for '{userId}' MUST NOT validate for different user '{wrongUserId}' — would allow account takeover");
    }

    [Fact]
    public void ValidatePasswordResetToken_WithInvalidFormat_ShouldReturnFalse()
    {
        var service = CreateService();
        var invalidToken = "invalid-token-without-signature";

        var isValid = service.ValidatePasswordResetToken(invalidToken, "user-123");

        Assert.False(isValid, $"token '{invalidToken}' missing the '.' separator must be rejected before HMAC compare");
    }

    [Fact]
    public void ValidatePasswordResetToken_WithTamperedSignature_ShouldReturnFalse()
    {
        var service = CreateService();
        var userId = "user-123";
        var token = service.GeneratePasswordResetToken(userId);
        var tamperedToken = token.Substring(0, token.Length - 5) + "xxxxx";

        var isValid = service.ValidatePasswordResetToken(tamperedToken, userId);

        Assert.False(isValid, "tampered HMAC signature MUST fail validation — true return would defeat token integrity (security regression)");
    }

    #endregion

    #region GenerateEmailVerificationToken Tests

    [Fact]
    public void GenerateEmailVerificationToken_ShouldReturnValidToken()
    {
        var service = CreateService();
        var userId = "user-123";

        var token = service.GenerateEmailVerificationToken(userId);

        Assert.NotNull(token);
        Assert.NotEmpty(token);
        Assert.Contains(".", token);
    }

    #endregion

    #region ValidateEmailVerificationToken Tests

    [Fact]
    public void ValidateEmailVerificationToken_WithValidToken_ShouldReturnTrue()
    {
        var service = CreateService();
        var userId = "user-123";
        var token = service.GenerateEmailVerificationToken(userId);

        var isValid = service.ValidateEmailVerificationToken(token, userId);

        Assert.True(isValid, $"freshly generated email verification token must validate against the same userId '{userId}'");
    }

    [Fact]
    public void ValidateEmailVerificationToken_WithWrongUserId_ShouldReturnFalse()
    {
        var service = CreateService();
        var userId = "user-123";
        var wrongUserId = "user-456";
        var token = service.GenerateEmailVerificationToken(userId);

        var isValid = service.ValidateEmailVerificationToken(token, wrongUserId);

        Assert.False(isValid, $"email verification token issued for '{userId}' MUST NOT validate for '{wrongUserId}' — would allow confirming someone else's email");
    }

    #endregion

    #region Helper Methods

    private static ApplicationUser CreateTestUser()
    {
        return new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = "testuser@example.com",
            Email = "testuser@example.com",
            EmailConfirmed = true,
            IsActive = true
            // Note: FirstName/LastName now stored in User entity, not ApplicationUser
        };
    }

    #endregion
}

/// <summary>
/// Tests for RevokedTokenRepository
/// </summary>
public class RevokedTokenRepositoryTests
{
    private readonly Mock<ILogger<RevokedTokenRepository>> _mockLogger;
    private readonly RevokedTokenRepository _sut;

    public RevokedTokenRepositoryTests()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMemoryCache();
        services.AddScoped<SailNexus.Infrastructure.ICacheService, SailNexus.Infrastructure.MemoryCacheService>();
        // Add an in-memory SailboatNexusContext for DB persistence tests
        services.AddDbContext<SailNexus.Data.SailboatNexusContext>(options =>
            options.UseInMemoryDatabase($"RevokedTokenTest_{Guid.NewGuid()}"));
        var provider = services.BuildServiceProvider();
        _mockLogger = new Mock<ILogger<RevokedTokenRepository>>();
        _sut = new RevokedTokenRepository(provider, _mockLogger.Object);
    }

    [Fact]
    public async Task RevokeTokenAsync_ShouldStoreToken()
    {
        var token = "test-token";
        var expiry = DateTime.UtcNow.AddHours(1);

        await _sut.RevokeTokenAsync(token, expiry);

        var isRevoked = await _sut.IsTokenRevokedAsync(token);
        Assert.True(isRevoked, $"token '{token}' was just revoked via RevokeTokenAsync — IsTokenRevokedAsync must reflect the write");
    }

    [Fact]
    public async Task IsTokenRevokedAsync_WhenNotRevoked_ShouldReturnFalse()
    {
        var token = "not-revoked-token";

        var isRevoked = await _sut.IsTokenRevokedAsync(token);

        Assert.False(isRevoked, $"token '{token}' was never revoked — true return would mean every unknown token is treated as revoked (would break login)");
    }

    [Fact]
    public async Task IsTokenRevokedAsync_WhenRevoked_ShouldReturnTrue()
    {
        var token = "revoked-token";
        await _sut.RevokeTokenAsync(token, DateTime.UtcNow.AddHours(1));

        var isRevoked = await _sut.IsTokenRevokedAsync(token);

        Assert.True(isRevoked, $"token '{token}' was revoked with future expiry — must read-back as revoked (cache+DB consistency)");
    }

    [Fact]
    public async Task CleanupExpiredTokensAsync_ShouldNotThrow()
    {
        // Arrange & Act & Assert
        await _sut.CleanupExpiredTokensAsync(); // Should not throw
    }
}
