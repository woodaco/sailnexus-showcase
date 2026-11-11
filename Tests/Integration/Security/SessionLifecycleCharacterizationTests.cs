using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models;
using SailNexus.Models.Auth;
using SailNexus.Models.Journey;
using SailNexus.Models.Listings;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Security;

/// <summary>
/// Phase 3 characterization of session / token lifecycle (F2), account deactivation and
/// public visibility of non-public data.
///
/// <c>CURRENT_*</c> tests pin today's behaviour. Each carries a comment stating the intended
/// behaviour per docs/history/BAR.md, so the fix slice flips the assertion.
///
/// Revocation stores — what each pin exercises:
/// <list type="bullet">
///   <item><b>JwtRevocationStore</b> is the REAL production class. The factory replaces its
///   Redis-backed <c>ICacheService</c> with the in-memory <c>MockCacheService</c>, which honours
///   Set/Exists/Get with TTL, so the revoked-session (sid) entries and per-user cutoff round-trip for real.</item>
///   <item><b>RefreshTokenStore</b> is the REAL production class over the in-memory
///   <c>IdentityContext</c> (hash, rotate, reuse detection, revoke-all).</item>
///   <item><b>OnTokenValidated</b>: the base factory swaps the default scheme to its
///   <c>TestScheme</c>, which never consults the revocation store. <see cref="SessionSecurityCharacterizationFactory"/>
///   restores the production <c>JwtBearer</c> scheme (Program.cs, incl. its OnTokenValidated
///   sid + cutoff checks) as the default, and every token in these tests is minted by the real
///   <c>/api/auth/login</c> → <c>AuthTokenIssuer</c> path. A 401 here is the production check.</item>
/// </list>
///
/// Runs in-process (in-memory EF, mocked externals) — no docker stack.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class SessionLifecycleCharacterizationTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private readonly SessionSecurityCharacterizationFactory _factory;

    public SessionLifecycleCharacterizationTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    // ============================================================
    // FIND-078 — the actor loses their own session
    // ============================================================

    [Fact]
    public async Task FIXED_RevokeOtherSessions_KeepsTheCallersOwnSession_FIND078()
    {
        // S19: sign-out-others keeps the actor signed in — the caller's refresh token still rotates
        // and its access token stays 200. Before S19 every refresh token of the user was revoked,
        // the caller's included, and the replacement in the envelope was ignored by the SPA.
        var user = await _factory.SeedUserAsync("w2-078-revoke");
        using var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, user.Email);

        device.DefaultRequestHeaders.Authorization = Bearer(session.AccessToken);
        var revoke = await device.PostAsJsonAsync("/api/auth/revoke-other-sessions", new { });
        var raw = await revoke.Content.ReadAsStringAsync();
        revoke.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using (var revokeBody = JsonDocument.Parse(raw))
        {
            revokeBody.RootElement.GetProperty("data").TryGetProperty("refreshToken", out _)
                .Should().BeFalse("the caller's session is untouched, so nothing replaces it (body: {0})", raw);
        }

        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.OK);
        var refresh = await _factory.RefreshAsync(session.RefreshToken);
        refresh.Success.Should().BeTrue("the caller's own refresh token keeps rotating (error: {0})", refresh.ErrorCode);
        (await _factory.GetMeStatusAsync(refresh.AccessToken!)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FIXED_ChangePassword_ReturnsTheCallersNewSession_AndEndsEveryOtherSession_FIND078()
    {
        // S19: change-password ends every session (the caller's old one too) and returns the caller
        // a new token pair in the envelope (SessionTokensDto): the new access token is 200 and its
        // refresh rotates. Before S19 the envelope data was {} and cutoff = now made the caller's
        // next request 401 (and the refresh storm that followed hit 429).
        var user = await _factory.SeedUserAsync("w2-078-changepw");
        using var device = _factory.CreateDeviceClient();
        using var otherDevice = _factory.CreateDeviceClient();
        var other = await _factory.LoginAsync(otherDevice, user.Email);
        var session = await _factory.LoginAsync(device, user.Email);

        device.DefaultRequestHeaders.Authorization = Bearer(session.AccessToken);
        const string newPassword = "W2-Session-NewPass-2026!";
        var change = await device.PostAsJsonAsync("/api/auth/change-password", new
        {
            currentPassword = SessionSecurityCharacterizationFactory.Password,
            newPassword,
            confirmPassword = newPassword,
        });
        var changeRaw = await change.Content.ReadAsStringAsync();
        change.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", changeRaw);
        string newAccess, newRefresh;
        using (var changeBody = JsonDocument.Parse(changeRaw))
        {
            var data = changeBody.RootElement.GetProperty("data");
            newAccess = data.GetProperty("token").GetString()!;
            newRefresh = data.GetProperty("refreshToken").GetString()!;
        }
        newAccess.Should().NotBeNullOrEmpty("body: {0}", changeRaw);
        newRefresh.Should().NotBeNullOrEmpty("body: {0}", changeRaw);

        (await _factory.GetMeStatusAsync(newAccess)).Should().Be(HttpStatusCode.OK,
            "the caller's new access token is valid at once — no cutoff catches it");
        var rotated = await _factory.RefreshAsync(newRefresh);
        rotated.Success.Should().BeTrue("the new session's refresh rotates (error: {0})", rotated.ErrorCode);

        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "the caller's pre-change session ended");
        (await _factory.RefreshAsync(session.RefreshToken)).Success.Should().BeFalse();
        (await _factory.GetMeStatusAsync(other.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "every other device is signed out");
        (await _factory.RefreshAsync(other.RefreshToken)).Success.Should().BeFalse();
    }

    // ============================================================
    // FIND-079 — sign-out-others is session revocation, not an iat cutoff
    // ============================================================

    [Fact]
    public async Task FIXED_RevokeOtherSessions_SessionsIssuedBeforeAndAfterTheCaller_Are401_FIND079()
    {
        // S19: every other session dies — a session C issued BEFORE the caller A and a session B
        // whose tokens were issued AFTER A's (including one minted by refreshing B). Their refresh
        // fails too. A keeps working. Before S19 the cutoff was A.iat - 1s, so B's token survived.
        var user = await _factory.SeedUserAsync("w2-079-cutoff");

        using var deviceC = _factory.CreateDeviceClient();
        var sessionC = await _factory.LoginAsync(deviceC, user.Email);
        await WaitForNextIatSecondAsync();

        using var deviceA = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        await WaitForNextIatSecondAsync();

        using var deviceB = _factory.CreateDeviceClient();
        var sessionB = await _factory.LoginAsync(deviceB, user.Email);
        await WaitForNextIatSecondAsync();
        var laterB = await _factory.RefreshAsync(sessionB.RefreshToken);
        laterB.Success.Should().BeTrue("error: {0}", laterB.ErrorCode);

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var revoke = await deviceA.PostAsJsonAsync("/api/auth/revoke-other-sessions", new { });
        var raw = await revoke.Content.ReadAsStringAsync();
        revoke.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using (var body = JsonDocument.Parse(raw))
        {
            body.RootElement.GetProperty("data").GetProperty("revokedCount").GetInt32().Should().Be(2);
        }

        (await _factory.GetMeStatusAsync(laterB.AccessToken!)).Should().Be(HttpStatusCode.Unauthorized,
            "a token B minted after the caller's is killed by B's revoked sid");
        (await _factory.GetMeStatusAsync(sessionB.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.GetMeStatusAsync(sessionC.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(sessionC.RefreshToken)).Success.Should().BeFalse();

        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.OK,
            "the caller's own access token survives");
        var refreshA = await _factory.RefreshAsync(sessionA.RefreshToken);
        refreshA.Success.Should().BeTrue("error: {0}", refreshA.ErrorCode);
        (await _factory.GetMeStatusAsync(refreshA.AccessToken!)).Should().Be(HttpStatusCode.OK,
            "the caller's newly minted token is valid");
    }

    [Fact]
    public async Task FIXED_RevokeOtherSessions_ReachesASessionWithNoSessionRow_FIND079()
    {
        // The session row is bookkeeping (its write may fail); the session itself is the refresh
        // family + sid. Sign-out-others finds it through the user's live refresh families.
        var user = await _factory.SeedUserAsync("w2-079-rowless");
        using var deviceA = _factory.CreateDeviceClient();
        using var deviceB = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        var sessionB = await _factory.LoginAsync(deviceB, user.Email);
        sessionB.SessionId.Should().NotBeNull();
        await _factory.DeleteSessionRowAsync(sessionB.SessionId!.Value);

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var revoke = await deviceA.PostAsJsonAsync("/api/auth/revoke-other-sessions", new { });
        revoke.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await revoke.Content.ReadAsStringAsync());

        (await _factory.GetMeStatusAsync(sessionB.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(sessionB.RefreshToken)).Success.Should().BeFalse();
        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.OK);
        (await _factory.RefreshAsync(sessionA.RefreshToken)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_RevokeOtherSessions_SidlessAccessTokenFromAnotherDevice_Is401_FIND079()
    {
        // A device signed in before S18 holds an access token with no sid; no sid revocation can
        // reach it. Sign-out-others still sets a cutoff one second before the caller's iat, so that
        // older token is 401 and its refresh family is swept. The caller keeps working.
        var user = await _factory.SeedUserAsync("w2-079-sidless");
        var legacy = await _factory.MintLegacySessionAsync(user.Id);
        await WaitForNextIatSecondAsync();

        using var deviceA = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        (await _factory.GetMeStatusAsync(legacy.AccessToken)).Should().Be(HttpStatusCode.OK, "precondition");

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var revoke = await deviceA.PostAsJsonAsync("/api/auth/revoke-other-sessions", new { });
        revoke.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await revoke.Content.ReadAsStringAsync());

        (await _factory.GetMeStatusAsync(legacy.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "a pre-S18 sid-less access token on another device is cut off by the caller's iat - 1s");
        (await _factory.RefreshAsync(legacy.RefreshToken)).Success.Should().BeFalse();
        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.OK);
        var refreshA = await _factory.RefreshAsync(sessionA.RefreshToken);
        refreshA.Success.Should().BeTrue("error: {0}", refreshA.ErrorCode);
        (await _factory.GetMeStatusAsync(refreshA.AccessToken!)).Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task FIXED_DeleteAllSessions_SidlessAccessTokenFromAnotherDevice_Is401_FIND079()
    {
        // DELETE /api/auth/sessions shares the service call, so it reaches the sid-less token too.
        var user = await _factory.SeedUserAsync("w2-079-sidless-del");
        var legacy = await _factory.MintLegacySessionAsync(user.Id);
        await WaitForNextIatSecondAsync();

        using var deviceA = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var delete = await deviceA.DeleteAsync("/api/auth/sessions");
        delete.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await delete.Content.ReadAsStringAsync());

        (await _factory.GetMeStatusAsync(legacy.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(legacy.RefreshToken)).Success.Should().BeFalse();
        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.OK);
        (await _factory.RefreshAsync(sessionA.RefreshToken)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_RevokeOtherSessions_SidlessCaller_EndsOlderLegacySessions_KeepsItself_FIND079()
    {
        // The caller is itself pre-S18: no sid, no session row, no cookie, so its own refresh family
        // is unknown. Sign-out-others still ends the older legacy session — its access token by the
        // cutoff and its refresh family because its live token predates the cutoff — while the
        // caller's own access token and refresh family (issued with its token) survive.
        var user = await _factory.SeedUserAsync("w2-079-sidless-caller");
        var older = await _factory.MintLegacySessionAsync(user.Id);
        // Two seconds: the older refresh token's fractional IssuedAt must fall at or before the
        // whole-second cutoff (caller iat - 1s).
        await WaitForNextIatSecondAsync();
        await WaitForNextIatSecondAsync();
        var caller = await _factory.MintLegacySessionAsync(user.Id);

        using var device = _factory.CreateDeviceClient();
        device.DefaultRequestHeaders.Authorization = Bearer(caller.AccessToken);
        var revoke = await device.PostAsJsonAsync("/api/auth/revoke-other-sessions", new { });
        revoke.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await revoke.Content.ReadAsStringAsync());

        (await _factory.GetMeStatusAsync(older.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(older.RefreshToken)).Success.Should().BeFalse(
            "the older legacy family is swept even though the caller's own family is unknown");
        (await _factory.GetMeStatusAsync(caller.AccessToken)).Should().Be(HttpStatusCode.OK);
        var refreshed = await _factory.RefreshAsync(caller.RefreshToken);
        refreshed.Success.Should().BeTrue("the caller's own family is newer than the cutoff (error: {0})", refreshed.ErrorCode);
        (await _factory.GetMeStatusAsync(refreshed.AccessToken!)).Should().Be(HttpStatusCode.OK);
    }

    // ============================================================
    // NEW-F2-12 (FIND-098) — logout ends this device only (S18)
    // ============================================================

    [Fact]
    public async Task FIXED_LogoutOnSessionA_SessionBStill200_AndARefreshFails_NEWF212()
    {
        // S18: logout ends THIS session only — A's refresh family and A's sid. Session B stays
        // signed in (access 200, refresh rotates). Before S18 logout revoked every refresh token of
        // the user and set a per-user cutoff = now, so B's access token was 401.
        var user = await _factory.SeedUserAsync("w2-f212-logout");
        using var deviceA = _factory.CreateDeviceClient();
        using var deviceB = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        var sessionB = await _factory.LoginAsync(deviceB, user.Email);

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var logout = await deviceA.PostAsJsonAsync("/api/auth/logout", new { });
        logout.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", await logout.Content.ReadAsStringAsync());

        (await _factory.GetMeStatusAsync(sessionB.AccessToken)).Should().Be(HttpStatusCode.OK,
            "logout on A must not touch session B");
        var refreshB = await _factory.RefreshAsync(sessionB.RefreshToken);
        refreshB.Success.Should().BeTrue("B's refresh token still rotates (error: {0})", refreshB.ErrorCode);

        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "A's own access token dies with its session");
        var refreshA = await _factory.RefreshAsync(sessionA.RefreshToken);
        refreshA.Success.Should().BeFalse("A's refresh family is revoked");
        refreshA.ErrorCode.Should().Be("INVALID_TOKEN");
        (await _factory.IsSessionRowActiveAsync(sessionA.SessionId!.Value)).Should().BeFalse(
            "A's row leaves the session list");
    }

    [Fact]
    public async Task FIXED_LogoutAfterRefresh_KillsTheRefreshedAccessToken_NEWF212()
    {
        // The sid survives refresh rotation: an access token minted by refreshing session A carries
        // A's sid, so logging out (with either token) ends it too.
        var user = await _factory.SeedUserAsync("w2-f212-refreshed");
        using var deviceA = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        var refreshed = await _factory.RefreshAsync(sessionA.RefreshToken);
        refreshed.Success.Should().BeTrue("error: {0}", refreshed.ErrorCode);

        deviceA.DefaultRequestHeaders.Authorization = Bearer(sessionA.AccessToken);
        var logout = await deviceA.PostAsJsonAsync("/api/auth/logout", new { });
        logout.StatusCode.Should().Be(HttpStatusCode.OK);

        (await _factory.GetMeStatusAsync(refreshed.AccessToken!)).Should().Be(HttpStatusCode.Unauthorized,
            "the refreshed token belongs to the logged-out session");
    }

    // ============================================================
    // NEW-F2-13 (FIND-097) — session-list revoke is real (S18)
    // ============================================================

    [Fact]
    public async Task FIXED_DeleteSessionById_DevicesAccessTokenIs401_AndRefreshFails_NEWF213()
    {
        // S18: revoking a session by id revokes that session's refresh family and its sid: the
        // device's access token is 401 and its refresh fails. The revoking device B is untouched.
        // Before S18 only UserSession.IsActive flipped; A's tokens kept working.
        var user = await _factory.SeedUserAsync("w2-f213-revoke");
        using var deviceA = _factory.CreateDeviceClient();
        using var deviceB = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        var sessionB = await _factory.LoginAsync(deviceB, user.Email);
        sessionA.SessionId.Should().NotBeNull("login sets the sn_session_id cookie for device A");

        deviceB.DefaultRequestHeaders.Authorization = Bearer(sessionB.AccessToken);
        var delete = await deviceB.DeleteAsync($"/api/auth/sessions/{sessionA.SessionId}");
        var deleteRaw = await delete.Content.ReadAsStringAsync();
        delete.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", deleteRaw);
        using (var deleteBody = JsonDocument.Parse(deleteRaw))
        {
            deleteBody.RootElement.GetProperty("data").GetProperty("revoked").GetBoolean().Should().BeTrue();
        }
        (await _factory.IsSessionRowActiveAsync(sessionA.SessionId!.Value)).Should().BeFalse(
            "the UserSession row is flipped inactive");

        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "the revoked device's access token is rejected by its revoked sid");
        var refresh = await _factory.RefreshAsync(sessionA.RefreshToken);
        refresh.Success.Should().BeFalse("the revoked device's refresh family is revoked");
        refresh.ErrorCode.Should().Be("INVALID_TOKEN");

        (await _factory.GetMeStatusAsync(sessionB.AccessToken)).Should().Be(HttpStatusCode.OK,
            "the revoking device keeps its session");
    }

    [Fact]
    public async Task FIXED_DeleteSessionById_AnotherUsersSession_Is404_SessionUntouched_NEWF213()
    {
        // S18 / X6: only sessions the caller owns can be revoked, and the refusal is an HTTP 404
        // (it was HTTP 200 with a success:false NOT_FOUND envelope). The owner's session keeps working.
        var owner = await _factory.SeedUserAsync("w2-f213-owner");
        var other = await _factory.SeedUserAsync("w2-f213-other");
        using var ownerDevice = _factory.CreateDeviceClient();
        using var otherDevice = _factory.CreateDeviceClient();
        var ownerSession = await _factory.LoginAsync(ownerDevice, owner.Email);
        var otherSession = await _factory.LoginAsync(otherDevice, other.Email);
        ownerSession.SessionId.Should().NotBeNull();

        otherDevice.DefaultRequestHeaders.Authorization = Bearer(otherSession.AccessToken);
        var delete = await otherDevice.DeleteAsync($"/api/auth/sessions/{ownerSession.SessionId}");
        var raw = await delete.Content.ReadAsStringAsync();

        delete.StatusCode.Should().Be(HttpStatusCode.NotFound, "body: {0}", raw);
        using (var body = JsonDocument.Parse(raw))
        {
            body.RootElement.GetProperty("success").GetBoolean().Should().BeFalse();
            body.RootElement.GetProperty("error").GetProperty("code").GetString().Should().Be("NOT_FOUND");
        }
        (await _factory.IsSessionRowActiveAsync(ownerSession.SessionId!.Value)).Should().BeTrue(
            "another user cannot revoke the owner's session");
        (await _factory.GetMeStatusAsync(ownerSession.AccessToken)).Should().Be(HttpStatusCode.OK);
        (await _factory.RefreshAsync(ownerSession.RefreshToken)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_DeleteAllSessions_RevokesOtherDevices_KeepsCaller_NEWF213()
    {
        // DELETE /api/auth/sessions (the session list's "revoke all others") is real too: every
        // other device's access token is 401 and its refresh fails; the caller keeps its session.
        var user = await _factory.SeedUserAsync("w2-f213-all");
        using var deviceA = _factory.CreateDeviceClient();
        using var deviceB = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        var sessionB = await _factory.LoginAsync(deviceB, user.Email);

        deviceB.DefaultRequestHeaders.Authorization = Bearer(sessionB.AccessToken);
        var delete = await deviceB.DeleteAsync("/api/auth/sessions");
        var raw = await delete.Content.ReadAsStringAsync();
        delete.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);
        using (var body = JsonDocument.Parse(raw))
        {
            body.RootElement.GetProperty("data").GetProperty("revokedCount").GetInt32().Should().Be(1);
        }

        (await _factory.GetMeStatusAsync(sessionA.AccessToken)).Should().Be(HttpStatusCode.Unauthorized);
        (await _factory.RefreshAsync(sessionA.RefreshToken)).Success.Should().BeFalse();
        (await _factory.GetMeStatusAsync(sessionB.AccessToken)).Should().Be(HttpStatusCode.OK);
        (await _factory.RefreshAsync(sessionB.RefreshToken)).Success.Should().BeTrue();
    }

    [Fact]
    public async Task FIXED_SessionList_MarksTheCallersSessionCurrent_BySid_NEWF213()
    {
        // The list marks the caller's row by the token's sid, even from a client with no session cookie.
        var user = await _factory.SeedUserAsync("w2-f213-list");
        using var deviceA = _factory.CreateDeviceClient();
        using var deviceB = _factory.CreateDeviceClient();
        var sessionA = await _factory.LoginAsync(deviceA, user.Email);
        await _factory.LoginAsync(deviceB, user.Email);

        using var cookieless = _factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/sessions");
        request.Headers.Authorization = Bearer(sessionA.AccessToken);
        using var response = await cookieless.SendAsync(request);
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var items = body.RootElement.GetProperty("data").GetProperty("items").EnumerateArray().ToList();
        items.Should().HaveCount(2);
        var current = items.Where(i => i.GetProperty("isCurrent").GetBoolean()).ToList();
        current.Should().ContainSingle();
        current[0].GetProperty("id").GetGuid().Should().Be(sessionA.SessionId!.Value);
    }

    // ============================================================
    // FIND-080 — deactivation does not end access
    // ============================================================

    [Fact]
    public async Task FIXED_SelfDeleteAccount_EndsAccessEverywhere_FIND080()
    {
        // S20 / FIND-080: self-delete deactivates the ApplicationUser (the one account-state truth) and ends
        // every session. Before S20, DELETE /api/auth/account flipped only the domain User.IsActive, which no
        // sign-in path reads, so the password still signed in (and reached the MFA challenge).
        var user = await _factory.SeedUserAsync("w2-080-selfdelete");
        using var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, user.Email);
        using var otherDevice = _factory.CreateDeviceClient();
        var otherSession = await _factory.LoginAsync(otherDevice, user.Email);

        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/auth/account")
        {
            Content = JsonContent.Create(new { confirmationText = "DELETE" }),
        };
        request.Headers.Authorization = Bearer(session.AccessToken);
        var delete = await device.SendAsync(request);
        var deleteRaw = await delete.Content.ReadAsStringAsync();
        delete.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", deleteRaw);
        using (var deleteBody = JsonDocument.Parse(deleteRaw))
        {
            deleteBody.RootElement.GetProperty("success").GetBoolean().Should().BeTrue("body: {0}", deleteRaw);
        }

        (await _factory.IsIdentityUserActiveAsync(user.Id)).Should().BeFalse("self-delete deactivates the ApplicationUser");

        using var freshDevice = _factory.CreateDeviceClient();
        var relogin = await freshDevice.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = SessionSecurityCharacterizationFactory.Password });
        var reloginRaw = await relogin.Content.ReadAsStringAsync();
        relogin.StatusCode.Should().Be(HttpStatusCode.Unauthorized, "body: {0}", reloginRaw);
        reloginRaw.Should().Contain("ACCOUNT_DISABLED");

        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.Unauthorized, "the caller's token dies");
        (await _factory.GetMeStatusAsync(otherSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized, "every other device's token dies");
        (await _factory.RefreshAsync(otherSession.RefreshToken)).Success.Should().BeFalse("no refresh token survives");
    }

    [Fact]
    public async Task FIXED_AdminSoftDelete_ExistingAccessTokenIs401_FIND080()
    {
        // S20 / FIND-080: admin soft delete ends every session (row, family, sid) and the account check in
        // OnTokenValidated refuses the tombstoned user, so the live access token is 401 on the next request.
        // Before S20 only refresh tokens were revoked and the access token stayed 200.
        var user = await _factory.SeedUserAsync("w2-080-adminsoftdelete");
        using var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, user.Email);
        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.OK, "a live session before the delete");

        await _factory.AdminSoftDeleteAsync(user.Id);

        (await _factory.IsIdentityUserActiveAsync(user.Id)).Should().BeFalse("the soft-delete really landed");
        (await _factory.GetMeStatusAsync(session.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "admin delete ends the live access token");

        var refresh = await _factory.RefreshAsync(session.RefreshToken);
        refresh.Success.Should().BeFalse("refresh tokens are revoked by admin soft-delete");
    }

    [Fact]
    public async Task FIXED_AdminLockUser_ExistingAccessTokenIs401_AndRefreshFails_FIND080()
    {
        // S20 / FIND-080: POST /api/user/{id}/lock ends access everywhere — every session of the target is
        // revoked and the account check refuses the inactive user. Before S20 the lock wrote IsActive=false and
        // LockoutEnd=max only: the access token stayed 200 and the refresh token still rotated.
        var target = await _factory.SeedUserAsync("w2-080-locktarget");
        using var targetDevice = _factory.CreateDeviceClient();
        var targetSession = await _factory.LoginAsync(targetDevice, target.Email);
        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.OK, "a live session before the lock");

        // The admin client authenticates through the restored JwtBearer default, so it needs a real token:
        // a seeded Admin-role user logging in through /api/auth/login (base-factory TestScheme clients would not validate).
        var admin = await _factory.SeedUserAsync("w2-080-lockadmin", roles: new[] { "Admin" });
        using var adminDevice = _factory.CreateDeviceClient();
        var adminSession = await _factory.LoginAsync(adminDevice, admin.Email);
        adminDevice.DefaultRequestHeaders.Authorization = Bearer(adminSession.AccessToken);

        var lockResponse = await adminDevice.PostAsJsonAsync($"/api/user/{target.Id}/lock", new { });
        var lockRaw = await lockResponse.Content.ReadAsStringAsync();
        lockResponse.StatusCode.Should().Be(HttpStatusCode.OK, "the admin lock must go through (body: {0})", lockRaw);

        (await _factory.IsIdentityUserActiveAsync(target.Id)).Should().BeFalse("the lock landed: IsActive=false");
        (await _factory.IsIdentityUserLockedOutAsync(target.Id)).Should().BeTrue("the lock landed: LockoutEnd in the future");

        (await _factory.GetMeStatusAsync(targetSession.AccessToken)).Should().Be(HttpStatusCode.Unauthorized,
            "admin lock ends the live access token");

        var refresh = await _factory.RefreshAsync(targetSession.RefreshToken);
        refresh.Success.Should().BeFalse("a locked user's refresh token no longer rotates");
        refresh.AccessToken.Should().BeNullOrEmpty("the locked user is handed no fresh access token");
    }

    [Fact]
    public async Task FIXED_ShareLinkOfSoftDeletedOwner_Is404_FIND080()
    {
        // S20 / FIND-080: a public voyage share link of a deactivated or deleted owner is 404.
        // Before S20 GetByTokenAsync checked only token + ExpiresAt, never the owner's state → 200.
        var owner = await _factory.SeedUserAsync("w2-080-shareowner");
        var token = await _factory.CreateSnapshotRowAsync(owner.Id);

        using var anon = _factory.CreateClient();
        (await anon.GetAsync($"/api/journey/public/{token}")).StatusCode.Should().Be(HttpStatusCode.OK,
            "the link serves while the owner is active");

        await _factory.AdminSoftDeleteAsync(owner.Id);
        (await _factory.IsIdentityUserActiveAsync(owner.Id)).Should().BeFalse();

        var response = await anon.GetAsync($"/api/journey/public/{token}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound,
            "the share link of a soft-deleted owner stops serving (body: {0})", await response.Content.ReadAsStringAsync());
    }

    // ============================================================
    // FIND-085 — non-public listings are not public (fixed in S22)
    // ============================================================

    [Theory]
    [InlineData("Pending")]
    [InlineData("Rejected")]
    public async Task FIXED_AnonymousListingDetail_NonApprovedUserSubmission_Returns404_FIND085(string submissionStatus)
    {
        // FIND-085 FIXED (S22): GET /api/listings/{id} applies ListingVisibility.VisibleTo(caller). A
        // Pending/Rejected user submission is 404 to an anonymous caller — the same answer as an unknown id.
        // (Owner / other-user / moderator and the search surfaces are pinned in ListingVisibilityTests.)
        var listingId = await _factory.SeedListingAsync($"W2 FIND-085 {submissionStatus} submission", submissionStatus);

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/listings/{listingId}");
        var raw = await response.Content.ReadAsStringAsync();

        response.StatusCode.Should().Be(HttpStatusCode.NotFound, "a {0} submission is not public (body: {1})", submissionStatus, raw);
        raw.Should().NotContain($"W2 FIND-085 {submissionStatus} submission");
    }

    // ============================================================
    // FIND-086 — share snapshot carries no private activity text (fixed in S22)
    // ============================================================

    [Fact]
    public async Task FIXED_AnonymousShareSnapshot_CarriesNoFinancingTextOrListingTitle_FIND086()
    {
        // FIND-086 FIXED (S22): the public snapshot builds per-event-type public titles from structured
        // fields (VoyageSnapshotPublicText). The FinancingInquiryCollector's private Title ("Provisioning
        // requested for <listing title>") and Subtitle ("$<monthly>/mo estimate · <n>yr term") never reach
        // the anonymous payload; the event keeps only a fixed phrase and the neutral "{Year} {Make} {Model}".
        const string listingTitle = "W2 FIND-086 Private Broker Listing Title";
        var owner = await _factory.SeedUserAsync("w2-086-financing");
        var listingId = await _factory.SeedListingAsync(listingTitle, "Approved");
        await _factory.SeedFinancingInquiryAsync(owner.DomainUserId, listingId, monthlyPayment: 1234m, loanTermMonths: 120);

        using var device = _factory.CreateDeviceClient();
        var session = await _factory.LoginAsync(device, owner.Email);
        device.DefaultRequestHeaders.Authorization = Bearer(session.AccessToken);
        var share = await device.PostAsJsonAsync("/api/journey/share", new { displayName = "W2 Sailor" });
        var shareRaw = await share.Content.ReadAsStringAsync();
        share.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", shareRaw);
        string token;
        using (var shareBody = JsonDocument.Parse(shareRaw))
        {
            token = shareBody.RootElement.GetProperty("data").GetProperty("token").GetString()!;
        }

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/journey/public/{token}");
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "body: {0}", raw);

        using var body = JsonDocument.Parse(raw);
        var financing = body.RootElement.GetProperty("data").GetProperty("significantEvents")
            .EnumerateArray()
            .Where(e => e.GetProperty("id").GetString()?.StartsWith("financing:", StringComparison.Ordinal) == true)
            .ToList();
        financing.Should().ContainSingle("the financing inquiry reaches the anonymous payload (body: {0})", raw);

        var title = financing[0].GetProperty("title").GetString();
        var subtitle = financing[0].GetProperty("subtitle").GetString();
        title.Should().Be("Explored financing", "the public title is the fixed phrase for the event type");
        subtitle.Should().Be("1999 Hallberg-Rassy 42", "the subtitle is the neutral label from structured fields");

        // Nowhere in the anonymous payload: the listing title, the monthly estimate or the loan term.
        raw.Should().NotContain(listingTitle);
        raw.Should().NotContain("Provisioning requested");
        raw.Should().NotContain("/mo");
        raw.Should().NotContain("yr term");
        raw.Should().NotContain("1,234").And.NotContain("$");
    }

    // ============================================================
    // Helpers
    // ============================================================

    private static AuthenticationHeaderValue Bearer(string token) => new("Bearer", token);

    private static async Task<JsonDocument> ReadJsonAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync());

    /// <summary>
    /// JWT iat and the revocation cutoff are unix seconds. Waiting past the next second boundary makes
    /// "issued after" / "issued before" strict rather than a same-second coincidence.
    /// </summary>
    private static Task WaitForNextIatSecondAsync() => Task.Delay(TimeSpan.FromMilliseconds(1100));
}

