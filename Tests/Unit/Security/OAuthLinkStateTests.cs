using System.Net;
using System.Net.Http.Headers;
using System.Web;
using FluentAssertions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using SailNexus.Tests.Integration.Mocks;
using SailNexus.Tests.Integration.Security;
using Xunit;

namespace SailNexus.Tests.Unit.Security;

/// <summary>
/// S13 / BAR FIND-069: an OAuth account link can only target the user who started it.
///
/// HTTP tests drive the real <c>AuthOAuthController</c>, the real <see cref="OAuthLinkStateStore"/> (over the
/// in-memory <see cref="MockCacheService"/>) and real Identity, with <see cref="FakeGoogleExternalAuthHandler"/>
/// standing in for Google: <c>link-challenge</c> protects its AuthenticationProperties into an opaque state the
/// way the real OAuth handler does, and the test hands that state back as the provider's redirect would.
/// A "browser" is a cookie-less client plus the binding cookie the test chooses to send.
/// </summary>
[Collection("IntegrationSerial")]
public sealed class OAuthLinkStateTests : IClassFixture<SessionSecurityCharacterizationFactory>, IAsyncLifetime
{
    private const string GoogleScheme = "Google";

    private readonly SessionSecurityCharacterizationFactory _factory;

    public OAuthLinkStateTests(SessionSecurityCharacterizationFactory factory)
    {
        _factory = factory;
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync() => Task.CompletedTask;

    private sealed record LinkStart(string State, string BindingCookie, string ChallengeLocation);

    // ------------------------------------------------------------------
    // (d) happy path
    // ------------------------------------------------------------------

    [Fact]
    public async Task HappyPath_LinksProviderLoginToTheUserWhoStartedTheLink()
    {
        var alice = await _factory.SeedUserAsync("s13-alice");
        var aliceToken = await LoginAsync(alice.Email);
        var subject = NewSubject("alice");

        var start = await StartLinkAsync(aliceToken, returnTo: "/app/settings?section=security");

        start.ChallengeLocation.Should().StartWith(FakeGoogleExternalAuthHandler.AuthorizeEndpoint);
        start.ChallengeLocation.Should().NotContain(alice.Id, "the user id never travels in the URL");

        var response = await CallbackAsync(start.State, start.BindingCookie, subject);

        var location = RedirectLocation(response);
        location.Should().Contain("#linked=Google");
        HttpUtility.ParseQueryString(location[(location.IndexOf('#') + 1)..])["return_to"]
            .Should().Be("/app/settings?section=security", "returnTo rides in the protected state");
        (await FindUserIdByLoginAsync(subject)).Should().Be(alice.Id);

        response.Headers.GetValues("Set-Cookie")
            .Should().Contain(c => c.StartsWith("sn_oauth_link=;", StringComparison.Ordinal),
                "the callback clears the browser binding");
    }

    [Fact]
    public async Task Challenge_SetsHttpOnlyLaxBindingCookie_ScopedToOAuthPaths()
    {
        var user = await _factory.SeedUserAsync("s13-cookie");
        var token = await LoginAsync(user.Email);

        using var client = NoRedirectClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/oauth/google/link-challenge?returnTo=/app/profile");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        var cookie = response.Headers.GetValues("Set-Cookie").Single(c => c.StartsWith("sn_oauth_link=", StringComparison.Ordinal));
        cookie.Should().ContainEquivalentOf("httponly");
        cookie.Should().ContainEquivalentOf("samesite=lax");
        cookie.Should().ContainEquivalentOf("path=/api/auth/oauth");
    }

    [Fact]
    public async Task Challenge_Anonymous_Is401_AndMintsNothing()
    {
        using var client = NoRedirectClient();
        using var response = await client.GetAsync("/api/auth/oauth/google/link-challenge");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        response.Headers.TryGetValues("Set-Cookie", out var cookies);
        (cookies ?? []).Should().NotContain(c => c.StartsWith("sn_oauth_link=", StringComparison.Ordinal));
    }

    // ------------------------------------------------------------------
    // (a) tampered userId
    // ------------------------------------------------------------------

    [Fact]
    public async Task TamperedUserId_WithoutState_LinksNothing_AndRedirectsWithErrorCode()
    {
        var victim = await _factory.SeedUserAsync("s13-victim-a");
        var attackerSubject = NewSubject("attacker-a");

        using var client = NoRedirectClient();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"/api/auth/oauth/google/link-callback?userId={Uri.EscapeDataString(victim.Id)}");
        request.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, attackerSubject);
        request.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, "attacker@evil.test");
        using var response = await client.SendAsync(request);

        AssertLinkError(response, "link_state_invalid");
        (await FindUserIdByLoginAsync(attackerSubject)).Should().BeNull();
    }

    [Fact]
    public async Task TamperedUserId_OnTheAttackersOwnValidState_IsIgnored_VictimGetsNothing()
    {
        var attacker = await _factory.SeedUserAsync("s13-attacker");
        var victim = await _factory.SeedUserAsync("s13-victim-b");
        var attackerToken = await LoginAsync(attacker.Email);
        var attackerSubject = NewSubject("attacker-b");

        var start = await StartLinkAsync(attackerToken);
        using var response = await CallbackAsync(start.State, start.BindingCookie, attackerSubject,
            extraQuery: $"&userId={Uri.EscapeDataString(victim.Id)}");

        RedirectLocation(response).Should().Contain("#linked=Google");
        (await FindUserIdByLoginAsync(attackerSubject)).Should().Be(attacker.Id,
            "the target comes from the state, never from the query");
        (await GetLoginCountAsync(victim.Id)).Should().Be(0);
    }

    [Fact]
    public async Task TamperedState_FailsAuthentication_LinksNothing()
    {
        var user = await _factory.SeedUserAsync("s13-tamper");
        var token = await LoginAsync(user.Email);
        var subject = NewSubject("tamper");
        var start = await StartLinkAsync(token);

        var tampered = start.State[..^4] + (start.State.EndsWith("AAAA", StringComparison.Ordinal) ? "BBBB" : "AAAA");
        using var response = await CallbackAsync(tampered, start.BindingCookie, subject);

        AssertLinkError(response, "oauth_failed");
        (await FindUserIdByLoginAsync(subject)).Should().BeNull();
    }

    // ------------------------------------------------------------------
    // (b) replay
    // ------------------------------------------------------------------

    [Fact]
    public async Task ReplayedState_IsRefused()
    {
        var user = await _factory.SeedUserAsync("s13-replay");
        var token = await LoginAsync(user.Email);
        var start = await StartLinkAsync(token);

        using (var first = await CallbackAsync(start.State, start.BindingCookie, NewSubject("replay-1")))
        {
            RedirectLocation(first).Should().Contain("#linked=Google");
        }

        var secondSubject = NewSubject("replay-2");
        using var replay = await CallbackAsync(start.State, start.BindingCookie, secondSubject);

        AssertLinkError(replay, "link_state_invalid");
        (await FindUserIdByLoginAsync(secondSubject)).Should().BeNull();
        (await GetLoginCountAsync(user.Id)).Should().Be(1);
    }

    [Fact]
    public async Task FailedPresentation_BurnsTheState()
    {
        var user = await _factory.SeedUserAsync("s13-burn");
        var token = await LoginAsync(user.Email);
        var start = await StartLinkAsync(token);

        using (var wrongBrowser = await CallbackAsync(start.State, bindingCookie: null, NewSubject("burn-1")))
        {
            AssertLinkError(wrongBrowser, "link_state_invalid");
        }

        var subject = NewSubject("burn-2");
        using var retry = await CallbackAsync(start.State, start.BindingCookie, subject);

        AssertLinkError(retry, "link_state_invalid");
        (await FindUserIdByLoginAsync(subject)).Should().BeNull();
    }

    // ------------------------------------------------------------------
    // (c) state minted for A, presented in B's browser
    // ------------------------------------------------------------------

    [Fact]
    public async Task StateMintedForA_InBsBrowser_LinksNothing()
    {
        var alice = await _factory.SeedUserAsync("s13-alice-c");
        var bob = await _factory.SeedUserAsync("s13-bob-c");
        var aliceStart = await StartLinkAsync(await LoginAsync(alice.Email));
        var bobStart = await StartLinkAsync(await LoginAsync(bob.Email));
        var subject = NewSubject("cross-browser");

        // Bob's browser carries Bob's own binding cookie, not Alice's.
        using var response = await CallbackAsync(aliceStart.State, bobStart.BindingCookie, subject);

        AssertLinkError(response, "link_state_invalid");
        (await FindUserIdByLoginAsync(subject)).Should().BeNull();
        (await GetLoginCountAsync(alice.Id)).Should().Be(0);
        (await GetLoginCountAsync(bob.Id)).Should().Be(0);
    }

    [Fact]
    public async Task StateMintedForA_PresentedWithBsBearer_LinksNothing()
    {
        var alice = await _factory.SeedUserAsync("s13-alice-c2");
        var bob = await _factory.SeedUserAsync("s13-bob-c2");
        var aliceStart = await StartLinkAsync(await LoginAsync(alice.Email));
        var bobToken = await LoginAsync(bob.Email);
        var subject = NewSubject("cross-caller");

        using var response = await CallbackAsync(aliceStart.State, aliceStart.BindingCookie, subject, bearer: bobToken);

        AssertLinkError(response, "link_state_invalid");
        (await FindUserIdByLoginAsync(subject)).Should().BeNull();
    }

    [Fact]
    public async Task ProviderLoginOwnedByAnotherUser_IsNotStolen()
    {
        var owner = await _factory.SeedUserAsync("s13-owner");
        var other = await _factory.SeedUserAsync("s13-other");
        var subject = NewSubject("owned");
        var ownerStart = await StartLinkAsync(await LoginAsync(owner.Email));
        using (var ownerLink = await CallbackAsync(ownerStart.State, ownerStart.BindingCookie, subject))
        {
            RedirectLocation(ownerLink).Should().Contain("#linked=Google");
        }

        var otherStart = await StartLinkAsync(await LoginAsync(other.Email));
        using var response = await CallbackAsync(otherStart.State, otherStart.BindingCookie, subject);

        AssertLinkError(response, "ALREADY_LINKED_TO_OTHER");
        (await FindUserIdByLoginAsync(subject)).Should().Be(owner.Id);
    }

    // ------------------------------------------------------------------
    // Store-level guarantees (no HTTP)
    // ------------------------------------------------------------------

    [Fact]
    public async Task Store_ExpiredState_IsRefused()
    {
        var clock = new ManualClock(DateTimeOffset.Parse("2026-09-29T00:00:00Z"));
        var store = NewStore(new MockCacheService(), clock);
        var ticket = await store.IssueAsync("user-1", GoogleScheme);

        clock.Advance(store.Lifetime + TimeSpan.FromSeconds(1));

        (await store.ConsumeAsync(ticket.Nonce, GoogleScheme, ticket.BrowserBinding)).Should().BeNull();
    }

    [Fact]
    public async Task Store_WrongProvider_IsRefused_AndBurnsTheState()
    {
        var store = NewStore(new MockCacheService());
        var ticket = await store.IssueAsync("user-1", GoogleScheme);

        (await store.ConsumeAsync(ticket.Nonce, "Apple", ticket.BrowserBinding)).Should().BeNull();
        (await store.ConsumeAsync(ticket.Nonce, GoogleScheme, ticket.BrowserBinding)).Should().BeNull();
    }

    [Fact]
    public async Task Store_ValueMovedToAnotherKey_IsRefused()
    {
        var cache = new MockCacheService();
        var store = NewStore(cache);
        var victimTicket = await store.IssueAsync("victim", GoogleScheme);
        var attackerTicket = await store.IssueAsync("attacker", GoogleScheme);

        // An attacker with cache write access copies the victim's protected value under their own nonce.
        var victimKey = "oauth:link:state:" + Sha256Hex(victimTicket.Nonce);
        var attackerKey = "oauth:link:state:" + Sha256Hex(attackerTicket.Nonce);
        await cache.SetAsync(attackerKey, await cache.GetAsync<string>(victimKey), TimeSpan.FromMinutes(5));

        (await store.ConsumeAsync(attackerTicket.Nonce, GoogleScheme, attackerTicket.BrowserBinding)).Should().BeNull();
    }

    [Fact]
    public async Task Store_NeverStoresTheRawNonceOrBinding()
    {
        var cache = new MockCacheService();
        var store = NewStore(cache);
        var ticket = await store.IssueAsync("user-1", GoogleScheme);

        (await cache.ExistsAsync("oauth:link:state:" + ticket.Nonce)).Should().BeFalse("the key is the nonce hash");
        var value = await cache.GetAsync<string>("oauth:link:state:" + Sha256Hex(ticket.Nonce));
        value.Should().NotBeNullOrEmpty();
        value.Should().NotContain(ticket.Nonce).And.NotContain(ticket.BrowserBinding).And.NotContain("user-1",
            "the stored value is data-protected");
    }

    [Fact]
    public async Task Store_ConcurrentRedemptions_HaveExactlyOneWinner()
    {
        var store = NewStore(new MockCacheService());
        var ticket = await store.IssueAsync("user-1", GoogleScheme);

        var results = await Task.WhenAll(Enumerable.Range(0, 16)
            .Select(_ => Task.Run(() => store.ConsumeAsync(ticket.Nonce, GoogleScheme, ticket.BrowserBinding))));

        results.Count(r => r is not null).Should().Be(1);
    }

    [Fact]
    public async Task Store_HappyPath_ReturnsTheMintedUserAndProvider()
    {
        var store = NewStore(new MockCacheService());
        var ticket = await store.IssueAsync("user-1", GoogleScheme);

        var state = await store.ConsumeAsync(ticket.Nonce, GoogleScheme, ticket.BrowserBinding);

        state.Should().NotBeNull();
        state!.AspNetUserId.Should().Be("user-1");
        state.Provider.Should().Be(GoogleScheme);
    }

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private static OAuthLinkStateStore NewStore(SailNexus.Infrastructure.ICacheService cache, TimeProvider? clock = null) =>
        new(cache, new EphemeralDataProtectionProvider(), NullLogger<OAuthLinkStateStore>.Instance, clock);

    private static string Sha256Hex(string value) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value)));

    private static string NewSubject(string label) => $"s13-{label}-{Guid.NewGuid():N}";

    private HttpClient NoRedirectClient() =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = false });

    private async Task<string> LoginAsync(string email)
    {
        using var device = _factory.CreateDeviceClient();
        return (await _factory.LoginAsync(device, email)).AccessToken;
    }

    /// <summary>GET link-challenge as the signed-in user; returns the provider state and the binding cookie.</summary>
    private async Task<LinkStart> StartLinkAsync(string accessToken, string? returnTo = null)
    {
        using var client = NoRedirectClient();
        var url = "/api/auth/oauth/google/link-challenge" +
                  (returnTo is null ? "" : $"?returnTo={Uri.EscapeDataString(returnTo)}");
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.Redirect, "body: {0}", await response.Content.ReadAsStringAsync());
        var location = response.Headers.Location!.OriginalString;
        var state = HttpUtility.ParseQueryString(new Uri(location).Query)["state"];
        state.Should().NotBeNullOrEmpty("the challenge hands the provider a protected state (location: {0})", location);

        var binding = response.Headers.GetValues("Set-Cookie")
            .Single(c => c.StartsWith("sn_oauth_link=", StringComparison.Ordinal))
            .Split(';')[0]["sn_oauth_link=".Length..];
        binding.Should().NotBeNullOrEmpty();

        return new LinkStart(state!, binding, location);
    }

    /// <summary>The provider's redirect back to link-callback, from a browser holding <paramref name="bindingCookie"/>.</summary>
    private async Task<HttpResponseMessage> CallbackAsync(
        string state, string? bindingCookie, string subject, string extraQuery = "", string? bearer = null)
    {
        using var client = NoRedirectClient();
        using var request = new HttpRequestMessage(HttpMethod.Get,
            "/api/auth/oauth/google/link-callback?returnTo=%2Fapp%2Fprofile" + extraQuery);
        request.Headers.Add(FakeGoogleExternalAuthHandler.SubjectHeader, subject);
        request.Headers.Add(FakeGoogleExternalAuthHandler.EmailHeader, $"{subject}@gmail.test");
        request.Headers.Add(FakeGoogleExternalAuthHandler.StateHeader, state);
        if (bindingCookie is not null)
        {
            request.Headers.Add("Cookie", $"sn_oauth_link={bindingCookie}");
        }
        if (bearer is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        }
        return await client.SendAsync(request);
    }

    private static string RedirectLocation(HttpResponseMessage response)
    {
        response.StatusCode.Should().Be(HttpStatusCode.Redirect);
        return response.Headers.Location!.OriginalString;
    }

    private static void AssertLinkError(HttpResponseMessage response, string code)
    {
        var location = RedirectLocation(response);
        location.Should().Contain($"#error={code}");
        location.Should().Contain("flow=link");
        location.Should().NotContain("linked=");
    }

    private async Task<string?> FindUserIdByLoginAsync(string providerKey)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        return (await userManager.FindByLoginAsync(GoogleScheme, providerKey))?.Id;
    }

    private async Task<int> GetLoginCountAsync(string userId)
    {
        using var scope = _factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByIdAsync(userId);
        return (await userManager.GetLoginsAsync(user!)).Count;
    }

    private sealed class ManualClock(DateTimeOffset now) : TimeProvider
    {
        private DateTimeOffset _now = now;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan by) => _now = _now.Add(by);
    }
}
