using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using OtpNet;
using SailNexus.Controllers.Users;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Security;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// S14 / BAR FIND-081 + FIND-089: OAuth sign-in honours MFA and never auto-links an unconfirmed account.
///
/// HTTP tests drive the real <c>AuthOAuthController</c> → real <see cref="OAuthSignInService"/> → real
/// <see cref="SignInPolicy"/> (over the real <see cref="MfaService"/> and <see cref="TrustedDeviceService"/>),
/// the real one-time code store and real Identity, with <see cref="FakeGoogleExternalAuthHandler"/> standing in
/// for a completed Google round trip. MFA completion goes through the real <c>/api/mfa/validate</c> with a TOTP
/// computed from the seeded secret, so "MFA complete → session" is the production path end to end.
/// </summary>
[Collection("IntegrationSerial")]
public sealed class OAuthSignInPolicyTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private const string GoogleScheme = "Google";

    private readonly SessionSecurityCharacterizationFactory _factory;

    public OAuthSignInPolicyTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ------------------------------------------------------------------
    // FIND-081 — MFA
    // ------------------------------------------------------------------

    [Fact]
    public async Task MfaUser_OAuthSignIn_GetsMfaPendingShape_NoSessionTokens()
    {
        var user = await _factory.SeedUserAsync("s14-mfa-pending");
        var subject = NewSubject("mfa");
        await LinkGoogleAsync(user.Id, subject);
        await EnableMfaAsync(user.Id);

        var callback = await OAuthCallbackAsync(subject, user.Email);
        callback.Error.Should().BeNull("an MFA user's OAuth sign-in is not an error, it is MFA-pending");
        var exchange = await ExchangeAsync(callback.Code!);

        exchange.RequiresMfa.Should().BeTrue("OAuth must apply the same MFA decision as password login");
        exchange.MfaToken.Should().NotBeNullOrEmpty("the SPA needs the MFA-pending token for /api/mfa/validate");
        exchange.AccessToken.Should().BeNullOrEmpty("no access token before the second factor");
        exchange.RefreshToken.Should().BeNullOrEmpty("no refresh token before the second factor");
        exchange.Email.Should().Be(user.Email, "the MFA page shows which account is being verified");

        (await _factory.GetMeStatusAsync(exchange.MfaToken!)).Should().Be(HttpStatusCode.Unauthorized,
            "the MFA-pending token is not a session");
        (await ActiveRefreshTokenCountAsync(user.Id)).Should().Be(0,
            "no refresh token may exist for a sign-in that has not passed MFA");
    }

    [Fact]
    public async Task MfaUser_OAuthThenMfaValidate_CompletesToAWorkingSession()
    {
        var user = await _factory.SeedUserAsync("s14-mfa-complete");
        var subject = NewSubject("mfa-complete");
        await LinkGoogleAsync(user.Id, subject);
        var secret = await EnableMfaAsync(user.Id);

        var callback = await OAuthCallbackAsync(subject, user.Email);
        var exchange = await ExchangeAsync(callback.Code!);
        exchange.RequiresMfa.Should().BeTrue();

        using var device = _factory.CreateDeviceClient();
        using var validate = new HttpRequestMessage(HttpMethod.Post, "/api/mfa/validate")
        {
            Content = JsonContent.Create(new { code = CurrentTotp(secret), rememberDevice = false })
        };
        validate.Headers.Add("X-MFA-Token", exchange.MfaToken);
        var response = await device.SendAsync(validate);
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        body.RootElement.GetProperty("success").GetBoolean().Should().BeTrue("a correct TOTP completes the sign-in (body: {0})", raw);
        var data = body.RootElement.GetProperty("data");
        var access = data.GetProperty("token").GetString();
        access.Should().NotBeNullOrEmpty();
        data.GetProperty("refreshToken").GetString().Should().NotBeNullOrEmpty();

        (await _factory.GetMeStatusAsync(access!)).Should().Be(HttpStatusCode.OK,
            "MFA completion after OAuth yields a working session");
    }

    [Fact]
    public async Task MfaUser_OAuthWithTrustedDeviceCookie_GetsSessionDirectly_LikePasswordLogin()
    {
        var user = await _factory.SeedUserAsync("s14-mfa-trusted");
        var subject = NewSubject("trusted");
        await LinkGoogleAsync(user.Id, subject);
        await EnableMfaAsync(user.Id);

        string trustedToken;
        using (var scope = _factory.Services.CreateScope())
        {
            var trusted = scope.ServiceProvider.GetRequiredService<ITrustedDeviceService>();
            trustedToken = await trusted.RegisterAsync(user.Id, "s14-test", "127.0.0.1", TimeSpan.FromDays(1));
        }

        var callback = await OAuthCallbackAsync(subject, user.Email,
            cookie: $"{MfaController.TrustedDeviceCookieName}={trustedToken}");
        var exchange = await ExchangeAsync(callback.Code!);

        exchange.RequiresMfa.Should().BeFalse("a remembered device satisfies MFA, exactly as on password login");
        exchange.AccessToken.Should().NotBeNullOrEmpty();
        (await _factory.GetMeStatusAsync(exchange.AccessToken!)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task MfaUser_OAuthWithAnotherUsersTrustedDeviceCookie_StillMfaPending()
    {
        var owner = await _factory.SeedUserAsync("s14-trust-owner");
        var victim = await _factory.SeedUserAsync("s14-trust-victim");
        var subject = NewSubject("victim");
        await LinkGoogleAsync(victim.Id, subject);
        await EnableMfaAsync(victim.Id);

        string ownersToken;
        using (var scope = _factory.Services.CreateScope())
        {
            var trusted = scope.ServiceProvider.GetRequiredService<ITrustedDeviceService>();
            ownersToken = await trusted.RegisterAsync(owner.Id, "s14-test", "127.0.0.1", TimeSpan.FromDays(1));
        }

        var callback = await OAuthCallbackAsync(subject, victim.Email,
            cookie: $"{MfaController.TrustedDeviceCookieName}={ownersToken}");
        var exchange = await ExchangeAsync(callback.Code!);

        exchange.RequiresMfa.Should().BeTrue("a trusted-device token only vouches for the user it was issued to");
        exchange.AccessToken.Should().BeNullOrEmpty();
    }

    [Fact]
    public async Task NonMfaUser_OAuthSignIn_StillGetsSession()
    {
        var user = await _factory.SeedUserAsync("s14-plain");
        var subject = NewSubject("plain");
        await LinkGoogleAsync(user.Id, subject);

        var exchange = await ExchangeAsync((await OAuthCallbackAsync(subject, user.Email)).Code!);

        exchange.RequiresMfa.Should().BeFalse();
        exchange.MfaToken.Should().BeNull();
        exchange.AccessToken.Should().NotBeNullOrEmpty();
        (await _factory.GetMeStatusAsync(exchange.AccessToken!)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PasswordLogin_MfaUser_IsMfaPendingAndMintsNoRefreshToken()
    {
        // The shared policy also governs password login: MFA-pending, and (S14) no refresh token is persisted
        // for the withheld session.
        var user = await _factory.SeedUserAsync("s14-password-mfa");
        await EnableMfaAsync(user.Id);

        using var device = _factory.CreateDeviceClient();
        var login = await device.PostAsJsonAsync("/api/auth/login",
            new { email = user.Email, password = SessionSecurityCharacterizationFactory.Password });
        var raw = await login.Content.ReadAsStringAsync();
        login.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        data.GetProperty("requiresMfa").GetBoolean().Should().BeTrue();
        data.GetProperty("mfaToken").GetString().Should().NotBeNullOrEmpty();
        (data.TryGetProperty("token", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null)
            .Should().BeNullOrEmpty();
        (await ActiveRefreshTokenCountAsync(user.Id)).Should().Be(0);
    }

    // ------------------------------------------------------------------
    // FIND-089 — email-match auto-link
    // ------------------------------------------------------------------

    [Fact]
    public async Task EmailMatch_UnconfirmedLocalAccount_NoLoginRow_RedirectsWithSignInToLink()
    {
        var unconfirmed = await _factory.SeedUserAsync("s14-unconfirmed", emailConfirmed: false);
        var subject = NewSubject("unconfirmed");

        var callback = await OAuthCallbackAsync(subject, unconfirmed.Email);

        callback.Error.Should().Be(OAuthSignInErrorCodes.AccountExistsSignInToLink);
        callback.Code.Should().BeNull("no session code is minted");
        (await LoginCountAsync(unconfirmed.Id)).Should().Be(0, "no AspNetUserLogins row is written for an unconfirmed account");
        (await FindUserIdByLoginAsync(subject)).Should().BeNull();
        (await ActiveRefreshTokenCountAsync(unconfirmed.Id)).Should().Be(0);
    }

    [Fact]
    public async Task EmailMatch_ConfirmedLocalAccount_LinksAndSignsIn()
    {
        var confirmed = await _factory.SeedUserAsync("s14-confirmed");
        var subject = NewSubject("confirmed");

        var exchange = await ExchangeAsync((await OAuthCallbackAsync(subject, confirmed.Email)).Code!);

        exchange.IsNewLink.Should().BeTrue();
        exchange.AccessToken.Should().NotBeNullOrEmpty();
        (await FindUserIdByLoginAsync(subject)).Should().Be(confirmed.Id);
    }

    [Fact]
    public async Task EmailMatch_MfaProtectedAccount_NotLinkedBeforeSecondFactor()
    {
        var protectedUser = await _factory.SeedUserAsync("s14-mfa-emailmatch");
        await EnableMfaAsync(protectedUser.Id);
        var subject = NewSubject("mfa-emailmatch");

        var callback = await OAuthCallbackAsync(subject, protectedUser.Email);

        callback.Error.Should().Be(OAuthSignInErrorCodes.AccountExistsSignInToLink,
            "an MFA-protected account is never altered before its second factor");
        (await LoginCountAsync(protectedUser.Id)).Should().Be(0);
    }

    [Fact]
    public async Task EmailMatch_DisabledAccount_NotLinked()
    {
        var disabled = await _factory.SeedUserAsync("s14-disabled");
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(disabled.Id);
            u!.IsActive = false;
            (await um.UpdateAsync(u)).Succeeded.Should().BeTrue();
        }
        var subject = NewSubject("disabled");

        var callback = await OAuthCallbackAsync(subject, disabled.Email);

        callback.Error.Should().Be(OAuthSignInErrorCodes.AccountDisabled);
        (await LoginCountAsync(disabled.Id)).Should().Be(0, "a disabled account gets no new login");
    }

    [Fact]
    public async Task EmailMatch_MfaSetupRequiredAccount_NotLinked()
    {
        var pendingSetup = await _factory.SeedUserAsync("s14-mfa-setup");
        using (var scope = _factory.Services.CreateScope())
        {
            var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var u = await um.FindByIdAsync(pendingSetup.Id);
            u!.TwoFactorRequired = true;
            u.TwoFactorEnabled = false;
            (await um.UpdateAsync(u)).Succeeded.Should().BeTrue();
        }
        var subject = NewSubject("mfa-setup");

        var callback = await OAuthCallbackAsync(subject, pendingSetup.Email);

        callback.Error.Should().Be(OAuthSignInErrorCodes.MfaSetupRequired);
        callback.Code.Should().BeNull();
        (await LoginCountAsync(pendingSetup.Id)).Should().Be(0,
            "an account that cannot sign in until MFA is set up gains no provider login");
    }

    // ------------------------------------------------------------------
    // SignInPolicy decision table (pure)
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(true, false, false, false, null, SignInRequirement.None)]
    [InlineData(false, false, false, false, null, SignInRequirement.AccountDisabled)]
    [InlineData(false, true, false, false, null, SignInRequirement.AccountDisabled)]
    [InlineData(true, true, false, false, null, SignInRequirement.MfaChallenge)]
    [InlineData(true, true, false, false, "bad-cookie", SignInRequirement.MfaChallenge)]
    [InlineData(true, true, false, false, "good-cookie", SignInRequirement.None)]
    [InlineData(true, false, true, false, null, SignInRequirement.MfaSetup)]
    [InlineData(true, false, true, true, null, SignInRequirement.None)]
    [InlineData(true, true, true, false, null, SignInRequirement.MfaChallenge)]
    public async Task Policy_DecisionTable(
        bool isActive, bool mfaEnrolled, bool twoFactorRequired, bool identityTwoFactorEnabled,
        string? trustedCookie, SignInRequirement expected)
    {
        var user = new ApplicationUser
        {
            Id = "u1",
            IsActive = isActive,
            TwoFactorRequired = twoFactorRequired,
            TwoFactorEnabled = identityTwoFactorEnabled,
        };
        var mfa = new Mock<IMfaService>();
        mfa.Setup(m => m.IsMfaEnabledAsync("u1")).ReturnsAsync(mfaEnrolled);
        var trusted = new Mock<ITrustedDeviceService>();
        trusted.Setup(t => t.IsTrustedAsync("u1", "good-cookie", It.IsAny<CancellationToken>())).ReturnsAsync(true);
        var jwt = new Mock<IJwtTokenService>();
        var policy = new SignInPolicy(mfa.Object, trusted.Object, jwt.Object, MockHelpers.CreateAccountAccessPolicy(), NullLogger<SignInPolicy>.Instance);

        var decision = await policy.DecideAsync(user, trustedCookie);

        decision.Requirement.Should().Be(expected);
        decision.SatisfiedByTrustedDevice.Should().Be(trustedCookie == "good-cookie" && expected == SignInRequirement.None);
        jwt.VerifyNoOtherCalls(); // deciding never mints anything
    }

    // ------------------------------------------------------------------
    // helpers
    // ------------------------------------------------------------------

    private sealed record CallbackResult(string? Code, string? Error);

    private sealed record ExchangeResult(
        string? AccessToken, string? RefreshToken, bool IsNewUser, bool IsNewLink,
        bool RequiresMfa, string? MfaToken, string? Email);

    private static string NewSubject(string tag) => $"s14-{tag}-google-sub-{Guid.NewGuid():N}";

    private HttpClient CreateNoRedirectClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    private async Task<CallbackResult> OAuthCallbackAsync(string subject, string email, string? cookie = null)
    {
        using var client = CreateNoRedirectClient();
        using var signin = new HttpRequestMessage(HttpMethod.Get, "/api/auth/oauth/google/signin");
        signin.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, subject);
        signin.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, email);
        if (cookie != null)
        {
            signin.Headers.Add("Cookie", cookie);
        }

        var callback = await client.SendAsync(signin);
        callback.StatusCode.Should().Be(HttpStatusCode.Redirect, "body: {0}", await callback.Content.ReadAsStringAsync());
        var location = callback.Headers.Location!.OriginalString;
        var hashIndex = location.IndexOf('#');
        hashIndex.Should().BeGreaterThanOrEqualTo(0, "the callback redirects with a fragment (location: {0})", location);
        var fragment = HttpUtility.ParseQueryString(location[(hashIndex + 1)..]);
        return new CallbackResult(fragment["code"], fragment["error"]);
    }

    private async Task<ExchangeResult> ExchangeAsync(string code)
    {
        code.Should().NotBeNullOrEmpty("sign-in minted a one-time code");
        using var client = CreateNoRedirectClient();
        var exchange = await client.PostAsJsonAsync("/api/auth/oauth/exchange", new { code });
        var raw = await exchange.Content.ReadAsStringAsync();
        exchange.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        static string? Str(JsonElement d, string name) =>
            d.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return new ExchangeResult(
            Str(data, "accessToken"),
            Str(data, "refreshToken"),
            data.GetProperty("isNewUser").GetBoolean(),
            data.GetProperty("isNewLink").GetBoolean(),
            data.GetProperty("requiresMfa").GetBoolean(),
            Str(data, "mfaToken"),
            Str(data, "email"));
    }

    private async Task LinkGoogleAsync(string userId, string subject)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        var linked = await userManager.AddLoginAsync(user!, new UserLoginInfo(GoogleScheme, subject, GoogleScheme));
        linked.Succeeded.Should().BeTrue(string.Join("; ", linked.Errors.Select(e => e.Description)));
    }

    /// <summary>Enrols a real TOTP authenticator (encrypted the way MfaService stores it) and returns its secret.</summary>
    private async Task<byte[]> EnableMfaAsync(string userId)
    {
        var secret = KeyGeneration.GenerateRandomKey(20);
        using var scope = _factory.Services.CreateScope();
        var protector = scope.ServiceProvider.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector("SailNexus.MFA.SecretKey.v1");
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        identityDb.MfaSetups.Add(new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = protector.Protect(Base32Encoding.ToString(secret)),
            IsEnabled = true,
            EnabledAt = DateTime.UtcNow.AddDays(-1),
            AuthenticatorType = "TOTP",
        });
        await identityDb.SaveChangesAsync();
        return secret;
    }

    private static string CurrentTotp(byte[] secret) => new Totp(secret, step: 30, totpSize: 6).ComputeTotp();

    private async Task<string?> FindUserIdByLoginAsync(string providerKey)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await userManager.FindByLoginAsync(GoogleScheme, providerKey))?.Id;
    }

    private async Task<int> LoginCountAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        return (await userManager.GetLoginsAsync(user!)).Count;
    }

    private async Task<int> ActiveRefreshTokenCountAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        return identityDb.RefreshTokenRecords.Count(r => r.AspNetUserId == userId);
    }
}