/// <summary>
/// Factory for the W2 session/OAuth characterization tests.
/// <list type="number">
///   <item>Restores the production JwtBearer scheme (with Program.cs's OnTokenValidated revocation checks)
///   as the default authenticate/challenge scheme, replacing the base factory's TestScheme.</item>
///   <item>Registers a fake external scheme under the Google scheme name
///   (<see cref="GoogleDefaults.AuthenticationScheme"/>, the name <c>AuthOAuthController</c> maps "google" to).
///   It authenticates only when the request carries <see cref="FakeGoogleExternalAuthHandler.SubjectHeader"/>,
///   standing in for the external cookie a real Google round-trip would leave behind.</item>
/// </list>
/// </summary>
public sealed class SessionSecurityCharacterizationFactory : TestWebApplicationFactory
{
    public const string Password = "W2-Session-Pass-2026!";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, FakeGoogleExternalAuthHandler>(GoogleDefaults.AuthenticationScheme, _ => { });

            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
            });
        });
    }

    public sealed record SeededUser(string Id, string Email, int DomainUserId);

    public sealed record LoginSession(string AccessToken, string RefreshToken, Guid? SessionId);

    public sealed record RefreshOutcome(bool Success, string? ErrorCode, string? AccessToken);

    /// <summary>A browser-like device: its own cookie jar plus a valid CSRF double-submit pair.</summary>
    public HttpClient CreateDeviceClient()
    {
        var client = CreateClient();
        var csrf = CsrfDoubleSubmit.GenerateToken();
        client.DefaultRequestHeaders.Add("Cookie", $"XSRF-TOKEN={csrf}");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", csrf);
        return client;
    }

    /// <summary>Creates an Identity user with a real password (and, by default, a domain User row).</summary>
    public async Task<SeededUser> SeedUserAsync(
        string prefix,
        bool emailConfirmed = true,
        bool twoFactorEnabled = false,
        bool withDomainUser = true,
        string[]? roles = null)
    {
        var email = $"{prefix}-{Guid.NewGuid():N}@test.local";
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in roles ?? Array.Empty<string>())
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                (await roleManager.CreateAsync(new IdentityRole(role))).Succeeded.Should().BeTrue($"role {role} is created");
            }
        }
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = emailConfirmed,
            TwoFactorEnabled = twoFactorEnabled,
            IsActive = true,
            CreatedAt = DateTime.UtcNow,
        };
        var created = await userManager.CreateAsync(user, Password);
        created.Succeeded.Should().BeTrue(string.Join("; ", created.Errors.Select(e => e.Description)));
        if (roles is { Length: > 0 })
        {
            var added = await userManager.AddToRolesAsync(user, roles);
            added.Succeeded.Should().BeTrue(string.Join("; ", added.Errors.Select(e => e.Description)));
        }

        var domainUserId = 0;
        if (withDomainUser)
        {
            var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
            var domainUser = new User
            {
                AspNetUserId = user.Id,
                Email = email,
                DisplayName = email,
                IsActive = true,
                CreatedDate = DateTime.UtcNow,
            };
            db.Users.Add(domainUser);
            await db.SaveChangesAsync();
            domainUserId = domainUser.Id;
        }

        return new SeededUser(user.Id, email, domainUserId);
    }

    /// <summary>POST /api/auth/login on the given device; asserts full tokens were issued.</summary>
    public async Task<LoginSession> LoginAsync(HttpClient device, string email)
    {
        var response = await device.PostAsJsonAsync("/api/auth/login", new { email, password = Password });
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "login must succeed (body: {0})", raw);

        using var body = JsonDocument.Parse(raw);
        var data = body.RootElement.GetProperty("data");
        var access = data.GetProperty("token").GetString();
        var refresh = data.GetProperty("refreshToken").GetString();
        access.Should().NotBeNullOrEmpty("login must return an access token (body: {0})", raw);
        refresh.Should().NotBeNullOrEmpty("login must return a refresh token (body: {0})", raw);

        Guid? sessionId = null;
        if (response.Headers.TryGetValues("Set-Cookie", out var cookies))
        {
            foreach (var cookie in cookies)
            {
                const string prefix = "sn_session_id=";
                if (!cookie.StartsWith(prefix, StringComparison.Ordinal)) continue;
                var value = cookie[prefix.Length..].Split(';')[0];
                if (Guid.TryParse(value, out var parsed)) sessionId = parsed;
            }
        }

        return new LoginSession(access!, refresh!, sessionId);
    }

    /// <summary>
    /// A session as it looked before S18: an access token with NO sid claim and a refresh family
    /// with no session row, minted directly by the real token services.
    /// </summary>
    public async Task<LoginSession> MintLegacySessionAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
        var refreshStore = scope.ServiceProvider.GetRequiredService<IRefreshTokenStore>();
        var user = await userManager.FindByIdAsync(userId);
        user.Should().NotBeNull();
        var roles = await userManager.GetRolesAsync(user!);
        var refresh = await refreshStore.IssueAsync(userId, TimeSpan.FromDays(7));
        var access = await jwt.GenerateAccessTokenAsync(user!, roles, rememberMe: false, sessionId: null);
        return new LoginSession(access, refresh.RawToken, null);
    }

    /// <summary>GET /api/auth/me with only the given bearer token, from a cookie-less client.</summary>
    public async Task<HttpStatusCode> GetMeStatusAsync(string accessToken)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/me");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    /// <summary>POST /api/auth/refresh-token with the given raw refresh token.</summary>
    public async Task<RefreshOutcome> RefreshAsync(string refreshToken)
    {
        using var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        var response = await client.PostAsJsonAsync("/api/auth/refresh-token", new { refreshToken });
        var raw = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, "refresh-token answers with a 200 envelope (body: {0})", raw);

        using var body = JsonDocument.Parse(raw);
        var root = body.RootElement;
        var success = root.GetProperty("success").GetBoolean();
        string? errorCode = null;
        if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
        {
            errorCode = error.GetProperty("code").GetString();
        }
        string? access = null;
        if (success && root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object)
        {
            access = data.GetProperty("token").GetString();
        }
        return new RefreshOutcome(success, errorCode, access);
    }

    /// <summary>Deletes a UserSessions row (a session whose bookkeeping row was never written).</summary>
    public async Task DeleteSessionRowAsync(Guid sessionRowId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var row = await db.UserSessions.SingleAsync(s => s.Id == sessionRowId);
        db.UserSessions.Remove(row);
        await db.SaveChangesAsync();
    }

    public async Task<bool> IsSessionRowActiveAsync(Guid sessionId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        return await db.UserSessions.AsNoTracking().Where(s => s.Id == sessionId).Select(s => s.IsActive).SingleAsync();
    }

    /// <summary>
    /// Reads ApplicationUser.IsActive straight from IdentityContext. IgnoreQueryFilters is required: the
    /// context's global <c>!IsDeleted</c> filter hides soft-deleted users from UserManager lookups.
    /// </summary>
    public async Task<bool> IsIdentityUserActiveAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var user = await identityDb.Users.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
        user.Should().NotBeNull("the identity row exists (soft-deleted rows included)");
        return user!.IsActive;
    }

    public async Task<bool> IsIdentityUserLockedOutAsync(string userId)
    {
        using var scope = Services.CreateScope();
        var identityDb = scope.ServiceProvider.GetRequiredService<IdentityContext>();
        var user = await identityDb.Users.IgnoreQueryFilters().AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId);
        user.Should().NotBeNull();
        return user!.LockoutEnd is { } end && end > DateTimeOffset.UtcNow;
    }

    public async Task AdminSoftDeleteAsync(string targetUserId)
    {
        using var scope = Services.CreateScope();
        var admin = scope.ServiceProvider.GetRequiredService<IUserAdminService>();
        await admin.SoftDeleteUserAsync(targetUserId, "admin-user-id", "admin@test.com", ipAddress: null, userAgent: null);
    }

    public async Task<string> CreateSnapshotRowAsync(string aspNetUserId)
    {
        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")[..16];
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        db.VoyageSnapshots.Add(new VoyageSnapshot
        {
            Token = token,
            AspNetUserId = aspNetUserId,
            DisplayName = "W2",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            ExpiresAt = DateTime.UtcNow.AddDays(30),
            ViewCount = 0,
            PayloadJson = """{"displayName":"W2","publishedAt":"2026-01-01T00:00:00Z","currentStage":0,"currentStageName":"Dreaming","totalEvents":0,"portsVisited":0,"totalNauticalMiles":0,"daysAtSea":0,"voyageDayCount":1,"significantEvents":[],"topBoats":[],"stages":[],"milestones":[],"callouts":[]}"""
        });
        await db.SaveChangesAsync();
        return token;
    }

    public async Task<int> SeedListingAsync(string title, string submissionStatus, int? submittedByUserId = null, string make = "Hallberg-Rassy")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        var listing = new BoatListing
        {
            Title = title,
            SourceUrl = $"https://example.com/w2/{Guid.NewGuid():N}",
            Source = "UserSubmission",
            Make = make,
            Model = "42",
            Year = 1999,
            Price = 250000m,
            SubmissionStatus = submissionStatus,
            IsUserSubmitted = submittedByUserId.HasValue,
            SubmittedByUserId = submittedByUserId,
        };
        db.BoatListings.Add(listing);
        await db.SaveChangesAsync();
        return listing.Id;
    }

    public async Task SeedFinancingInquiryAsync(int domainUserId, int listingId, decimal monthlyPayment, int loanTermMonths)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        db.FinancingInquiries.Add(new FinancingInquiry
        {
            UserId = domainUserId,
            BoatListingId = listingId,
            ContactName = "W2 Sailor",
            ContactEmail = "w2-financing@test.local",
            BoatPrice = 250000m,
            DownPaymentPercent = 20m,
            LoanTermMonths = loanTermMonths,
            CreditScoreRange = "Good",
            EstimatedMonthlyPayment = monthlyPayment,
            EstimatedAPR = 7.5m,
            RequestDate = DateTime.UtcNow.AddDays(-1),
        });
        await db.SaveChangesAsync();
    }
}

