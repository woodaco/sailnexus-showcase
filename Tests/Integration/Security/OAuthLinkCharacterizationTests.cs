using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Web;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Security;

/// <summary>
/// Phase 3 characterization of the OAuth sign-in / link surface (F2).
///
/// <c>CURRENT_*</c> tests pin today's behaviour. Each carries a comment stating the intended
/// behaviour per docs/history/BAR.md, so the fix slice flips the assertion.
///
/// External provider: <see cref="SessionSecurityCharacterizationFactory"/> registers
/// <see cref="FakeGoogleExternalAuthHandler"/> under the "Google" scheme name, which is what
/// <c>AuthOAuthController.TryMapProviderScheme("google")</c> resolves to. It stands in for the external
/// cookie a completed Google round-trip leaves behind. <c>signin</c> and <c>link-callback</c> call
/// <c>HttpContext.AuthenticateAsync("Google")</c> directly and never consult <c>IsSchemeRegisteredAsync</c>
/// (only the challenge endpoints do), so no production edit is needed.
///
/// Revocation stores: the same factory restores the production JwtBearer default scheme. Tokens come from the
/// REAL <c>AuthTokenIssuer</c> and the REAL <c>RefreshTokenStore</c> over the in-memory IdentityContext. The
/// one-time OAuth code store and <c>JwtRevocationStore</c> are the real classes over the in-memory
/// <c>MockCacheService</c> (an ICacheService fake that honours Set/Get/Exists). No store is stubbed.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class OAuthLinkCharacterizationTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private const string GoogleScheme = "Google";

    private readonly SessionSecurityCharacterizationFactory _factory;

    public OAuthLinkCharacterizationTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ============================================================
    // FIND-069 — link-callback trusts a query-string userId
    // ============================================================

    [Fact]
    public async Task FIXED_LinkCallback_AnonymousWithVictimUserIdQuery_LinksNothing_FIND069()
    {
        // FIND-069 (fixed by S13): link-callback ignores any query userId. It used to link the external identity
        // (attacker subject X) to whichever userId the query named, because with no bearer token the callerId
        // check was skipped. The target now comes only from server-side, single-use state minted by
        // link-challenge for the authenticated caller; with none, nothing is linked and the SPA gets an error code.
        // Full bar (a)-(d): Tests/Unit/Security/OAuthLinkStateTests.cs.
        var victim = await _factory.SeedUserAsync("w2-069-victim");
        var attackerSubject = $"attacker-google-sub-{Guid.NewGuid():N}";

        using var anon = CreateNoRedirectClient();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/auth/oauth/google/link-callback?userId={Uri.EscapeDataString(victim.Id)}");
        request.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, attackerSubject);
        request.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, "attacker@evil.test");

        var response = await anon.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect, "body: {0}", await response.Content.ReadAsStringAsync());
        var location = response.Headers.Location!.OriginalString;
        location.Should().Contain("#error=link_state_invalid");
        location.Should().NotContain("linked=");

        (await FindUserIdByLoginAsync(GoogleScheme, attackerSubject)).Should().BeNull(
            "no AspNetUserLogins row is written for the attacker's provider subject");
    }

    // ============================================================
    // FIND-081 — OAuth sign-in skips MFA
    // ============================================================

    [Fact]
    public async Task FIXED_OAuthSignIn_TwoFactorUser_IsMfaPending_LikePasswordLogin_FIND081()
    {
        // FIND-081 (fixed by S14): OAuth sign-in runs the same ISignInPolicy as password login, so an MFA user
        // gets the MFA-pending shape (no access/refresh token), and the MFA-pending token is refused as a bearer.
        // Full bar: Tests/Unit/Security/OAuthSignInPolicyTests.cs.
        var user = await _factory.SeedUserAsync("w2-081-mfa", twoFactorEnabled: true);
        var subject = $"mfa-google-sub-{Guid.NewGuid():N}";
        await EnableMfaAndLinkGoogleAsync(user.Id, subject);

        // Password login → MFA pending.
        using var passwordDevice = _factory.CreateDeviceClient();
        var login = await passwordDevice.PostAsJsonAsync("/api/auth/login",
            new { email = user.Email, password = SessionSecurityCharacterizationFactory.Password });
        var loginRaw = await login.Content.ReadAsStringAsync();
        login.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", loginRaw);
        using (var loginBody = JsonDocument.Parse(loginRaw))
        {
            var data = loginBody.RootElement.GetProperty("data");
            data.GetProperty("requiresMfa").GetBoolean().Should().BeTrue("password login is MFA-gated (body: {0})", loginRaw);
            var token = data.TryGetProperty("token", out var t) && t.ValueKind == JsonValueKind.String ? t.GetString() : null;
            token.Should().BeNullOrEmpty("password login issues no access token before MFA");
        }

        // OAuth sign-in → MFA pending too.
        var exchange = await OAuthSignInAndExchangeAsync(subject, user.Email);
        exchange.RequiresMfa.Should().BeTrue("OAuth sign-in honours MFA");
        exchange.AccessToken.Should().BeNullOrEmpty("no access token before MFA");
        exchange.RefreshToken.Should().BeNullOrEmpty("no refresh token before MFA");
        exchange.MfaToken.Should().NotBeNullOrEmpty("the SPA routes to the MFA page with this token");

        (await _factory.GetMeStatusAsync(exchange.MfaToken!)).Should().Be(HttpStatusCode.Unauthorized,
            "the MFA-pending token is not a session");
    }

    // ============================================================
    // FIND-089 — auto-link to an unconfirmed local account
    // ============================================================

    [Fact]
    public async Task FIXED_OAuthSignIn_EmailMatchesUnconfirmedLocalAccount_NotLinked_FIND089()
    {
        // FIND-089 (fixed by S14): email-match linking requires EmailConfirmed; otherwise nothing is linked and the
        // SPA is told ACCOUNT_EXISTS_SIGN_IN_TO_LINK (sign in, then link from settings).
        var unconfirmed = await _factory.SeedUserAsync("w2-089-unconfirmed", emailConfirmed: false);
        var subject = $"unconfirmed-google-sub-{Guid.NewGuid():N}";

        using var client = CreateNoRedirectClient();
        using var signin = new HttpRequestMessage(HttpMethod.Get, "/api/auth/oauth/google/signin");
        signin.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, subject);
        signin.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, unconfirmed.Email);
        var callback = await client.SendAsync(signin);

        callback.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var location = callback.Headers.Location!.OriginalString;
        location.Should().Contain("#error=ACCOUNT_EXISTS_SIGN_IN_TO_LINK");
        location.Should().NotContain("code=");

        (await FindUserIdByLoginAsync(GoogleScheme, subject)).Should().BeNull(
            "no AspNetUserLogins row is written for the unconfirmed account");
        (await IsEmailConfirmedAsync(unconfirmed.Id)).Should().BeFalse("the account's email is still unconfirmed");
    }

    // ============================================================
    // Helpers
    // ============================================================

    private sealed record ExchangeResult(
        string? AccessToken, string? RefreshToken, bool IsNewUser, bool IsNewLink, bool RequiresMfa, string? MfaToken);

    private HttpClient CreateNoRedirectClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    /// <summary>GET /api/auth/oauth/google/signin as the fake external identity, then POST the one-time code to /oauth/exchange.</summary>
    private async Task<ExchangeResult> OAuthSignInAndExchangeAsync(string subject, string email)
    {
        using var client = CreateNoRedirectClient();
        using var signin = new HttpRequestMessage(HttpMethod.Get, "/api/auth/oauth/google/signin");
        signin.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, subject);
        signin.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, email);

        var callback = await client.SendAsync(signin);
        callback.StatusCode.Should().Be(HttpStatusCode.Redirect, "body: {0}", await callback.Content.ReadAsStringAsync());
        var location = callback.Headers.Location!.OriginalString;
        var hashIndex = location.IndexOf('#');
        hashIndex.Should().BeGreaterThanOrEqualTo(0, "the callback redirects with a fragment (location: {0})", location);
        var fragment = HttpUtility.ParseQueryString(location[(hashIndex + 1)..]);
        var code = fragment["code"];
        code.Should().NotBeNullOrEmpty("sign-in succeeded and minted a one-time code (location: {0})", location);

        var exchange = await client.PostAsJsonAsync("/api/auth/oauth/exchange", new { code });
        var raw = await exchange.Content.ReadAsStringAsync();
        exchange.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        return new ExchangeResult(
            data.GetProperty("accessToken").GetString(),
            data.GetProperty("refreshToken").GetString(),
            data.GetProperty("isNewUser").GetBoolean(),
            data.GetProperty("isNewLink").GetBoolean(),
            data.GetProperty("requiresMfa").GetBoolean(),
            data.TryGetProperty("mfaToken", out var m) && m.ValueKind == JsonValueKind.String ? m.GetString() : null);
    }

    private async Task EnableMfaAndLinkGoogleAsync(string userId, string subject)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        user.Should().NotBeNull();
        var linked = await userManager.AddLoginAsync(user!, new UserLoginInfo(GoogleScheme, subject, GoogleScheme));
        linked.Succeeded.Should().BeTrue(string.Join("; ", linked.Errors.Select(e => e.Description)));

        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        identityDb.MfaSetups.Add(new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "w2-characterization-not-a-real-secret",
            IsEnabled = true,
            EnabledAt = DateTime.UtcNow.AddDays(-1),
            AuthenticatorType = "TOTP",
        });
        await identityDb.SaveChangesAsync();
    }

    private async Task<string?> FindUserIdByLoginAsync(string loginProvider, string providerKey)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByLoginAsync(loginProvider, providerKey);
        return user?.Id;
    }

    private async Task<bool> IsEmailConfirmedAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        return user!.EmailConfirmed;
    }
}
