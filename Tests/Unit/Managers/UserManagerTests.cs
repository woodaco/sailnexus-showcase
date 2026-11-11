using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Moq;
using SailNexus.Data;
using SailNexus.DTOs.Users;
using SailNexus.Models.Auth;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Boats.CloudStorage;
using SailNexus.Services.Notifications;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Managers;

/// <summary>
/// Unit tests for UserManager covering authentication, registration, profile management,
/// password operations, and two-factor authentication.
/// </summary>
public class UserManagerTests : TestBase
{
    private readonly Mock<IUserRepository> _mockUserRepository;
    private readonly Mock<UserManager<ApplicationUser>> _mockIdentityUserManager;
    private readonly Mock<SignInManager<ApplicationUser>> _mockSignInManager;
    private readonly SailboatNexusContext _context;
    private readonly Mock<IConfiguration> _mockConfiguration;
    private readonly Mock<ITransactionalEmailService> _mockNotificationService;
    private readonly Mock<ICloudImageUploader> _mockImageStorageService;
    private readonly Mock<IEmailService> _mockEmailService;
    private readonly Mock<IJwtTokenService> _mockJwtTokenService;
    private readonly Mock<IRefreshTokenStore> _mockRefreshTokenStore;
    private readonly Mock<IJwtRevocationStore> _mockJwtRevocationStore;
    private readonly Mock<IAuthTokenIssuer> _mockAuthTokenIssuer;
    private readonly Mock<ILogger<SailNexus.Managers.Concrete.UserManager>> _mockLogger;
    private readonly SailNexus.Managers.Concrete.UserManager _sut;

    private readonly Mock<ISignInPolicy> _mockSignInPolicy;
    private readonly Mock<IAuthSessionTrackingService> _mockSessionTracking = new();

