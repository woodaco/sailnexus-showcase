using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SailNexus.Data;
using SailNexus.Infrastructure;
using SailNexus.Models.Auth;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Auth;

/// <summary>
/// W2-15: integration tests for the Wave 2 auth hardening surface.
///
/// Covers:
/// <list type="bullet">
///   <item>W2-2 — Hashed refresh-token store: issue/rotate/reuse-detect/revoke.</item>
///   <item>W2-3 — JWT revocation store: per-jti blacklist + per-user cutoff.</item>
///   <item>W2-7 — OAuth authorization-code store: one-time-use + expiry.</item>
///   <item>HTTP smoke — POST /api/auth/oauth/exchange rejects unknown codes.</item>
/// </list>
///
/// Tests resolve services through the production DI container
/// (<see cref="TestWebApplicationFactory"/>) so refactors of the
/// real registrations show up here as failures.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public sealed class AuthHardeningTests : IClassFixture<TestWebApplicationFactory>, IAsyncLifetime
{
    private readonly TestWebApplicationFactory _factory;
    private readonly HttpClient _httpClient;

    public AuthHardeningTests(TestWebApplicationFactory factory)
    {
        _factory = factory;
        _httpClient = _factory.CreateClient();
    }

    public Task InitializeAsync() => _factory.SeedTestDataAsync();
    public Task DisposeAsync() { _httpClient.Dispose(); return Task.CompletedTask; }

    // ============================================================
    // W2-2 — Refresh token store
    // ============================================================

    [Fact]
    public async Task RefreshTokenStore_Issue_PersistsHashNotRawToken()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IRefreshTokenStore>();
        var ctx = scope.GetRequiredService<IdentityContext>();

        var user = await SeedUserAsync(ctx);
        var issued = await store.IssueAsync(user.Id, TimeSpan.FromDays(7));

        Assert.False(string.IsNullOrWhiteSpace(issued.RawToken),
            "IssueAsync must return a non-empty raw token to the caller.");

        var rows = await ctx.RefreshTokenRecords.Where(r => r.AspNetUserId == user.Id).ToListAsync();
        Assert.Single(rows);
        var row = rows[0];

        Assert.NotEqual(issued.RawToken, row.TokenHash);
        Assert.Equal(64, row.TokenHash.Length); // SHA-256 hex
        Assert.True(row.TokenHash.All(c => "0123456789abcdef".Contains(c)),
            $"TokenHash must be lower-case hex SHA-256, got '{row.TokenHash}'.");
        Assert.Null(row.ConsumedAt);
        Assert.Null(row.RevokedAt);
    }

    [Fact]
    public async Task RefreshTokenStore_Rotate_HappyPath_ConsumesOldIssuesNew()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IRefreshTokenStore>();
        var ctx = scope.GetRequiredService<IdentityContext>();

        var user = await SeedUserAsync(ctx);
        var original = await store.IssueAsync(user.Id, TimeSpan.FromDays(7));
        var rotation = await store.RotateAsync(original.RawToken, TimeSpan.FromDays(7));

        Assert.Equal(RefreshRotationStatus.Rotated, rotation.Status);
        Assert.NotNull(rotation.NewToken);
        Assert.NotEqual(original.RawToken, rotation.NewToken!.RawToken);
        Assert.Equal(user.Id, rotation.AspNetUserId);

        // Old row consumed, new row active, both in same family.
        var rows = await ctx.RefreshTokenRecords
            .Where(r => r.AspNetUserId == user.Id)
            .OrderBy(r => r.IssuedAt).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.NotNull(rows[0].ConsumedAt);
        Assert.Null(rows[1].ConsumedAt);
        Assert.Equal(rows[0].FamilyId, rows[1].FamilyId);
        Assert.Equal(rows[1].Id, rows[0].ReplacedById);
    }

    [Fact]
    public async Task RefreshTokenStore_Rotate_ReusedConsumedToken_RevokesEntireFamily()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IRefreshTokenStore>();
        var ctx = scope.GetRequiredService<IdentityContext>();

        var user = await SeedUserAsync(ctx);
        var t1 = await store.IssueAsync(user.Id, TimeSpan.FromDays(7));
        var r1 = await store.RotateAsync(t1.RawToken, TimeSpan.FromDays(7));
        Assert.Equal(RefreshRotationStatus.Rotated, r1.Status);

        // Replay t1 — the consumed token. Reuse-detection should trip.
        var replay = await store.RotateAsync(t1.RawToken, TimeSpan.FromDays(7));
        Assert.Equal(RefreshRotationStatus.ReuseDetected, replay.Status);

        // Every row in the family must now be revoked, including the
        // freshly-rotated still-unconsumed t2 — otherwise the attacker (or
        // legitimate-but-confused client) could keep rotating.
        var rows = await ctx.RefreshTokenRecords
            .Where(r => r.AspNetUserId == user.Id).ToListAsync();
        Assert.All(rows, r => Assert.NotNull(r.RevokedAt));
        Assert.All(rows, r => Assert.Equal("reuse_detected_family_revoked", r.RevokedReason));
    }

    [Fact]
    public async Task RefreshTokenStore_Rotate_UnknownToken_ReturnsUnknown()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IRefreshTokenStore>();

        var result = await store.RotateAsync("not-a-real-token", TimeSpan.FromDays(7));
        Assert.Equal(RefreshRotationStatus.Unknown, result.Status);
        Assert.Null(result.NewToken);
        Assert.Null(result.AspNetUserId);
    }

    [Fact]
    public async Task RefreshTokenStore_RevokeAllForUser_NukesActiveTokens()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IRefreshTokenStore>();
        var ctx = scope.GetRequiredService<IdentityContext>();

        var user = await SeedUserAsync(ctx);
        await store.IssueAsync(user.Id, TimeSpan.FromDays(7));
        await store.IssueAsync(user.Id, TimeSpan.FromDays(7));

        var revoked = await store.RevokeAllForUserAsync(user.Id, "test_revoke_all");
        Assert.Equal(2, revoked);

        var rows = await ctx.RefreshTokenRecords
            .Where(r => r.AspNetUserId == user.Id).ToListAsync();
        Assert.All(rows, r =>
        {
            Assert.NotNull(r.RevokedAt);
            Assert.Equal("test_revoke_all", r.RevokedReason);
        });
    }

    // ============================================================
    // W2-3 — JWT revocation store
    // ============================================================

    [Fact]
    public async Task JwtRevocationStore_PerSessionRoundtrip()
    {
        await using var scope = NewScope();
        var store = NewJwtRevocationStore(scope);

        var sid = Guid.NewGuid();
        var other = Guid.NewGuid();
        Assert.False(await store.IsSessionRevokedAsync(sid),
            "A brand-new session id must not report as revoked.");

        await store.RevokeSessionAsync(sid, "test_revoke");
        Assert.True(await store.IsSessionRevokedAsync(sid),
            "After RevokeSessionAsync, IsSessionRevokedAsync must return true within the TTL.");
        Assert.False(await store.IsSessionRevokedAsync(other),
            "Revoking one session must not revoke another.");
    }

    [Fact]
    public async Task JwtRevocationStore_EmptySessionId_IsNeverRevoked()
    {
        await using var scope = NewScope();
        var store = NewJwtRevocationStore(scope);

        await store.RevokeSessionAsync(Guid.Empty, "empty");
        Assert.False(await store.IsSessionRevokedAsync(Guid.Empty),
            "Guid.Empty is not a session id; it must never be stored or reported revoked.");
    }

    [Fact]
    public async Task JwtRevocationStore_UserCutoff_RoundtripWithSecondPrecision()
    {
        await using var scope = NewScope();
        var store = NewJwtRevocationStore(scope);

        var userId = $"user-{Guid.NewGuid():N}";
        Assert.Null(await store.GetUserRevocationCutoffAsync(userId));

        var cutoff = DateTimeOffset.FromUnixTimeSeconds(
            new DateTimeOffset(DateTime.UtcNow, TimeSpan.Zero).ToUnixTimeSeconds()).UtcDateTime;
        await store.RevokeAllForUserAsync(userId, cutoff, "password_reset");

        var read = await store.GetUserRevocationCutoffAsync(userId);
        Assert.NotNull(read);
        // Round-trip is unix-second precision (storage is unix seconds).
        Assert.Equal(cutoff, read!.Value);
    }

    // ============================================================
    // W2-7 — OAuth authorization-code store
    // ============================================================

    [Fact]
    public async Task OAuthCodeStore_IssueThenConsume_ReturnsPayloadOnce()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IOAuthAuthorizationCodeStore>();

        var payload = new OAuthExchangePayload(
            AccessToken: "access-1",
            RefreshToken: "refresh-1",
            Provider: "Google",
            ReturnTo: "/app",
            AspNetUserId: "user-1",
            IsNewUser: false,
            IsNewLink: false);

        var code = await store.IssueAsync(payload, TimeSpan.FromSeconds(60));
        Assert.False(string.IsNullOrWhiteSpace(code));

        var first = await store.ConsumeAsync(code);
        Assert.NotNull(first);
        Assert.Equal(payload.AccessToken, first!.AccessToken);
        Assert.Equal(payload.RefreshToken, first.RefreshToken);
        Assert.Equal(payload.Provider, first.Provider);
        Assert.Equal(payload.AspNetUserId, first.AspNetUserId);

        // One-time use — replay returns null.
        var second = await store.ConsumeAsync(code);
        Assert.Null(second);
    }

    [Fact]
    public async Task OAuthCodeStore_UnknownCode_ReturnsNull()
    {
        await using var scope = NewScope();
        var store = scope.GetRequiredService<IOAuthAuthorizationCodeStore>();

        var result = await store.ConsumeAsync("definitely-not-a-real-code");
        Assert.Null(result);
    }

    [Fact]
    public async Task OAuthExchange_HttpEndpoint_RejectsUnknownCode()
    {
        var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/oauth/exchange",
            new { code = "this-code-was-never-issued" });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.Contains("OAUTH_CODE_INVALID", body);
    }

    [Fact]
    public async Task OAuthExchange_HttpEndpoint_400OnMissingCode()
    {
        var response = await _httpClient.PostAsJsonAsync(
            "/api/auth/oauth/exchange",
            new { code = (string?)null });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // ============================================================
    // Helpers
    // ============================================================

    private ResolverScope NewScope() => new(_factory.Services.CreateScope());

    private static async Task<ApplicationUser> SeedUserAsync(IdentityContext ctx)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid().ToString(),
            UserName = $"u{Guid.NewGuid():N}@test.local",
            Email = $"u{Guid.NewGuid():N}@test.local",
            NormalizedUserName = $"U{Guid.NewGuid():N}@TEST.LOCAL",
            NormalizedEmail = $"U{Guid.NewGuid():N}@TEST.LOCAL",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString(),
            IsActive = true,
        };
        ctx.Set<ApplicationUser>().Add(user);
        await ctx.SaveChangesAsync();
        return user;
    }

    private static IJwtRevocationStore NewJwtRevocationStore(ResolverScope scope)
    {
        // The store is registered as Scoped, so resolving through DI is fine here.
        return scope.GetRequiredService<IJwtRevocationStore>();
    }

    /// <summary>
    /// Wraps a DI scope with an awaitable disposer so tests can write
    /// <c>await using var scope = NewScope();</c> and have the scope
    /// disposed cleanly even on test failure.
    /// </summary>
    private sealed class ResolverScope : IAsyncDisposable
    {
        private readonly IServiceScope _scope;
        public ResolverScope(IServiceScope scope) { _scope = scope; }
        public T GetRequiredService<T>() where T : notnull
            => _scope.ServiceProvider.GetRequiredService<T>();
        public ValueTask DisposeAsync()
        {
            _scope.Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
