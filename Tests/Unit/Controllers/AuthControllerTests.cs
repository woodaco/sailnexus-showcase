using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Users;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Users;
using SailNexus.Infrastructure;
using SailNexus.Managers.Abstract;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Services.Audit;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

public class AuthControllerTests : TestBase
{
    private readonly Mock<IUserManager> _mockUserManager;
    private readonly Mock<IAdminAuditWriter> _mockAdminAuditWriter;
    private readonly Mock<ILogger<AuthController>> _mockLogger;
    private readonly Mock<ISecurityGeographyService> _mockSecurityGeographyService;
    private readonly Mock<IMfaService> _mockMfaService;
    private readonly Mock<IJwtTokenService> _mockJwtTokenService;
    private readonly Mock<UserManager<ApplicationUser>> _mockIdentityUserManager;
    private readonly Mock<ITrustedDeviceService> _mockTrustedDeviceService;
    private readonly Mock<IAuthSessionTrackingService> _mockSessionTracking;
    private readonly AuthController _sut;

    public AuthControllerTests()
    {
        _mockUserManager = new Mock<IUserManager>();
        _mockAdminAuditWriter = new Mock<IAdminAuditWriter>();
        _mockLogger = CreateMockLogger<AuthController>();
        _mockSecurityGeographyService = new Mock<ISecurityGeographyService>();
        _mockMfaService = new Mock<IMfaService>();
        _mockJwtTokenService = new Mock<IJwtTokenService>();
        _mockIdentityUserManager = MockHelpers.CreateMockUserManager();
        _mockTrustedDeviceService = new Mock<ITrustedDeviceService>();
        _mockSessionTracking = new Mock<IAuthSessionTrackingService>();

        _sut = new AuthController(
            _mockUserManager.Object,
            _mockAdminAuditWriter.Object,
            _mockLogger.Object,
            new CsrfProtectionOptions(),
            _mockSecurityGeographyService.Object,
            DbContext,
            _mockIdentityUserManager.Object,
            _mockSessionTracking.Object,
            new Mock<IRefreshTokenStore>().Object,
            new Mock<IJwtRevocationStore>().Object,
            new Mock<IAuthTokenIssuer>().Object,
            // S14: the real shared policy over the mocked MFA / trusted-device /
            // JWT services, so these tests exercise the production decision.
            new SignInPolicy(
                _mockMfaService.Object,
                _mockTrustedDeviceService.Object,
                _mockJwtTokenService.Object,
                MockHelpers.CreateAccountAccessPolicy(IdentityContext, _mockSessionTracking.Object),
                Microsoft.Extensions.Logging.Abstractions.NullLogger<SignInPolicy>.Instance),
            MockHelpers.CreateAccountAccessPolicy(IdentityContext, _mockSessionTracking.Object));

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
            .ReturnsAsync((string id) => new ApplicationUser { Id = id, Email = "test@example.com", IsActive = true });
        _mockJwtTokenService.Setup(x => x.GenerateMfaTokenAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync("mfa-pending-token");

        _sut.ControllerContext = MockHelpers.CreateControllerContext();
    }

    #region S20 dev-session (FIND-080)

    [Theory]
    [InlineData(false, false, "ACCOUNT_DISABLED")]
    [InlineData(true, true, "ACCOUNT_DISABLED")]
    [InlineData(true, false, "ACCOUNT_LOCKED")]
    public async Task MintDevSession_AccountThatMayNotSignIn_Is403_AndNoSessionIsMinted_S20(bool isActive, bool isDeleted, string expectedCode)
    {
        // S20: dev-session is a sign-in like any other. It used to mint a session for
        // any allow-listed account, deactivated or not.
        const string email = "walker-free@test.local";
        var user = new ApplicationUser
        {
            Id = "dev-user",
            Email = email,
            UserName = email,
            EmailConfirmed = true,
            IsActive = isActive,
            IsDeleted = isDeleted,
            LockoutEnabled = true,
            LockoutEnd = isActive && !isDeleted ? DateTimeOffset.UtcNow.AddMinutes(10) : null,
        };
        _mockIdentityUserManager.Setup(x => x.FindByEmailAsync(email)).ReturnsAsync(user);

        var env = new Mock<Microsoft.AspNetCore.Hosting.IWebHostEnvironment>();
        env.SetupGet(e => e.EnvironmentName).Returns("Development");
        var config = new Microsoft.Extensions.Configuration.ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Autonomy:QaTestUsers:0"] = email })
            .Build();
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton(services, env.Object);
        Microsoft.Extensions.DependencyInjection.ServiceCollectionServiceExtensions.AddSingleton<Microsoft.Extensions.Configuration.IConfiguration>(services, config);
        var context = MockHelpers.CreateControllerContext();
        context.HttpContext.RequestServices = Microsoft.Extensions.DependencyInjection.ServiceCollectionContainerBuilderExtensions.BuildServiceProvider(services);
        context.HttpContext.Connection.RemoteIpAddress = System.Net.IPAddress.Loopback;
        _sut.ControllerContext = context;

        var result = await _sut.MintDevSession(new TestTokenRequest { Email = email });

        var objectResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status403Forbidden, objectResult.StatusCode);
        var body = Assert.IsType<ApiResponse<TokenRefreshResponse>>(objectResult.Value);
        Assert.False(body.Success);
        Assert.Equal(expectedCode, body.Error?.Code);
    }

