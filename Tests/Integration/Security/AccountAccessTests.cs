using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Data;
using SailNexus.Models.Auth;
using SailNexus.Models.Security;
using Xunit;

namespace SailNexus.Tests.Integration.Security;

/// <summary>
/// S20 / FIND-080 (BAR: one test per entry point, existing-token 401, share link 404): the ApplicationUser
/// row (IsActive / IsDeleted / lockout) is the one account-state truth, read through
/// <c>IAccountAccessPolicy</c> by password login, OAuth sign-in, MFA completion, dev-session, refresh and
/// <c>OnTokenValidated</c>; every admin disable / lock / delete ends every session. The flipped W1 pins
/// (self-delete, admin soft delete, admin lock, share link) live in <see cref="SessionLifecycleCharacterizationTests"/>;
/// dev-session is pinned in <c>Tests/Unit/Controllers/AuthControllerTests.cs</c> (it only answers on loopback in
/// Development).
///
/// Every token here is minted by the real <c>/api/auth/login</c> and validated by the production JwtBearer scheme
/// (<see cref="SessionSecurityCharacterizationFactory"/>), so a 401 is the production check.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class AccountAccessTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private const string GoogleScheme = GoogleDefaults.AuthenticationScheme;
    private readonly SessionSecurityCharacterizationFactory _factory;

    public AccountAccessTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    [Fact]
    public async Task OnTokenValidatedAndRefresh_ReadTheAccountState_EvenWithNoSessionRevoked()
    {
        // The account check stands on its own: the row is deactivated behind the app's back (no revocation,
        // no cache invalidation — as another instance would see it). Before S20 the access token stayed 200
        // and the refresh token rotated, because neither path read the account state.
        var user = await _factory.SeedUserAsync("s20-state-only");
        using var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, user.Email);

        await UpdateIdentityRowAsync(user.Id, u => u.IsActive = false);

        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        var refresh = await _factory.RefreshAsync(session.RefreshToken);
        refresh.Success.Should().BeFalse();
        refresh.ErrorCode.Should().Be("ACCOUNT_DISABLED");
        refresh.AccessToken.Should().BeNull();

        await UpdateIdentityRowAsync(user.Id, u => u.IsActive = true);
        await InvalidateAsync(user.Id);
        (await _factory.RefreshAsync(session.RefreshToken)).Success.Should().BeFalse(
            "the refused refresh ended its session; re-activation does not bring it back");
    }

    [Fact]
    public async Task AdminDeleteUser_IsAnAuditedSoftDelete_AndEndsTheTargetsSessions()
    {
        // DELETE /api/user/{id} used to hard-delete the identity and profile rows. It is now the audited
        // IUserAdminService soft delete (owner Q2): the row is tombstoned and every session of it ends.
        var target = await _factory.SeedUserAsync("s20-admin-delete");
        using var targetDevice = _factory.CreateDeviceClient();
        var targetSession = await _factory.LoginAsync(targetDevice, target.Email);
        using var admin = await AdminClientAsync();

        var response = await admin.DeleteAsync($"/api/user/{target.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NoContent, "body: {0}", await response.Content.ReadAsStringAsync());
        var row = await FindIdentityRowAsync(target.Id);
        row.Should().NotBeNull("a soft delete keeps the row");
        row!.IsDeleted.Should().BeTrue();
        row.IsActive.Should().BeFalse();
        row.DeletedAtUtc.Should().NotBeNull();
        (await SoftDeleteAuditCountAsync(target.Id)).Should().Be(1, "the delete is audited once");

        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(targetSession.RefreshToken)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task AdminBulkDelete_SoftDeletes_AndEndsTheTargetsSessions()
    {
        var target = await _factory.SeedUserAsync("s20-bulk-delete");
        using var targetDevice = _factory.CreateDeviceClient();
        var targetSession = await _factory.LoginAsync(targetDevice, target.Email);
        using var admin = await AdminClientAsync();

        var response = await admin.PostAsJsonAsync("/api/user/bulk/delete", new { userIds = new[] { target.Id } });
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using (var body = JsonDocument.Parse(raw))
        {
            body.RootElement.GetProperty("data").GetProperty("successful").GetInt32().Should().Be(1, "body: {0}", raw);
        }
        var row = await FindIdentityRowAsync(target.Id);
        row.Should().NotBeNull("there is no hard-delete path any more");
        row!.IsDeleted.Should().BeTrue();
        (await SoftDeleteAuditCountAsync(target.Id)).Should().Be(1);
        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task AdminDisableThroughUpdateUser_EndsTheTargetsSessions()
    {
        // PUT /api/user/{id} { isActive: false } is a disable like the lock action.
        var target = await _factory.SeedUserAsync("s20-update-disable");
        using var targetDevice = _factory.CreateDeviceClient();
        var targetSession = await _factory.LoginAsync(targetDevice, target.Email);
        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.OK);
        using var admin = await AdminClientAsync();

        var response = await admin.PutAsJsonAsync($"/api/user/{target.Id}", new { isActive = false });

        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await response.Content.ReadAsStringAsync());
        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(targetSession.RefreshToken)).Success.Should().BeFalse();
    }

    [Fact]
    public async Task AdminUnlock_RestoresSignIn_TheCachedDisabledStateDoesNotLinger()
    {
        var target = await _factory.SeedUserAsync("s20-unlock");
        using var targetDevice = _factory.CreateDeviceClient();
        var oldSession = await _factory.LoginAsync(targetDevice, target.Email);
        using var admin = await AdminClientAsync();

        (await admin.PostAsJsonAsync($"/api/user/{target.Id}/lock", new { })).StatusCode.Should().Be(HttpStatusCode.OK);
        // This request caches the "disabled" state for the user.
        (await _factory.GetMeStatusAsync(oldSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);

        (await admin.PostAsJsonAsync($"/api/user/{target.Id}/unlock", new { })).StatusCode.Should().Be(HttpStatusCode.OK);

        using var freshDevice = _factory.CreateDeviceClient();
        var fresh = await _factory.LoginAsync(freshDevice, target.Email);
        (await _factory.GetMeStatusAsync(fresh.AccessToken)).Should().Be(HttpStatusCode.OK,
            "unlock drops the cached state, so the new session works at once");
        (await _factory.GetMeStatusAsync(oldSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "sessions ended by the lock stay ended");
    }

    [Fact]
    public async Task OAuthSignIn_LockedOutAccount_IsRefused()
    {
        // Before S20 the sign-in policy read IsActive only, so a Google sign-in walked straight past an
        // Identity lockout that password login honoured.
        var user = await _factory.SeedUserAsync("s20-oauth-lockout");
        var subject = $"s20-google-{Guid.NewGuid():N}";
        await LinkGoogleAsync(user.Id, subject);
        await UpdateIdentityRowAsync(user.Id, u =>
        {
            u.LockoutEnabled = true;
            u.LockoutEnd = DateTimeOffset.UtcNow.AddMinutes(10);
        });

        var location = await OAuthSignInLocationAsync(subject, user.Email);

        location.Should().Contain("#error=ACCOUNT_LOCKED");
        location.Should().NotContain("code=");
    }

    [Fact]
    public async Task OAuthSignIn_DisabledAccount_IsRefused()
    {
        var user = await _factory.SeedUserAsync("s20-oauth-disabled");
        var subject = $"s20-google-{Guid.NewGuid():N}";
        await LinkGoogleAsync(user.Id, subject);
        await UpdateIdentityRowAsync(user.Id, u => u.IsActive = false);

        var location = await OAuthSignInLocationAsync(subject, user.Email);

        location.Should().Contain("#error=ACCOUNT_DISABLED");
        location.Should().NotContain("code=");
    }

    [Fact]
    public async Task MfaCompletion_AccountDisabledAfterThePasswordStep_Is403()
    {
        // The MFA-pending token outlives an admin disable by up to five minutes; completing MFA is a sign-in
        // and must ask the account policy. Before S20 /api/mfa/validate never looked at the account.
        var user = await _factory.SeedUserAsync("s20-mfa-disabled", twoFactorEnabled: true);
        await EnableMfaAsync(user.Id);
        using var device = _factory.CreateDeviceClient();
        var login = await device.PostAsJsonAsync("/api/auth/login",
            new { email = user.Email, password = SessionSecurityCharacterizationFactory.Password });
        var loginRaw = await login.Content.ReadAsStringAsync();
        login.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", loginRaw);
        string mfaToken;
        using (var loginBody = JsonDocument.Parse(loginRaw))
        {
            mfaToken = loginBody.RootElement.GetProperty("data").GetProperty("mfaToken").GetString()!;
        }
        mfaToken.Should().NotBeNullOrEmpty();

        await UpdateIdentityRowAsync(user.Id, u => u.IsActive = false);

        using var validate = new HttpRequestMessage(HttpMethod.Post, "/api/mfa/validate")
        {
            Content = JsonContent.Create(new { code = "123456", rememberDevice = false }),
        };
        validate.Headers.Add("X-MFA-Token", mfaToken);
        var response = await device.SendAsync(validate);
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden, "body: {0}", raw);
        raw.Should().Contain("ACCOUNT_DISABLED");
    }

    // ------------------------------------------------------------------
    // helpers
    // ------------------------------------------------------------------

    private async Task<HttpClient> AdminClientAsync()
    {
        var admin = await _factory.SeedUserAsync("s20-admin", roles: new[] { "Admin" });
        var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, admin.Email);
        device.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        return device;
    }

    /// <summary>Writes the identity row directly — no revocation, no cache invalidation.</summary>
    private async Task UpdateIdentityRowAsync(string userId, Action<ApplicationUser> change)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var user = await db.Users.IgnoreQueryFilters().SingleAsync(u => u.Id == userId);
        change(user);
        await db.SaveChangesAsync();
    }

    private async Task InvalidateAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        scope.ServiceProvider.GetRequiredService<SailNexus.Services.Users.IAccountAccessPolicy>().Invalidate(userId);
        await Task.CompletedTask;
    }

    private async Task<ApplicationUser?> FindIdentityRowAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        return await db.Users.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
    }

    private async Task<int> SoftDeleteAuditCountAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        return await db.AdminAuditLogs.AsNoTracking()
            .CountAsync(a => a.Action == "AdminUserSoftDelete" && a.Details != null && a.Details.Contains(userId));
    }

    private async Task LinkGoogleAsync(string userId, string subject)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        user.Should().NotBeNull();
        var linked = await userManager.AddLoginAsync(user!, new UserLoginInfo(GoogleScheme, subject, GoogleScheme));
        linked.Succeeded.Should().BeTrue(string.Join("; ", linked.Errors.Select(e => e.Description)));
    }

    private async Task EnableMfaAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        identityDb.MfaSetups.Add(new MfaSetup
        {
            UserId = userId,
            EncryptedSecretKey = "s20-not-a-real-secret",
            IsEnabled = true,
            EnabledAt = DateTime.UtcNow.AddDays(-1),
            AuthenticatorType = "TOTP",
        });
        await identityDb.SaveChangesAsync();
    }

    /// <summary>GET /api/auth/oauth/google/signin as the fake external identity; returns the redirect location.</summary>
    private async Task<string> OAuthSignInLocationAsync(string subject, string email)
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });
        using var signin = new HttpRequestMessage(HttpMethod.Get, "/api/auth/oauth/google/signin");
        signin.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, subject);
        signin.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, email);

        var callback = await client.SendAsync(signin);
        callback.StatusCode.Should().Be(HttpStatusCode.Redirect, "body: {0}", await callback.Content.ReadAsStringAsync());
        return callback.Headers.Location!.OriginalString;
    }
}
