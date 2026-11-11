using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Moq;
using SailNexus.Controllers.Users;
using SailNexus.DTOs.Common;
using SailNexus.Managers.Abstract.Admin;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using Xunit;

namespace SailNexus.Tests.Unit.Controllers;

/// <summary>
/// Unit coverage for <see cref="AuthOAuthController"/>. Focuses on the behaviour
/// that only the E2E "provider not configured" scenario exercises today: the
/// unavailable-provider redirect on both the sign-in challenge and the link
/// challenge (the latter must tag <c>flow=link</c>), and the
/// <c>LAST_SIGNIN_METHOD</c> guard on <see cref="AuthOAuthController.OAuthUnlink"/>
/// in both its deny and allow branches.
/// </summary>
public class AuthOAuthControllerTests : TestBase
{
    private readonly Mock<IAdminAuditWriter> _mockAdminAuditWriter;
    private readonly Mock<ILogger<AuthOAuthController>> _mockLogger;
    private readonly Mock<UserManager<ApplicationUser>> _mockIdentityUserManager;
    private readonly Mock<IOAuthConfigurationService> _mockOauthConfigService;
    private readonly Mock<IOAuthSignInService> _mockOauthSignInService;
    private readonly Mock<IOAuthAuthorizationCodeStore> _mockOauthCodeStore;
    private readonly Mock<IOAuthLinkStateStore> _mockLinkStateStore;
    private readonly Mock<IAuthenticationSchemeProvider> _mockSchemeProvider;
    private readonly AuthOAuthController _sut;

    public AuthOAuthControllerTests()
    {
        _mockAdminAuditWriter = new Mock<IAdminAuditWriter>();
        _mockLogger = CreateMockLogger<AuthOAuthController>();
        _mockIdentityUserManager = MockHelpers.CreateMockUserManager();
        _mockOauthConfigService = new Mock<IOAuthConfigurationService>();
        _mockOauthSignInService = new Mock<IOAuthSignInService>();
        _mockOauthCodeStore = new Mock<IOAuthAuthorizationCodeStore>();
        _mockLinkStateStore = new Mock<IOAuthLinkStateStore>();
        _mockSchemeProvider = new Mock<IAuthenticationSchemeProvider>();

        _sut = new AuthOAuthController(
            _mockAdminAuditWriter.Object,
            _mockLogger.Object,
            _mockIdentityUserManager.Object,
            _mockOauthConfigService.Object,
            _mockOauthSignInService.Object,
            _mockOauthCodeStore.Object,
            _mockLinkStateStore.Object,
            _mockSchemeProvider.Object);

        _mockOauthConfigService
            .Setup(x => x.GetResolvedAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResolvedOAuthConfiguration
            {
                FrontendCallbackPath = "/auth/oauth/callback",
            });

        _sut.ControllerContext = MockHelpers.CreateControllerContext();
    }

    /// <summary>
    /// No handler registered for the mapped scheme — the scheme provider
    /// returns null — so the challenge must bounce to the frontend with
    /// <c>provider_unavailable</c> rather than throw inside the auth middleware.
    /// </summary>
    [Theory]
    [InlineData("google")]
    [InlineData("apple")]
    public async Task OAuthChallenge_WhenProviderHandlerNotRegistered_RedirectsWithProviderUnavailable(string provider)
    {
        _mockSchemeProvider
            .Setup(x => x.GetSchemeAsync(It.IsAny<string>()))
            .ReturnsAsync((AuthenticationScheme?)null);

        var result = await _sut.OAuthChallenge(provider, returnTo: null, rememberMe: false);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.StartsWith("/auth/oauth/callback#", redirect.Url);
        Assert.Contains("#error=provider_unavailable", redirect.Url);
        // Sign-in challenge must NOT be tagged as the link flow.
        Assert.DoesNotContain("&flow=link", redirect.Url);
    }

    /// <summary>
    /// Same unregistered-scheme guard on the LINK challenge, but the redirect
    /// must carry <c>flow=link</c> so the callback page can send the signed-in
    /// user back to account settings instead of the sign-in form.
    /// </summary>
    [Theory]
    [InlineData("google")]
    [InlineData("apple")]
    public async Task OAuthLinkChallenge_WhenProviderHandlerNotRegistered_RedirectsWithProviderUnavailableAndLinkFlow(string provider)
    {
        _mockSchemeProvider
            .Setup(x => x.GetSchemeAsync(It.IsAny<string>()))
            .ReturnsAsync((AuthenticationScheme?)null);

        var result = await _sut.OAuthLinkChallenge(provider, returnTo: null);

        var redirect = Assert.IsType<RedirectResult>(result);
        Assert.StartsWith("/auth/oauth/callback#", redirect.Url);
        Assert.Contains("#error=provider_unavailable", redirect.Url);
        Assert.Contains("&flow=link", redirect.Url);
    }

    /// <summary>
    /// The <c>LAST_SIGNIN_METHOD</c> guard must deny unlinking the only
    /// remaining sign-in method when the account has no password.
    /// </summary>
    [Fact]
    public async Task OAuthUnlink_NoPasswordAndSingleLogin_DeniesWithLastSignInMethod()
    {
        var user = new ApplicationUser { Id = "1", Email = "test@example.com" };
        var googleLogin = new UserLoginInfo("Google", "google-provider-key", null);

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.GetLoginsAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<UserLoginInfo> { googleLogin });
        _mockIdentityUserManager.Setup(x => x.HasPasswordAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(false);

        var result = await _sut.OAuthUnlink("google");

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ApiResponse<object>>(ok.Value);
        Assert.False(response.Success, "the last sign-in method must not be unlinkable when no password is set");
        Assert.Equal("LAST_SIGNIN_METHOD", response.Error?.Code);

        _mockIdentityUserManager.Verify(x => x.RemoveLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never,
            "the guard must deny before any login is removed");
    }

    /// <summary>
    /// The same guard must ALLOW unlink when the account still has a password
    /// (so another sign-in method remains).
    /// </summary>
    [Fact]
    public async Task OAuthUnlink_HasPassword_AllowsUnlink()
    {
        var user = new ApplicationUser { Id = "1", Email = "test@example.com" };
        var googleLogin = new UserLoginInfo("Google", "google-provider-key", null);

        _mockIdentityUserManager.Setup(x => x.FindByIdAsync(It.IsAny<string>())).ReturnsAsync(user);
        _mockIdentityUserManager.Setup(x => x.GetLoginsAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(new List<UserLoginInfo> { googleLogin });
        _mockIdentityUserManager.Setup(x => x.HasPasswordAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(true);
        _mockIdentityUserManager.Setup(x => x.RemoveLoginAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(IdentityResult.Success);

        var result = await _sut.OAuthUnlink("google");

        var ok = Assert.IsType<OkObjectResult>(result);
        var response = Assert.IsType<ApiResponse<object>>(ok.Value);
        Assert.True(response.Success, "with a password set the single login may be unlinked");

        _mockIdentityUserManager.Verify(x => x.RemoveLoginAsync(user, "Google", "google-provider-key"), Times.Once);
    }
}