    #endregion

    #region Login Tests

    [Fact]
    public async Task Login_WithNullRequest_ShouldReturnFailResponse()
    {
        var result = await _sut.Login(null!);

        var badResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(badResult.Value);
        Assert.False(response.Success, "null login request must short-circuit to failure response, not be treated as a credential attempt");
        Assert.Equal("INVALID_REQUEST", response.Error?.Code);
    }

    [Fact]
    public async Task Login_WithEmptyEmail_ShouldReturnFailResponse()
    {
        var request = new UserLoginRequest { Email = "", Password = "password123" };

        var result = await _sut.Login(request);

        var badResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(badResult.Value);
        Assert.False(response.Success, "empty email must fail validation before reaching the user-manager (no DB hit on blank input)");
        Assert.Equal("INVALID_REQUEST", response.Error?.Code);
    }

    [Fact]
    public async Task Login_WithEmptyPassword_ShouldReturnFailResponse()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "" };

        var result = await _sut.Login(request);

        var badResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(badResult.Value);
        Assert.False(response.Success, "empty password must fail validation before reaching the user-manager (avoid bcrypt against empty input)");
        Assert.Equal("INVALID_REQUEST", response.Error?.Code);
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnSuccessWithTokens()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "password123" };
        var loginResponse = new LoginResponse
        {
            Success = true,
            Token = "jwt-token",
            RefreshToken = "refresh-token",
            User = new UserDto { Id = "1", Email = "test@example.com" },
            Message = "Login successful"
        };

        _mockUserManager.Setup(x => x.LoginAsync(request)).ReturnsAsync(loginResponse);
        _mockMfaService.Setup(x => x.IsMfaEnabledAsync(It.IsAny<string>())).ReturnsAsync(false);
        SetupSecurityMonitoringForSuccessfulLogin();

        var result = await _sut.Login(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.True(response.Success, $"Login should succeed for valid credentials; message='{response.Message}'");
        Assert.Equal("jwt-token", response.Data?.Token);
        Assert.Equal("refresh-token", response.Data?.RefreshToken);
    }

    [Fact]
    public async Task Login_WithMfaEnabled_ShouldReturnRequiresMfa()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "password123" };
        var loginResponse = new LoginResponse
        {
            Success = true,
            Token = "mfa-token",
            User = new UserDto { Id = "1", Email = "test@example.com" },
            Message = "Login successful"
        };

        _mockUserManager.Setup(x => x.LoginAsync(request)).ReturnsAsync(loginResponse);
        _mockMfaService.Setup(x => x.IsMfaEnabledAsync(It.IsAny<string>())).ReturnsAsync(true);
        SetupSecurityMonitoringForSuccessfulLogin();

        var result = await _sut.Login(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.True(response.Success, "Login response should be successful even when MFA is required");
        Assert.True(response.Data?.RequiresMfa, "RequiresMfa flag must be set when user has MFA enabled");
        Assert.Null(response.Data?.Token);
    }

    [Fact]
    public async Task Login_WithInvalidCredentials_ShouldReturnFailResponse()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "wrongpassword" };
        var loginResponse = new LoginResponse
        {
            Success = false,
            Message = "Invalid credentials",
            ErrorCode = "INVALID_CREDENTIALS"
        };

        _mockUserManager.Setup(x => x.LoginAsync(request)).ReturnsAsync(loginResponse);
        SetupSecurityMonitoringForFailedLogin();

        var result = await _sut.Login(request);

        // Assert - Login now returns proper HTTP status codes (401 for invalid
        // credentials) so the audit middleware can distinguish failures.
        var statusResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status401Unauthorized, statusResult.StatusCode);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(statusResult.Value);
        Assert.False(response.Success, "wrong-password login must produce a failure response (never silently succeed)");
        Assert.Equal("INVALID_CREDENTIALS", response.Error?.Code);
    }

    [Fact]
    public async Task Login_WhenExceptionThrown_ShouldReturnErrorResponse()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "password123" };
        _mockUserManager.Setup(x => x.LoginAsync(request)).ThrowsAsync(new Exception("Database error"));

        var result = await _sut.Login(request);

        var statusResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(500, statusResult.StatusCode);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(statusResult.Value);
        Assert.False(response.Success, "unhandled exception during login must surface as a failure response, not a silent success");
        Assert.Equal("LOGIN_ERROR", response.Error?.Code);
    }

    [Fact]
    public async Task Login_WithHighRiskAnomalyScore_ShouldStillReturnSuccessButLogWarning()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "password123" };
        var loginResponse = new LoginResponse
        {
            Success = true,
            Token = "jwt-token",
            RefreshToken = "refresh-token",
            User = new UserDto { Id = "1", Email = "test@example.com" },
            Message = "Login successful"
        };

        _mockUserManager.Setup(x => x.LoginAsync(request)).ReturnsAsync(loginResponse);
        _mockMfaService.Setup(x => x.IsMfaEnabledAsync(It.IsAny<string>())).ReturnsAsync(false);

        // Setup high-risk anomaly
        var loginLocation = CreateLoginLocation("1", "192.168.10.1");
        loginLocation.IsFlaggedAsAnomaly = true;
        loginLocation.AnomalyScore = 85;
        loginLocation.AnomalyReason = "Unusual location";

        _mockSecurityGeographyService.Setup(x => x.RecordLoginLocationAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(loginLocation);

        var result = await _sut.Login(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.True(response.Success, "Login should still succeed even when an anomaly is flagged (high-risk anomaly is reported but not blocking)");
    }

    [Fact]
    public async Task Login_WhenSecurityMonitoringFails_ShouldStillReturnSuccess()
    {
        var request = new UserLoginRequest { Email = "test@example.com", Password = "password123" };
        var loginResponse = new LoginResponse
        {
            Success = true,
            Token = "jwt-token",
            RefreshToken = "refresh-token",
            User = new UserDto { Id = "1", Email = "test@example.com" },
            Message = "Login successful"
        };

        _mockUserManager.Setup(x => x.LoginAsync(request)).ReturnsAsync(loginResponse);
        _mockMfaService.Setup(x => x.IsMfaEnabledAsync(It.IsAny<string>())).ReturnsAsync(false);

        // Security monitoring throws exception
        _mockSecurityGeographyService.Setup(x => x.RecordLoginLocationAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ThrowsAsync(new Exception("Geo service unavailable"));

        var result = await _sut.Login(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.True(response.Success, "security-monitoring failures must be swallowed — they cannot regress an otherwise-successful login");
    }

    #endregion

    #region Register Tests

    [Fact]
    public async Task Register_WithValidRequest_ShouldReturnSuccessResponse()
    {
        var request = new UserRegistrationRequest
        {
            Email = "newuser@example.com",
            Password = "SecurePass123!",
            FirstName = "Test",
            LastName = "User"
        };
        var registerResponse = new RegisterResponse
        {
            Success = true,
            User = new UserDto { Id = "1", Email = "newuser@example.com" },
            Message = "Registration successful"
        };

        _mockUserManager.Setup(x => x.RegisterAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(registerResponse);

        var result = await _sut.Register(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.True(response.Success, "valid registration request should produce a successful ApiResponse");
        Assert.NotNull(response.Data); // Successful registration must echo back the new user DTO
        Assert.Equal("newuser@example.com", response.Data.Email);
    }

    [Fact]
    public async Task Register_WithDuplicateEmail_ShouldReturnFailResponse()
    {
        var request = new UserRegistrationRequest { Email = "existing@example.com", Password = "Pass123!" };
        var registerResponse = new RegisterResponse
        {
            Success = false,
            Message = "Email already exists",
            ErrorCode = "EMAIL_EXISTS"
        };

        _mockUserManager.Setup(x => x.RegisterAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(registerResponse);

        var result = await _sut.Register(request);

        // W2-9: conflict failures are 409, not 200+success=false.
        var objResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status409Conflict, objResult.StatusCode);
        var response = Assert.IsType<ApiResponse<UserDto>>(objResult.Value);
        Assert.False(response.Success, "duplicate-email registration must fail (uniqueness is a hard invariant)");
        Assert.Equal("EMAIL_EXISTS", response.Error?.Code);
    }

    [Fact]
    public async Task Register_WithValidationErrors_ShouldReturnFailResponseWithErrors()
    {
        var request = new UserRegistrationRequest { Email = "test@example.com", Password = "weak" };
        var registerResponse = new RegisterResponse
        {
            Success = false,
            Message = "Validation failed",
            ErrorCode = "VALIDATION_ERROR",
            Errors = new List<string> { "Password too short", "Password must contain special character" }
        };

        _mockUserManager.Setup(x => x.RegisterAsync(request, It.IsAny<CancellationToken>())).ReturnsAsync(registerResponse);

        var result = await _sut.Register(request);

        // W2-9: validation failures are 400, not 200+success=false.
        var objResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status400BadRequest, objResult.StatusCode);
        var response = Assert.IsType<ApiResponse<UserDto>>(objResult.Value);
        Assert.False(response.Success, "weak/invalid passwords must fail registration with VALIDATION_ERROR");
        Assert.Equal("VALIDATION_ERROR", response.Error?.Code);
    }

    [Fact]
    public async Task Register_WhenExceptionThrown_ShouldReturnErrorResponse()
    {
        var request = new UserRegistrationRequest { Email = "test@example.com", Password = "Pass123!" };
        _mockUserManager.Setup(x => x.RegisterAsync(request, It.IsAny<CancellationToken>())).ThrowsAsync(new Exception("Registration error"));

        var result = await _sut.Register(request);

        // W2-9: unhandled errors surface as 500 with a structured body.
        var objResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, objResult.StatusCode);
        var response = Assert.IsType<ApiResponse<UserDto>>(objResult.Value);
        Assert.False(response.Success, "registration exceptions must produce a structured failure response, not bubble out raw");
        Assert.Equal("REGISTRATION_ERROR", response.Error?.Code);
    }

    #endregion

    #region Logout Tests

    [Fact]
    public async Task Logout_ShouldReturnSuccessResponse()
    {
        var result = await _sut.Logout();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "logout must always succeed once the controller is reached (token revoke is best-effort)");
        Assert.Equal("Logged out successfully", response.Message);
    }

    [Fact]
    public async Task Logout_EndsOnlyTheCallersSession_NeverEveryDevice_FIND098()
    {
        // S18 / FIND-098: logout ends the session named by the token's sid and
        // nothing else. The old path revoked every refresh token of the user and
        // set a per-user cutoff, signing out every device.
        var sid = Guid.NewGuid();
        var context = MockHelpers.CreateControllerContext();
        ((ClaimsIdentity)context.HttpContext.User.Identity!).AddClaim(new Claim(SessionClaims.SessionId, sid.ToString()));
        _sut.ControllerContext = context;

        var result = await _sut.Logout();

        Assert.IsType<OkObjectResult>(result.Result);
        _mockSessionTracking.Verify(t => t.EndSessionAsync("1", sid, "logout", It.IsAny<CancellationToken>()), Times.Once);
        _mockSessionTracking.Verify(t => t.RevokeAllSessionsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never,
            "logout must not take the user-wide revoke path");
    }

    [Fact]
    public async Task Logout_SessionlessToken_RevokesNothingUserWide_FIND098()
    {
        // A token minted before S18 carries no sid: no session can be named, and
        // the user's other devices must not be signed out in its place.
        var result = await _sut.Logout();

        Assert.IsType<OkObjectResult>(result.Result);
        _mockSessionTracking.Verify(t => t.EndSessionAsync(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        _mockSessionTracking.Verify(t => t.RevokeAllSessionsAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region GetCurrentUser Tests

    [Fact]
    public async Task GetCurrentUser_WhenAuthenticated_ShouldReturnUserData()
    {
        var userDto = new UserDto { Id = "1", Email = "test@example.com", FirstName = "Test" };
        _mockUserManager.Setup(x => x.GetUserProfileAsync("1")).ReturnsAsync(userDto);

        var result = await _sut.GetCurrentUser();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.True(response.Success, "authenticated GetCurrentUser must echo back the profile DTO");
        Assert.Equal("test@example.com", response.Data?.Email);
    }

    [Fact]
    public async Task GetCurrentUser_WhenNotAuthenticated_ShouldReturnUnauthorized()
    {
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();

        var result = await _sut.GetCurrentUser();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.False(response.Success, "GetCurrentUser without an authenticated principal must produce UNAUTHORIZED, never a profile");
        Assert.Equal("UNAUTHORIZED", response.Error?.Code);
    }

    [Fact]
    public async Task GetCurrentUser_WhenExceptionThrown_ShouldReturnErrorResponse()
    {
        _mockUserManager.Setup(x => x.GetUserProfileAsync(It.IsAny<string>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.GetCurrentUser();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.False(response.Success, "exception in user-manager must surface as GET_USER_ERROR, not 500/raw exception");
        Assert.Equal("GET_USER_ERROR", response.Error?.Code);
    }

    #endregion

    #region UpdateProfile Tests

    [Fact]
    public async Task UpdateProfile_WithValidRequest_ShouldReturnUpdatedUser()
    {
        var request = new UpdateProfileRequest { FirstName = "Updated", LastName = "User", Email = "test@example.com" };
        var updatedUser = new UserDto { Id = "1", Email = "test@example.com", FirstName = "Updated", LastName = "User" };

        _mockUserManager.Setup(x => x.UpdateUserProfileAsync(It.IsAny<string>(), It.IsAny<UserDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockUserManager.Setup(x => x.GetUserProfileAsync(It.IsAny<string>())).ReturnsAsync(updatedUser);

        var result = await _sut.UpdateProfile(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.True(response.Success, "valid profile-update request should succeed and echo back the updated user");
        Assert.Equal("Updated", response.Data?.FirstName);
    }

    [Fact]
    public async Task UpdateProfile_WhenNotAuthenticated_ShouldReturnUnauthorized()
    {
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();
        var request = new UpdateProfileRequest { FirstName = "Test" };

        var result = await _sut.UpdateProfile(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.False(response.Success, "UpdateProfile without an authenticated principal must reject with UNAUTHORIZED");
        Assert.Equal("UNAUTHORIZED", response.Error?.Code);
    }

    [Fact]
    public async Task UpdateProfile_WhenExceptionThrown_ShouldReturnErrorResponse()
    {
        var request = new UpdateProfileRequest { FirstName = "Updated" };
        _mockUserManager.Setup(x => x.UpdateUserProfileAsync(It.IsAny<string>(), It.IsAny<UserDto>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new Exception("Update failed"));

        var result = await _sut.UpdateProfile(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.False(response.Success, "user-manager exception must surface as UPDATE_ERROR, not bubble out unhandled");
        Assert.Equal("UPDATE_ERROR", response.Error?.Code);
    }

    [Fact]
    public async Task UpdateProfile_WithNullValues_ShouldHandleGracefully()
    {
        var request = new UpdateProfileRequest { FirstName = null, LastName = null, Email = null };
        var updatedUser = new UserDto { Id = "1", Email = "test@example.com", FirstName = "", LastName = "" };

        _mockUserManager.Setup(x => x.UpdateUserProfileAsync(It.IsAny<string>(), It.IsAny<UserDto>(), It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        _mockUserManager.Setup(x => x.GetUserProfileAsync(It.IsAny<string>())).ReturnsAsync(updatedUser);

        var result = await _sut.UpdateProfile(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<UserDto>>(okResult.Value);
        Assert.True(response.Success, "null fields in UpdateProfileRequest should be tolerated (treated as no-change), not error");
    }

    #endregion

    #region ChangePassword Tests

    [Fact]
    public async Task ChangePassword_WithValidRequest_ShouldReturnOk()
    {
        var request = new PasswordChangeRequest
        {
            CurrentPassword = "OldPass123!",
            NewPassword = "NewPass123!"
        };
        _mockUserManager.Setup(x => x.ChangePasswordAsync(It.IsAny<string>(), request, It.IsAny<TimeSpan?>(), It.IsAny<string?>()))
            .ReturnsAsync(new SessionTokensDto { Token = "new-access", RefreshToken = "new-refresh" });

        var result = await _sut.ChangePassword(request);

        // S19 / FIND-078: the caller's replacement session is the response body.
        var okResult = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ApiResponse<SessionTokensDto>>(okResult.Value);
        Assert.True(response.Success);
        Assert.Equal("new-access", response.Data!.Token);
        Assert.Equal("new-refresh", response.Data.RefreshToken);
    }

    [Fact]
    public async Task ChangePassword_WhenNotAuthenticated_ShouldReturnUnauthorized()
    {
        _sut.ControllerContext = MockHelpers.CreateUnauthenticatedControllerContext();
        var request = new PasswordChangeRequest { CurrentPassword = "old", NewPassword = "new" };

        var result = await _sut.ChangePassword(request);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrentPassword_ShouldReturnUnauthorized()
    {
        var request = new PasswordChangeRequest { CurrentPassword = "wrong", NewPassword = "new" };
        _mockUserManager.Setup(x => x.ChangePasswordAsync(It.IsAny<string>(), request, It.IsAny<TimeSpan?>(), It.IsAny<string?>()))
            .ThrowsAsync(new ArgumentException("Invalid current password"));

        var result = await _sut.ChangePassword(request);

        Assert.IsType<UnauthorizedResult>(result);
    }

    [Fact]
    public async Task ChangePassword_WithInvalidNewPassword_ShouldReturnBadRequest()
    {
        var request = new PasswordChangeRequest { CurrentPassword = "current", NewPassword = "weak" };
        _mockUserManager.Setup(x => x.ChangePasswordAsync(It.IsAny<string>(), request, It.IsAny<TimeSpan?>(), It.IsAny<string?>()))
            .ThrowsAsync(new InvalidOperationException("Password does not meet requirements"));

        var result = await _sut.ChangePassword(request);

        var badRequestResult = Assert.IsType<BadRequestObjectResult>(result);
    }

    [Fact]
    public async Task ChangePassword_WhenExceptionThrown_ShouldReturnInternalServerError()
    {
        var request = new PasswordChangeRequest { CurrentPassword = "current", NewPassword = "NewPass123!" };
        _mockUserManager.Setup(x => x.ChangePasswordAsync(It.IsAny<string>(), request, It.IsAny<TimeSpan?>(), It.IsAny<string?>()))
            .ThrowsAsync(new Exception("Database error"));

        var result = await _sut.ChangePassword(request);

        var statusCodeResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(500, statusCodeResult.StatusCode);
    }

    #endregion

    #region RefreshToken Tests

    [Fact]
    public async Task RefreshToken_WithNullRequest_ShouldReturnFailResponse()
    {
        var result = await _sut.RefreshToken(null!);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.False(response.Success, "null refresh-token request must short-circuit before touching the user-manager");
        Assert.Equal("INVALID_REQUEST", response.Error?.Code);
    }

    [Fact]
    public async Task RefreshToken_WithEmptyToken_ShouldReturnFailResponse()
    {
        var request = new RefreshTokenRequest { RefreshToken = "" };

        var result = await _sut.RefreshToken(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.False(response.Success, "empty refresh-token string must fail validation before reaching the user-manager");
        Assert.Equal("INVALID_REQUEST", response.Error?.Code);
    }

    [Fact]
    public async Task RefreshToken_WithValidToken_ShouldReturnNewTokens()
    {
        var request = new RefreshTokenRequest { RefreshToken = "valid-refresh-token" };
        var refreshResponse = new TokenRefreshResponse
        {
            Success = true,
            Token = "new-jwt-token",
            RefreshToken = "new-refresh-token",
            Message = "Token refreshed"
        };

        _mockUserManager.Setup(x => x.RefreshTokenAsync(request)).ReturnsAsync(refreshResponse);

        var result = await _sut.RefreshToken(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.True(response.Success, "valid refresh-token must yield new JWT + new refresh token");
        Assert.Equal("new-jwt-token", response.Data?.Token);
    }

    [Fact]
    public async Task RefreshToken_WithExpiredToken_ShouldReturnFailResponse()
    {
        var request = new RefreshTokenRequest { RefreshToken = "expired-token" };
        var refreshResponse = new TokenRefreshResponse
        {
            Success = false,
            Message = "Token expired",
            ErrorCode = "TOKEN_EXPIRED"
        };

        _mockUserManager.Setup(x => x.RefreshTokenAsync(request)).ReturnsAsync(refreshResponse);

        var result = await _sut.RefreshToken(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.False(response.Success, "expired refresh-token must produce TOKEN_EXPIRED, not a re-issued JWT");
        Assert.Equal("TOKEN_EXPIRED", response.Error?.Code);
    }

    [Fact]
    public async Task RefreshToken_WhenExceptionThrown_ShouldReturnErrorResponse()
    {
        var request = new RefreshTokenRequest { RefreshToken = "valid-token" };
        _mockUserManager.Setup(x => x.RefreshTokenAsync(request)).ThrowsAsync(new Exception("Token refresh error"));

        var result = await _sut.RefreshToken(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<TokenRefreshResponse>>(okResult.Value);
        Assert.False(response.Success, "exception during refresh must surface as REFRESH_ERROR, not raw 500");
        Assert.Equal("REFRESH_ERROR", response.Error?.Code);
    }

    #endregion

    #region ForgotPassword Tests

    [Fact]
    public async Task ForgotPassword_WithValidEmail_ShouldReturnSuccessResponse()
    {
        var request = new ForgotPasswordRequest { Email = "test@example.com" };
        _mockUserManager.Setup(x => x.SendPasswordResetEmailAsync(request.Email))
            .Returns(Task.CompletedTask);

        var result = await _sut.ForgotPassword(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ForgotPassword with valid email must succeed (reset email queued)");
    }

    [Fact]
    public async Task ForgotPassword_WithNonExistentEmail_ShouldStillReturnSuccess()
    {
        // Arrange - always return success to prevent email enumeration
        var request = new ForgotPasswordRequest { Email = "nonexistent@example.com" };
        _mockUserManager.Setup(x => x.SendPasswordResetEmailAsync(request.Email))
            .Returns(Task.CompletedTask);

        var result = await _sut.ForgotPassword(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ForgotPassword must always return Success to prevent email-enumeration attacks");
    }

    [Fact]
    public async Task ForgotPassword_WhenExceptionThrown_ShouldStillReturnSuccess()
    {
        // Arrange - always return success to prevent email enumeration even on error
        var request = new ForgotPasswordRequest { Email = "test@example.com" };
        _mockUserManager.Setup(x => x.SendPasswordResetEmailAsync(request.Email))
            .ThrowsAsync(new Exception("Email service error"));

        var result = await _sut.ForgotPassword(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ForgotPassword must swallow service exceptions and still return Success (anti-enumeration)");
    }

    #endregion

    #region ResetPassword Tests

    [Fact]
    public async Task ResetPassword_WithValidToken_ShouldReturnSuccess()
    {
        var request = new ResetPasswordRequest
        {
            UserId = "1",
            Token = "valid-token",
            NewPassword = "NewSecurePass123!"
        };
        _mockUserManager.Setup(x => x.ResetPasswordAsync(request.UserId, request.Token, request.NewPassword))
            .ReturnsAsync(true);

        var result = await _sut.ResetPassword(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ResetPassword with valid token+new-password must succeed");
    }

    [Fact]
    public async Task ResetPassword_WithInvalidToken_ShouldReturnFailResponse()
    {
        var request = new ResetPasswordRequest
        {
            UserId = "1",
            Token = "invalid-token",
            NewPassword = "NewSecurePass123!"
        };
        _mockUserManager.Setup(x => x.ResetPasswordAsync(request.UserId, request.Token, request.NewPassword))
            .ReturnsAsync(false);

        var result = await _sut.ResetPassword(request);

        // W2-9: a failed reset is 400, not 200+success=false.
        var badResult = Assert.IsType<BadRequestObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(badResult.Value);
        Assert.False(response.Success, "ResetPassword with invalid/forged token must fail with RESET_ERROR (no silent password change)");
        Assert.Equal("RESET_ERROR", response.Error?.Code);
    }

    [Fact]
    public async Task ResetPassword_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        var request = new ResetPasswordRequest
        {
            UserId = "1",
            Token = "valid-token",
            NewPassword = "NewSecurePass123!"
        };
        _mockUserManager.Setup(x => x.ResetPasswordAsync(request.UserId, request.Token, request.NewPassword))
            .ThrowsAsync(new Exception("Reset error"));

        var result = await _sut.ResetPassword(request);

        // W2-9: unhandled errors surface as 500 with a structured body.
        var objResult = Assert.IsType<ObjectResult>(result.Result);
        Assert.Equal(StatusCodes.Status500InternalServerError, objResult.StatusCode);
        var response = Assert.IsType<ApiResponse<object>>(objResult.Value);
        Assert.False(response.Success, "exception during ResetPassword must surface as RESET_ERROR, not bubble out unhandled");
        Assert.Equal("RESET_ERROR", response.Error?.Code);
    }

    #endregion

    #region VerifyEmail Tests

    [Fact]
    public async Task VerifyEmail_WithValidToken_ShouldReturnSuccess()
    {
        var request = new VerifyEmailRequest { UserId = "1", Token = "valid-token" };
        _mockUserManager.Setup(x => x.VerifyEmailAsync(request.UserId, request.Token))
            .ReturnsAsync(true);

        var result = await _sut.VerifyEmail(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "VerifyEmail with valid token must mark email confirmed");
    }

    [Fact]
    public async Task VerifyEmail_WithInvalidToken_ShouldReturnFailResponse()
    {
        var request = new VerifyEmailRequest { UserId = "1", Token = "invalid-token" };
        _mockUserManager.Setup(x => x.VerifyEmailAsync(request.UserId, request.Token))
            .ReturnsAsync(false);

        var result = await _sut.VerifyEmail(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.False(response.Success, "VerifyEmail with invalid token must fail with VERIFY_ERROR (no silent confirmation)");
        Assert.Equal("VERIFY_ERROR", response.Error?.Code);
    }

    [Fact]
    public async Task VerifyEmail_WhenExceptionThrown_ShouldReturnFailResponse()
    {
        var request = new VerifyEmailRequest { UserId = "1", Token = "valid-token" };
        _mockUserManager.Setup(x => x.VerifyEmailAsync(request.UserId, request.Token))
            .ThrowsAsync(new Exception("Verification error"));

        var result = await _sut.VerifyEmail(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.False(response.Success, "exception during VerifyEmail must surface as VERIFY_ERROR, not bubble out unhandled");
        Assert.Equal("VERIFY_ERROR", response.Error?.Code);
    }

    #endregion

    #region ResendEmailVerification Tests

    [Fact]
    public async Task ResendEmailVerification_WithValidEmail_ShouldReturnSuccess()
    {
        var request = new ResendVerificationRequest { Email = "test@example.com" };
        _mockUserManager.Setup(x => x.ResendEmailVerificationAsync(request.Email))
            .Returns(Task.CompletedTask);

        var result = await _sut.ResendEmailVerification(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ResendEmailVerification with valid email must succeed (verification email queued)");
    }

    [Fact]
    public async Task ResendEmailVerification_WithNonExistentEmail_ShouldStillReturnSuccess()
    {
        // Arrange - always return success to prevent email enumeration
        var request = new ResendVerificationRequest { Email = "nonexistent@example.com" };
        _mockUserManager.Setup(x => x.ResendEmailVerificationAsync(request.Email))
            .Returns(Task.CompletedTask);

        var result = await _sut.ResendEmailVerification(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ResendEmailVerification must always return Success to prevent email-enumeration attacks");
    }

    [Fact]
    public async Task ResendEmailVerification_WhenExceptionThrown_ShouldStillReturnSuccess()
    {
        // Arrange - always return success to prevent email enumeration even on error
        var request = new ResendVerificationRequest { Email = "test@example.com" };
        _mockUserManager.Setup(x => x.ResendEmailVerificationAsync(request.Email))
            .ThrowsAsync(new Exception("Email service error"));

        var result = await _sut.ResendEmailVerification(request);

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<object>>(okResult.Value);
        Assert.True(response.Success, "ResendEmailVerification must swallow service exceptions and still return Success (anti-enumeration)");
    }

    #endregion

    #region GetCsrfToken Tests

    [Fact]
    public void GetCsrfToken_IssuesTokenAndExposesHeaderAndCookieNames()
    {
        // The double-submit endpoint mints a random token, writes it to the
        // XSRF-TOKEN cookie, and returns the value the SPA echoes in the
        // X-XSRF-TOKEN header. No external dependency to mock or fail.
        var result = _sut.GetCsrfToken();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<CsrfTokenResponse>>(okResult.Value);
        Assert.True(response.Success, "GetCsrfToken must always succeed and surface a token to the SPA");
        Assert.False(string.IsNullOrWhiteSpace(response.Data?.Token), "the issued double-submit token must be non-empty");
        Assert.Equal("X-XSRF-TOKEN", response.Data?.HeaderName);
        Assert.Equal("XSRF-TOKEN", response.Data?.CookieName);
    }

    [Fact]
    public void GetCsrfToken_SetsTheTokenCookieMatchingTheReturnedValue()
    {
        // Double-submit requires the cookie value and the value the SPA echoes
        // in the header to be identical. Guard that the endpoint sets the
        // cookie to exactly the token it returns.
        var result = _sut.GetCsrfToken();

        var okResult = Assert.IsType<OkObjectResult>(result.Result);
        var response = Assert.IsType<ApiResponse<CsrfTokenResponse>>(okResult.Value);
        var token = response.Data!.Token;

        var setCookie = _sut.ControllerContext.HttpContext.Response.Headers["Set-Cookie"].ToString();
        Assert.Contains($"XSRF-TOKEN={token}", setCookie);
    }

    #endregion

    #region Helper Methods

    private void SetupSecurityMonitoringForSuccessfulLogin()
    {
        var loginLocation = CreateLoginLocation("1", "192.168.10.1");
        _mockSecurityGeographyService.Setup(x => x.RecordLoginLocationAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(loginLocation);
    }

    private void SetupSecurityMonitoringForFailedLogin()
    {
        var loginLocation = CreateLoginLocation("anonymous", "192.168.10.1");
        _mockSecurityGeographyService.Setup(x => x.RecordLoginLocationAsync(
            It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<bool>()))
            .ReturnsAsync(loginLocation);
    }

    private static LoginLocation CreateLoginLocation(string userId, string ipAddress)
    {
        return new LoginLocation
        {
            UserId = userId,
            IpAddress = ipAddress,
            IsFlaggedAsAnomaly = false,
            AnomalyScore = 0,
            LoginTime = DateTime.UtcNow
        };
    }

    #endregion
}