    public UserManagerTests()
    {
        _mockUserRepository = new Mock<IUserRepository>();
        _mockIdentityUserManager = MockHelpers.CreateMockUserManager();
        _mockSignInManager = MockHelpers.CreateMockSignInManager(_mockIdentityUserManager.Object);

        // Create in-memory database context
        var options = new DbContextOptionsBuilder<SailboatNexusContext>()
            .UseInMemoryDatabase(databaseName: $"TestDb_{Guid.NewGuid()}")
            .Options;
        _context = new SailboatNexusContext(options);

        _mockConfiguration = CreateMockConfiguration();
        _mockNotificationService = new Mock<ITransactionalEmailService>();
        _mockImageStorageService = new Mock<ICloudImageUploader>();
        _mockEmailService = new Mock<IEmailService>();
        _mockJwtTokenService = new Mock<IJwtTokenService>();
        _mockJwtTokenService.Setup(s => s.GenerateAccessTokenAsync(It.IsAny<ApplicationUser>(), It.IsAny<IList<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>()))
            .ReturnsAsync("test-jwt-token");

        _mockRefreshTokenStore = new Mock<IRefreshTokenStore>();
        _mockRefreshTokenStore
            .Setup(s => s.IssueAsync(It.IsAny<string>(), It.IsAny<TimeSpan>(), It.IsAny<Guid?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IssuedRefreshToken("test-refresh-token", Guid.NewGuid(), DateTime.UtcNow.AddDays(30)));

        _mockJwtRevocationStore = new Mock<IJwtRevocationStore>();

        _mockAuthTokenIssuer = new Mock<IAuthTokenIssuer>();
        _mockAuthTokenIssuer
            .Setup(s => s.IssueAsync(It.IsAny<IssueAuthTokenRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new IssuedSessionTokens(
                AccessToken: "test-jwt-token",
                RawRefreshToken: "test-refresh-token",
                RefreshTokenExpiresAt: DateTime.UtcNow.AddDays(30),
                Roles: new List<string> { "User" },
                SessionId: Guid.NewGuid()));

        _mockLogger = CreateMockLogger<SailNexus.Managers.Concrete.UserManager>();

        _mockSignInPolicy = new Mock<ISignInPolicy>();
        _mockSignInPolicy.Setup(p => p.DecideAsync(It.IsAny<ApplicationUser>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(SignInDecision.Allow);

        _sut = new SailNexus.Managers.Concrete.UserManager(
            _mockUserRepository.Object,
            _mockIdentityUserManager.Object,
            _mockSignInManager.Object,
            _context,
            _mockConfiguration.Object,
            _mockNotificationService.Object,
            _mockImageStorageService.Object,
            _mockEmailService.Object,
            _mockJwtTokenService.Object,
            _mockRefreshTokenStore.Object,
            _mockJwtRevocationStore.Object,
            _mockAuthTokenIssuer.Object,
            _mockSignInPolicy.Object,
            _mockSessionTracking.Object,
            MockHelpers.CreateAccountAccessPolicy(null, _mockSessionTracking.Object, _mockJwtRevocationStore.Object),
            _mockLogger.Object
        );
    }

    #region S20 account access (FIND-080)

    [Fact]
    public async Task LoginAsync_LockedOutAccount_IsRefusedBeforeThePassword_S20()
    {
        // S20: the account-access policy answers a lockout before the password is
        // checked, exactly as Identity would, so the lockout is one truth.
        var user = new ApplicationUser
        {
            Id = "locked-user",
            Email = "locked@example.com",
            UserName = "locked@example.com",
            IsActive = true,
            LockoutEnabled = true,
            LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10),
        };
        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);

        var result = await _sut.LoginAsync(new UserLoginRequest { Email = user.Email, Password = "Password123!" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ACCOUNT_LOCKED");
        _mockSignInManager.Verify(x => x.PasswordSignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_SoftDeletedAccount_IsRefused_S20()
    {
        var user = new ApplicationUser
        {
            Id = "deleted-user",
            Email = "deleted@example.com",
            UserName = "deleted@example.com",
            IsActive = true,
            IsDeleted = true,
        };
        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(user.Email)).ReturnsAsync(user);

        var result = await _sut.LoginAsync(new UserLoginRequest { Email = user.Email, Password = "Password123!" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ACCOUNT_DISABLED");
        _mockSignInManager.Verify(x => x.PasswordSignInAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<bool>(), It.IsAny<bool>()), Times.Never);
    }

    [Fact]
    public async Task RefreshTokenAsync_InactiveAccount_IsRefused_AndTheRotatedSessionEnds_S20()
    {
        // S20 / FIND-080: refresh used to check no account state at all, so a
        // disabled user's refresh token kept minting access tokens.
        var familyId = Guid.NewGuid();
        var user = new ApplicationUser { Id = "inactive-user", Email = "inactive@example.com", IsActive = false };
        _mockRefreshTokenStore
            .Setup(s => s.RotateAsync("raw-refresh", It.IsAny<TimeSpan>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RefreshRotationResult(
                RefreshRotationStatus.Rotated,
                new IssuedRefreshToken("rotated-raw", familyId, DateTime.UtcNow.AddDays(7)),
                user.Id));
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(user.Id)).ReturnsAsync(user);

        var result = await _sut.RefreshTokenAsync(new RefreshTokenRequest { RefreshToken = "raw-refresh" });

        result.Success.Should().BeFalse();
        result.ErrorCode.Should().Be("ACCOUNT_DISABLED");
        result.Token.Should().BeNullOrEmpty();
        _mockRefreshTokenStore.Verify(s => s.RevokeFamilyAsync(familyId, "account_inactive", It.IsAny<CancellationToken>()), Times.Once);
        _mockJwtRevocationStore.Verify(s => s.RevokeSessionAsync(familyId, "account_inactive", It.IsAny<CancellationToken>()), Times.Once);
        _mockJwtTokenService.Verify(j => j.GenerateAccessTokenAsync(
            It.IsAny<ApplicationUser>(), It.IsAny<IList<string>>(), It.IsAny<bool>(), It.IsAny<Guid?>()), Times.Never);
    }

    #endregion

    #region LoginAsync Tests

    [Fact]
    public async Task LoginAsync_WithValidCredentials_ShouldReturnSuccessWithTokens()
    {
        // Arrange
        var request = new UserLoginRequest
        {
            Email = "test@example.com",
            Password = "Password123!",
            RememberMe = false
        };

        var user = new ApplicationUser
        {
            Id = "user123",
            Email = request.Email,
            UserName = request.Email,
            // Note: FirstName/LastName now stored in User entity, not ApplicationUser
            EmailConfirmed = true
        };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync(user);

        _mockSignInManager.Setup(x => x.PasswordSignInAsync(
            user, request.Password, request.RememberMe, It.IsAny<bool>()))
            .ReturnsAsync(SignInResult.Success);

        _mockIdentityUserManager.Setup(x => x.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "User" });

        // Act
        var result = await _sut.LoginAsync(request);

        // Assert
        Assert.True(result.Success, $"LoginAsync with valid credentials must report Success=true; got Success={result.Success}, ErrorCode={result.ErrorCode}, Message={result.Message}");
        Assert.NotNull(result.Token);
        Assert.NotNull(result.RefreshToken);
        Assert.NotNull(result.User);
        Assert.Equal("Login successful", result.Message);
    }

    [Fact]
    public async Task LoginAsync_WithInvalidCredentials_ShouldReturnFailure()
    {
        var request = new UserLoginRequest
        {
            Email = "test@example.com",
            Password = "WrongPassword"
        };

        _mockSignInManager.Setup(x => x.PasswordSignInAsync(
            request.Email, request.Password, It.IsAny<bool>(), false))
            .ReturnsAsync(SignInResult.Failed);

        var result = await _sut.LoginAsync(request);

        Assert.False(result.Success, $"LoginAsync with invalid credentials must report Success=false; got Success={result.Success}, Token={result.Token}, ErrorCode={result.ErrorCode}");
        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
    }

    [Fact]
    public async Task LoginAsync_WhenExceptionOccurs_ShouldReturnLoginError()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "Password123!" };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("Database connection failed"));

        var result = await _sut.LoginAsync(request);

        Assert.False(result.Success, $"LoginAsync must surface unexpected exceptions as Success=false (not propagate); got Success={result.Success}, ErrorCode={result.ErrorCode}");
        Assert.Equal("LOGIN_ERROR", result.ErrorCode);
    }

    #endregion

    #region RegisterAsync Tests

    [Fact]
    public async Task RegisterAsync_WithValidData_ShouldReturnSuccess()
    {
        var request = new UserRegistrationRequest
        {
            Email = "newuser@example.com",
            Password = "SecurePassword123!",
            FirstName = "New",
            LastName = "User"
        };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _mockIdentityUserManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), request.Password))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<string> { "User" });

        var result = await _sut.RegisterAsync(request);

        Assert.True(result.Success, $"RegisterAsync with valid data must report Success=true; got Success={result.Success}, ErrorCode={result.ErrorCode}, Message={result.Message}");
        Assert.Equal("Registration successful", result.Message);
        Assert.NotNull(result.User);
    }

    [Fact]
    public async Task RegisterAsync_WithExistingEmail_ShouldReturnUserExistsError()
    {
        var request = new UserRegistrationRequest { Email = "existing@example.com", Password = "Password123!" };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync(new ApplicationUser { Id = "existing", Email = request.Email });

        var result = await _sut.RegisterAsync(request);

        Assert.False(result.Success, $"RegisterAsync with existing email must report Success=false; got Success={result.Success}, ErrorCode={result.ErrorCode}");
        Assert.Equal("USER_EXISTS", result.ErrorCode);
    }

    [Fact]
    public async Task RegisterAsync_WhenIdentityCreationFails_ShouldReturnRegistrationFailed()
    {
        var request = new UserRegistrationRequest { Email = "newuser@example.com", Password = "weak" };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync((ApplicationUser?)null);

        var identityError = new IdentityError { Code = "PasswordTooWeak", Description = "Password is too weak" };
        _mockIdentityUserManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), request.Password))
            .ReturnsAsync(IdentityResult.Failed(identityError));

        var result = await _sut.RegisterAsync(request);

        Assert.False(result.Success, $"RegisterAsync must report Success=false when Identity creation fails; got Success={result.Success}, ErrorCode={result.ErrorCode}, Errors=[{string.Join(",", result.Errors ?? new List<string>())}]");
        Assert.Equal("REGISTRATION_FAILED", result.ErrorCode);
        Assert.Contains("Password is too weak", result.Errors);
    }

    [Fact]
    public async Task RegisterAsync_ShouldSendWelcomeNotification()
    {
        var request = new UserRegistrationRequest
        {
            Email = "newuser@example.com",
            Password = "SecurePassword123!",
            FirstName = "New",
            LastName = "User"
        };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _mockIdentityUserManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), request.Password))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<string> { "User" });

        await _sut.RegisterAsync(request);

        // Assert — UserManager now routes welcome email through the narrow
        // transactional email service (SendWelcomeEmailAsync).
        _mockNotificationService.Verify(
            x => x.SendWelcomeEmailAsync(It.IsAny<string>(), It.IsAny<string>()),
            Times.Once);
    }

    #endregion

    #region ChangePasswordAsync Tests

    [Fact]
    public async Task ChangePasswordAsync_WithValidData_ShouldSucceed()
    {
        var userId = "user123";
        var request = new PasswordChangeRequest
        {
            CurrentPassword = "OldPassword123!",
            NewPassword = "NewPassword456!"
        };

        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword))
            .ReturnsAsync(IdentityResult.Success);

        // Act & Assert - should not throw
        await _sut.ChangePasswordAsync(userId, request);

        _mockIdentityUserManager.Verify(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword), Times.Once);
    }

    [Fact]
    public async Task ChangePasswordAsync_RevokesEverySession_ThenReturnsTheCallersNewSessionPair_FIND078()
    {
        // S19 / FIND-078: every session ends (the caller's too) and the caller gets a new one,
        // whose pair is returned. Before S19 nothing was returned and the caller was signed out.
        var userId = "user-s19";
        var request = new PasswordChangeRequest { CurrentPassword = "OldPassword123!", NewPassword = "NewPassword456!" };
        var user = new ApplicationUser { Id = userId };
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword))
            .ReturnsAsync(IdentityResult.Success);

        var order = new List<string>();
        _mockSessionTracking.Setup(s => s.RevokeAllSessionsAsync(userId, "password_changed", It.IsAny<CancellationToken>()))
            .Callback(() => order.Add("revoke"))
            .ReturnsAsync(2);
        IssueAuthTokenRequest? issued = null;
        _mockAuthTokenIssuer
            .Setup(s => s.IssueAsync(It.IsAny<IssueAuthTokenRequest>(), It.IsAny<CancellationToken>()))
            .Callback<IssueAuthTokenRequest, CancellationToken>((r, _) => { issued = r; order.Add("issue"); })
            .ReturnsAsync(new IssuedSessionTokens("new-access", "new-refresh", DateTime.UtcNow.AddDays(7), new List<string>(), Guid.NewGuid()));

        var tokens = await _sut.ChangePasswordAsync(userId, request, callerTokenLifetime: TimeSpan.FromMinutes(30), ipAddress: "10.0.0.9");

        tokens.Token.Should().Be("new-access");
        tokens.RefreshToken.Should().Be("new-refresh");
        order.Should().Equal("revoke", "issue");
        issued!.User.Should().BeSameAs(user);
        issued.RememberMe.Should().BeFalse("a standard-lifetime caller token was not remember-me");
        issued.IpAddress.Should().Be("10.0.0.9");
        _mockRefreshTokenStore.Verify(s => s.RevokeAllForUserAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordAsync_LegacyCutoff_IsBeforeTheCurrentSecond_SoTheNewTokenSurvives_FIND078()
    {
        // The middleware rejects iat <= cutoff in unix seconds. The cutoff for sid-less (pre-S18)
        // tokens must sit before the current second, or the caller's new token (iat = this second)
        // is rejected — the 401 storm of FIND-078 (the old cutoff was DateTime.UtcNow).
        var userId = "user-s19-cutoff";
        var request = new PasswordChangeRequest { CurrentPassword = "OldPassword123!", NewPassword = "NewPassword456!" };
        var user = new ApplicationUser { Id = userId };
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword))
            .ReturnsAsync(IdentityResult.Success);
        DateTime? cutoff = null;
        _mockJwtRevocationStore
            .Setup(s => s.RevokeAllForUserAsync(userId, It.IsAny<DateTime>(), "password_changed", It.IsAny<CancellationToken>()))
            .Callback<string, DateTime, string, CancellationToken>((_, c, _, _) => cutoff = c)
            .Returns(Task.CompletedTask);

        var before = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        await _sut.ChangePasswordAsync(userId, request);

        cutoff.Should().NotBeNull();
        new DateTimeOffset(cutoff!.Value, TimeSpan.Zero).ToUnixTimeSeconds().Should().BeLessThan(before);
    }

    [Fact]
    public async Task ChangePasswordAsync_RememberMeCaller_GetsARememberMeSession()
    {
        var userId = "user-s19-rm";
        var request = new PasswordChangeRequest { CurrentPassword = "OldPassword123!", NewPassword = "NewPassword456!" };
        var user = new ApplicationUser { Id = userId };
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword))
            .ReturnsAsync(IdentityResult.Success);
        IssueAuthTokenRequest? issued = null;
        _mockAuthTokenIssuer
            .Setup(s => s.IssueAsync(It.IsAny<IssueAuthTokenRequest>(), It.IsAny<CancellationToken>()))
            .Callback<IssueAuthTokenRequest, CancellationToken>((r, _) => issued = r)
            .ReturnsAsync(new IssuedSessionTokens("a", "r", DateTime.UtcNow.AddDays(90), new List<string>(), Guid.NewGuid()));

        await _sut.ChangePasswordAsync(userId, request, callerTokenLifetime: TimeSpan.FromDays(30));

        issued!.RememberMe.Should().BeTrue("a 30-day caller token is a remember-me sign-in");
    }

    [Fact]
    public async Task ChangePasswordAsync_WithNonExistentUser_ShouldThrowArgumentException()
    {
        var userId = "nonexistent";
        var request = new PasswordChangeRequest
        {
            CurrentPassword = "OldPassword123!",
            NewPassword = "NewPassword456!"
        };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync((ApplicationUser?)null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.ChangePasswordAsync(userId, request));
    }

    [Fact]
    public async Task ChangePasswordAsync_WithWrongCurrentPassword_ShouldThrowInvalidOperationException()
    {
        var userId = "user123";
        var request = new PasswordChangeRequest
        {
            CurrentPassword = "WrongPassword",
            NewPassword = "NewPassword456!"
        };

        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        var identityError = new IdentityError { Code = "PasswordMismatch", Description = "Incorrect password" };
        _mockIdentityUserManager.Setup(x => x.ChangePasswordAsync(user, request.CurrentPassword, request.NewPassword))
            .ReturnsAsync(IdentityResult.Failed(identityError));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _sut.ChangePasswordAsync(userId, request));
    }

    #endregion

    #region GetUserProfileAsync Tests

    [Fact]
    public async Task GetUserProfileAsync_WithExistingUser_ShouldReturnUserDto()
    {
        var userId = "user123";
        var user = new ApplicationUser
        {
            Id = userId,
            Email = "test@example.com",
            // Note: FirstName/LastName/CreatedDate now in User entity
            CreatedAt = DateTime.UtcNow.AddMonths(-1)
        };

        // Create matching User entity in database for profile data
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            CreatedDate = DateTime.UtcNow.AddMonths(-1),
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "User" });

        var result = await _sut.GetUserProfileAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(userId, result.Id);
        Assert.Equal("test@example.com", result.Email);
        Assert.Equal("Test", result.FirstName);
        Assert.Equal("User", result.LastName);
    }

    [Fact]
    public async Task GetUserProfileAsync_WithNonExistentUser_ShouldThrowArgumentException()
    {
        var userId = "nonexistent";

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync((ApplicationUser?)null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.GetUserProfileAsync(userId));
    }

    #endregion

    #region Profile subscription (S02 review: the shared ActiveSubscriptions rule)

    [Theory]
    // A running Stripe trial is entitled (enforcement treats it as its plan).
    [InlineData("trialing", 20, "pro", "trialing")]
    [InlineData("active", 20, "pro", "active")]
    // An active row whose period already ended no longer entitles.
    [InlineData("active", -1, "free", "active")]
    [InlineData("past_due", 20, "free", "active")]
    [InlineData("canceled", 20, "free", "active")]
    public async Task GetUserProfileAsync_SubscriptionPlan_FollowsTheSharedEntitlementRule(
        string status, int periodEndDays, string expectedPlan, string expectedStatus)
    {
        var userId = $"sub-{status}-{periodEndDays}";
        var profile = await SeedProfileAsync(userId);
        _context.UserSubscriptions.Add(Row(profile, "pro", status, DateTime.UtcNow.AddDays(periodEndDays),
            SailNexus.Models.Subscription.SubscriptionSource.Stripe, createdDaysAgo: 5));
        await _context.SaveChangesAsync();

        var result = await _sut.GetUserProfileAsync(userId);

        Assert.Equal(expectedPlan, result.Subscription.Plan);
        Assert.Equal(expectedStatus, result.Subscription.Status);
    }

    [Fact]
    public async Task GetUserProfileAsync_AfterGrantThenCheckout_ShowsThePaidRow()
    {
        var userId = "sub-grant-then-checkout";
        var profile = await SeedProfileAsync(userId);
        var endedGrant = Row(profile, "basic", "canceled", DateTime.UtcNow.AddDays(25),
            SailNexus.Models.Subscription.SubscriptionSource.AdminGrant, createdDaysAgo: 10);
        endedGrant.EndedAt = DateTime.UtcNow.AddDays(-1);
        // An older still-"active" grant that was never ended must not win over the newer paid row either.
        var olderGrant = Row(profile, "basic", "active", DateTime.UtcNow.AddDays(25),
            SailNexus.Models.Subscription.SubscriptionSource.AdminGrant, createdDaysAgo: 30);
        _context.UserSubscriptions.AddRange(olderGrant, endedGrant,
            Row(profile, "enterprise", "active", DateTime.UtcNow.AddDays(29),
                SailNexus.Models.Subscription.SubscriptionSource.Stripe, createdDaysAgo: 1));
        await _context.SaveChangesAsync();

        var result = await _sut.GetUserProfileAsync(userId);

        Assert.Equal("enterprise", result.Subscription.Plan);
    }

    private async Task<SailNexus.Models.User> SeedProfileAsync(string userId)
    {
        var user = new ApplicationUser { Id = userId, Email = $"{userId}@example.com" };
        var profile = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = user.Email,
            FirstName = "Sub",
            LastName = "Scriber",
            CreatedDate = DateTime.UtcNow.AddMonths(-1),
            IsActive = true,
        };
        _context.Users.Add(profile);
        await _context.SaveChangesAsync();
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId)).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user)).ReturnsAsync(new List<string> { "User" });
        return profile;
    }

    private static SailNexus.Models.Subscription.UserSubscription Row(
        SailNexus.Models.User profile, string planId, string status, DateTime periodEnd, string source, int createdDaysAgo) => new()
    {
        AspNetUserId = profile.AspNetUserId,
        UserId = profile.Id,
        PlanId = planId,
        Status = status,
        CurrentPeriodStart = periodEnd.AddMonths(-1),
        CurrentPeriodEnd = periodEnd,
        StripeSubscriptionId = $"sub_{Guid.NewGuid():N}",
        StripeCustomerId = $"cus_{Guid.NewGuid():N}",
        StripePriceId = $"price_{planId}",
        Source = source,
        CreatedAt = DateTime.UtcNow.AddDays(-createdDaysAgo),
    };

    #endregion

    #region UpdateUserProfileAsync Tests

    [Fact]
    public async Task UpdateUserProfileAsync_WithValidData_ShouldSucceed()
    {
        var userId = "user123";
        var user = new ApplicationUser { Id = userId };
        var userDto = new UserDto { FirstName = "New", LastName = "Name" };

        // Create existing User entity in database
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "test@example.com",
            FirstName = "Old",
            LastName = "Name",
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        await _sut.UpdateUserProfileAsync(userId, userDto);

        // Assert - verify User entity was updated
        var updatedUser = await _context.Users.FirstAsync(u => u.AspNetUserId == userId);
        Assert.Equal("New", updatedUser.FirstName);
        Assert.Equal("Name", updatedUser.LastName);
    }

    [Fact]
    public async Task UpdateUserProfileAsync_WithAvatarUpload_ShouldUploadImage()
    {
        var userId = "user123";
        var user = new ApplicationUser { Id = userId };
        var base64Image = "data:image/jpeg;base64,/9j/4AAQSkZJRgABAQAAAQABAAD/2wBDAAMC";
        var userDto = new UserDto { FirstName = "Test", LastName = "User", Avatar = base64Image };

        // Create existing User entity in database
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "test@example.com",
            FirstName = "Old",
            LastName = "User",
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockImageStorageService.Setup(x => x.UploadImageAsync(It.IsAny<string>(), "avatars", It.IsAny<string>()))
            .ReturnsAsync(new ImageUploadResult { Success = true, PublicUrl = "https://storage/avatars/user123.jpg" });

        _mockIdentityUserManager.Setup(x => x.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        await _sut.UpdateUserProfileAsync(userId, userDto);

        _mockImageStorageService.Verify(
            x => x.UploadImageAsync(It.IsAny<string>(), "avatars", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task UpdateUserProfileAsync_WithNonExistentUser_ShouldThrowArgumentException()
    {
        var userId = "nonexistent";
        var userDto = new UserDto { FirstName = "Test" };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync((ApplicationUser?)null);

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UpdateUserProfileAsync(userId, userDto));
    }

    #endregion

    #region SendPasswordResetEmailAsync Tests

    [Fact]
    public async Task SendPasswordResetEmailAsync_WithExistingUser_ShouldSendEmail()
    {
        var email = "test@example.com";
        var user = new ApplicationUser { Email = email };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.GeneratePasswordResetTokenAsync(user))
            .ReturnsAsync("reset-token");

        _mockEmailService.Setup(x => x.SendPasswordResetAsync(email, "reset-token"))
            .ReturnsAsync(true);

        await _sut.SendPasswordResetEmailAsync(email);

        _mockEmailService.Verify(x => x.SendPasswordResetAsync(email, "reset-token"), Times.Once);
    }

    [Fact]
    public async Task SendPasswordResetEmailAsync_WithNonExistentUser_ShouldNotSendEmail()
    {
        var email = "nonexistent@example.com";

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ReturnsAsync((ApplicationUser?)null);

        await _sut.SendPasswordResetEmailAsync(email);

        // Assert - no exception, but no email sent
        _mockEmailService.Verify(x => x.SendPasswordResetAsync(It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region ResetPasswordAsync Tests

    [Fact]
    public async Task ResetPasswordAsync_WithValidToken_ShouldReturnTrue()
    {
        var userId = "user123";
        var token = "valid-reset-token";
        var newPassword = "NewPassword123!";
        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.ResetPasswordAsync(user, token, newPassword))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.ResetPasswordAsync(userId, token, newPassword);

        Assert.True(result, $"ResetPasswordAsync must return true when Identity reports Success for userId={userId}; got {result}");
    }

    [Fact]
    public async Task ResetPasswordAsync_WithInvalidToken_ShouldReturnFalse()
    {
        var userId = "user123";
        var token = "invalid-token";
        var newPassword = "NewPassword123!";
        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        var identityError = new IdentityError { Code = "InvalidToken", Description = "Invalid token" };
        _mockIdentityUserManager.Setup(x => x.ResetPasswordAsync(user, token, newPassword))
            .ReturnsAsync(IdentityResult.Failed(identityError));

        var result = await _sut.ResetPasswordAsync(userId, token, newPassword);

        Assert.False(result, $"ResetPasswordAsync must return false when Identity reports an InvalidToken failure; got {result}");
    }

    [Fact]
    public async Task ResetPasswordAsync_WithNonExistentUser_ShouldReturnFalse()
    {
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync("nonexistent"))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.ResetPasswordAsync("nonexistent", "token", "NewPassword");

        Assert.False(result, $"ResetPasswordAsync must return false when the user cannot be found by id; got {result}");
    }

    #endregion

    #region VerifyEmailAsync Tests

    [Fact]
    public async Task VerifyEmailAsync_WithValidToken_ShouldReturnTrue()
    {
        var userId = "user123";
        var token = "valid-email-token";
        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.ConfirmEmailAsync(user, token))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.VerifyEmailAsync(userId, token);

        Assert.True(result, $"VerifyEmailAsync must return true when Identity ConfirmEmailAsync succeeds for userId={userId}; got {result}");
    }

    [Fact]
    public async Task VerifyEmailAsync_WithInvalidToken_ShouldReturnFalse()
    {
        var userId = "user123";
        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        var identityError = new IdentityError { Code = "InvalidToken", Description = "Invalid token" };
        _mockIdentityUserManager.Setup(x => x.ConfirmEmailAsync(user, It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Failed(identityError));

        var result = await _sut.VerifyEmailAsync(userId, "invalid-token");

        Assert.False(result, $"VerifyEmailAsync must return false when Identity reports InvalidToken; got {result}");
    }

    #endregion

    #region ResendEmailVerificationAsync Tests

    [Fact]
    public async Task ResendEmailVerificationAsync_WithUnverifiedUser_ShouldSendEmail()
    {
        var email = "unverified@example.com";
        var user = new ApplicationUser { Email = email, EmailConfirmed = false };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.GenerateEmailConfirmationTokenAsync(user))
            .ReturnsAsync("confirmation-token");

        _mockEmailService.Setup(x => x.SendEmailVerificationAsync(email, "confirmation-token", It.IsAny<string>()))
            .ReturnsAsync(true);

        await _sut.ResendEmailVerificationAsync(email);

        _mockEmailService.Verify(x => x.SendEmailVerificationAsync(email, "confirmation-token", It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task ResendEmailVerificationAsync_WithAlreadyVerifiedUser_ShouldNotSendEmail()
    {
        var email = "verified@example.com";
        var user = new ApplicationUser { Email = email, EmailConfirmed = true };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ReturnsAsync(user);

        await _sut.ResendEmailVerificationAsync(email);

        _mockEmailService.Verify(x => x.SendEmailVerificationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);
    }

    #endregion

    #region EnableTwoFactorAuthAsync Tests

    [Fact]
    public async Task EnableTwoFactorAuthAsync_WithExistingUser_ShouldReturnTrue()
    {
        var userId = "user123";
        var user = new ApplicationUser { Id = userId };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.SetTwoFactorEnabledAsync(user, true))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.EnableTwoFactorAuthAsync(userId);

        Assert.True(result, $"EnableTwoFactorAuthAsync must return true when SetTwoFactorEnabledAsync succeeds for userId={userId}; got {result}");
    }

    [Fact]
    public async Task EnableTwoFactorAuthAsync_WithNonExistentUser_ShouldReturnFalse()
    {
        _mockIdentityUserManager.Setup(x => x.FindByIdAsync("nonexistent"))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.EnableTwoFactorAuthAsync("nonexistent");

        Assert.False(result, $"EnableTwoFactorAuthAsync must return false when the user cannot be found by id; got {result}");
    }

    #endregion

    #region Additional Edge Case Tests

    [Fact]
    public async Task LoginAsync_WhenUserFoundButNullAfterSignIn_ShouldReturnInvalidCredentials()
    {
        var request = new UserLoginRequest
        {
            Email = "test@example.com",
            Password = "Password123!",
            RememberMe = false
        };

        _mockSignInManager.Setup(x => x.PasswordSignInAsync(
            request.Email, request.Password, request.RememberMe, false))
            .ReturnsAsync(SignInResult.Success);

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.LoginAsync(request);

        Assert.False(result.Success, $"LoginAsync must report Success=false when FindByEmailAsync returns null after a Success sign-in (defensive null guard); got Success={result.Success}, ErrorCode={result.ErrorCode}");
        Assert.Equal("INVALID_CREDENTIALS", result.ErrorCode);
    }

    [Fact]
    public async Task RegisterAsync_WhenExceptionOccurs_ShouldReturnRegistrationError()
    {
        var request = new UserRegistrationRequest
        {
            Email = "newuser@example.com",
            Password = "SecurePassword123!"
        };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.RegisterAsync(request);

        Assert.False(result.Success, $"RegisterAsync must surface unexpected exceptions as Success=false (not propagate); got Success={result.Success}, ErrorCode={result.ErrorCode}");
        Assert.Equal("REGISTRATION_ERROR", result.ErrorCode);
    }

    [Fact]
    public async Task RegisterAsync_WhenWelcomeNotificationFails_ShouldStillSucceed()
    {
        var request = new UserRegistrationRequest
        {
            Email = "newuser@example.com",
            Password = "SecurePassword123!",
            FirstName = "New",
            LastName = "User"
        };

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync((ApplicationUser?)null);

        _mockIdentityUserManager.Setup(x => x.CreateAsync(It.IsAny<ApplicationUser>(), request.Password))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.AddToRoleAsync(It.IsAny<ApplicationUser>(), "User"))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<string> { "User" });

        _mockNotificationService.Setup(x => x.SendWelcomeEmailAsync(
            It.IsAny<string>(), It.IsAny<string>()))
            .ThrowsAsync(new Exception("Notification service unavailable"));

        var result = await _sut.RegisterAsync(request);

        Assert.True(result.Success, $"RegisterAsync must succeed even if the welcome email path throws (notification failure must not fail registration); got Success={result.Success}, ErrorCode={result.ErrorCode}, Message={result.Message}");
        Assert.Equal("Registration successful", result.Message);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenExceptionOccurs_ShouldRethrowException()
    {
        var userId = "user123";
        var request = new PasswordChangeRequest
        {
            CurrentPassword = "OldPassword123!",
            NewPassword = "NewPassword456!"
        };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ThrowsAsync(new Exception("Database error"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.ChangePasswordAsync(userId, request));
    }

    [Fact]
    public async Task GetUserProfileAsync_ShouldReturnCorrectRoles()
    {
        var userId = "user123_roles";
        var user = new ApplicationUser
        {
            Id = userId,
            Email = "admin@example.com"
            // Note: FirstName/LastName now in User entity
        };

        // Create User entity in database
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "admin@example.com",
            FirstName = "Admin",
            LastName = "User",
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "Admin", "User" });

        var result = await _sut.GetUserProfileAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(2, result.Roles.Count);
        Assert.Contains("Admin", result.Roles);
        Assert.Contains("User", result.Roles);
    }

    [Fact]
    public async Task UpdateUserProfileAsync_WhenProfileNotFound_ShouldThrowArgumentException()
    {
        var userId = "user123_notfound";
        var user = new ApplicationUser { Id = userId };
        var userDto = new UserDto { FirstName = "Test" };

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        // Note: No User entity created - should throw ArgumentException

        await Assert.ThrowsAsync<ArgumentException>(
            () => _sut.UpdateUserProfileAsync(userId, userDto));
    }

    [Fact]
    public async Task UpdateUserProfileAsync_WithNonImageAvatar_ShouldNotUploadImage()
    {
        var userId = "user123_nonimage";
        var user = new ApplicationUser { Id = userId };
        var userDto = new UserDto
        {
            FirstName = "Test",
            LastName = "User",
            Avatar = "https://example.com/existing-avatar.jpg" // URL, not a data URI
        };

        // Create User entity in database
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "test@example.com",
            FirstName = "Old",
            LastName = "User",
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        await _sut.UpdateUserProfileAsync(userId, userDto);

        _mockImageStorageService.Verify(
            x => x.UploadImageAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task SendPasswordResetEmailAsync_WhenExceptionOccurs_ShouldRethrowException()
    {
        var email = "test@example.com";

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ThrowsAsync(new Exception("Database error"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.SendPasswordResetEmailAsync(email));
    }

    [Fact]
    public async Task ResetPasswordAsync_WhenExceptionOccurs_ShouldReturnFalse()
    {
        var userId = "user123";

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ResetPasswordAsync(userId, "token", "NewPassword");

        Assert.False(result, $"ResetPasswordAsync must swallow unexpected exceptions and return false; got {result}");
    }

    [Fact]
    public async Task VerifyEmailAsync_WithNonExistentUser_ShouldReturnFalse()
    {
        var userId = "nonexistent";

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync((ApplicationUser?)null);

        var result = await _sut.VerifyEmailAsync(userId, "token");

        Assert.False(result, $"VerifyEmailAsync must return false when the user cannot be found by id; got {result}");
    }

    [Fact]
    public async Task VerifyEmailAsync_WhenExceptionOccurs_ShouldReturnFalse()
    {
        var userId = "user123";

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.VerifyEmailAsync(userId, "token");

        Assert.False(result, $"VerifyEmailAsync must swallow unexpected exceptions and return false; got {result}");
    }

    [Fact]
    public async Task ResendEmailVerificationAsync_WithNonExistentUser_ShouldNotSendEmail()
    {
        var email = "nonexistent@example.com";

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ReturnsAsync((ApplicationUser?)null);

        await _sut.ResendEmailVerificationAsync(email);

        _mockEmailService.Verify(
            x => x.SendEmailVerificationAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()),
            Times.Never);
    }

    [Fact]
    public async Task ResendEmailVerificationAsync_WhenExceptionOccurs_ShouldRethrowException()
    {
        var email = "test@example.com";

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email))
            .ThrowsAsync(new Exception("Database error"));

        await Assert.ThrowsAsync<Exception>(
            () => _sut.ResendEmailVerificationAsync(email));
    }

    [Fact]
    public async Task EnableTwoFactorAuthAsync_WhenExceptionOccurs_ShouldReturnFalse()
    {
        var userId = "user123";

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.EnableTwoFactorAuthAsync(userId);

        Assert.False(result, $"EnableTwoFactorAuthAsync must swallow unexpected exceptions and return false; got {result}");
    }

    [Fact]
    public async Task GetUserProfileAsync_ShouldMapProfileImageUrlToAvatar()
    {
        var userId = "user123_avatar";
        var profileImageUrl = "https://storage/avatars/user123.jpg";
        var user = new ApplicationUser
        {
            Id = userId,
            Email = "test@example.com"
            // Note: FirstName/LastName/ProfileImageUrl now in User entity
        };

        // Create User entity with profile data
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = "test@example.com",
            FirstName = "Test",
            LastName = "User",
            ProfileImageUrl = profileImageUrl,
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(userId))
            .ReturnsAsync(user);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "User" });

        var result = await _sut.GetUserProfileAsync(userId);

        Assert.NotNull(result);
        Assert.Equal(profileImageUrl, result.Avatar);
    }

    [Fact]
    public async Task LoginAsync_ShouldReturnUserDtoWithCorrectData()
    {
        // Arrange
        var userId = "user123_login";
        var request = new UserLoginRequest
        {
            Email = "test@example.com",
            Password = "Password123!"
        };

        var user = new ApplicationUser
        {
            Id = userId,
            Email = request.Email,
            UserName = request.Email,
            // Note: Profile data now in User entity
            LastLoginDate = DateTime.UtcNow.AddDays(-1)
        };

        // Create User entity with profile data
        var userEntity = new SailNexus.Models.User
        {
            AspNetUserId = userId,
            Email = request.Email,
            FirstName = "Test",
            LastName = "User",
            ProfileImageUrl = "https://storage/avatar.jpg",
            CreatedDate = DateTime.UtcNow.AddMonths(-1),
            IsActive = true
        };
        _context.Users.Add(userEntity);
        await _context.SaveChangesAsync();

        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(request.Email))
            .ReturnsAsync(user);

        _mockSignInManager.Setup(x => x.PasswordSignInAsync(
            user, request.Password, It.IsAny<bool>(), It.IsAny<bool>()))
            .ReturnsAsync(SignInResult.Success);

        _mockIdentityUserManager.Setup(x => x.UpdateAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Success);

        _mockIdentityUserManager.Setup(x => x.GetRolesAsync(user))
            .ReturnsAsync(new List<string> { "User", "Premium" });

        // Act
        var result = await _sut.LoginAsync(request);

        // Assert
        Assert.True(result.Success, $"LoginAsync must report Success=true on a valid sign-in before checking the returned UserDto; got Success={result.Success}, ErrorCode={result.ErrorCode}");
        Assert.NotNull(result.User);
        Assert.Equal(userId, result.User.Id);
        Assert.Equal("test@example.com", result.User.Email);
        Assert.Equal("Test", result.User.FirstName);
        Assert.Equal("User", result.User.LastName);
        Assert.Equal(2, result.User.Roles.Count);
        Assert.NotNull(result.User.Token);
    }

    #endregion

    #region Helper Methods

    private static Mock<IConfiguration> CreateMockConfiguration()
    {
        var mockConfig = new Mock<IConfiguration>();
        mockConfig.Setup(x => x["Jwt:Key"]).Returns("ThisIsASecretKeyForTestingPurposesThatIsLongEnough");
        mockConfig.Setup(x => x["Jwt:Issuer"]).Returns("SailNexus");
        mockConfig.Setup(x => x["Jwt:Audience"]).Returns("SailNexusUsers");
        mockConfig.Setup(x => x["Jwt:ExpiryMinutes"]).Returns("1440");
        mockConfig.Setup(x => x["Jwt:RefreshTokenExpiryDays"]).Returns("7");
        mockConfig.Setup(x => x.GetSection(It.IsAny<string>()))
            .Returns(new Mock<IConfigurationSection>().Object);
        return mockConfig;
    }

    #endregion
}