/// <summary>
/// Stand-in for a Google round trip. Authenticates as provider subject <see cref="SubjectHeader"/> (email
/// <see cref="EmailHeader"/>) when the headers are present; otherwise returns NoResult, exactly like a missing
/// external cookie.
///
/// Like the real OAuth handler, a challenge protects the <see cref="AuthenticationProperties"/> into an opaque
/// <c>state</c> (ASP.NET data protection) and redirects to the "provider" with it. Sending that state back in
/// <see cref="StateHeader"/> stands in for the provider's redirect: the handler unprotects it and returns the
/// original properties (Items included) with the ticket; a tampered state fails authentication.
/// </summary>
public sealed class FakeGoogleExternalAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SubjectHeader = "X-W2-Fake-Google-Subject";
    public const string EmailHeader = "X-W2-Fake-Google-Email";
    public const string StateHeader = "X-W2-Fake-Google-State";
    public const string AuthorizeEndpoint = "https://accounts.fake-google.test/o/oauth2/auth";

    public FakeGoogleExternalAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    private PropertiesDataFormat StateFormat =>
        new(Context.RequestServices.GetRequiredService<IDataProtectionProvider>()
            .CreateProtector(nameof(FakeGoogleExternalAuthHandler), Scheme.Name, "state"));

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        var state = StateFormat.Protect(properties);
        Response.Redirect($"{AuthorizeEndpoint}?state={Uri.EscapeDataString(state)}");
        return Task.CompletedTask;
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var subject = Request.Headers[SubjectHeader].FirstOrDefault();
        if (string.IsNullOrEmpty(subject))
        {
            return Task.FromResult(AuthenticateResult.NoResult());
        }

        AuthenticationProperties? properties = null;
        var state = Request.Headers[StateHeader].FirstOrDefault();
        if (!string.IsNullOrEmpty(state))
        {
            properties = StateFormat.Unprotect(state);
            if (properties is null)
            {
                return Task.FromResult(AuthenticateResult.Fail("The oauth state was missing or invalid."));
            }
        }

        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, subject) };
        var email = Request.Headers[EmailHeader].FirstOrDefault();
        if (!string.IsNullOrEmpty(email))
        {
            claims.Add(new Claim(ClaimTypes.Email, email));
        }

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), properties, Scheme.Name);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
