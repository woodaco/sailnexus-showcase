using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SailNexus.Data;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Journey;
using SailNexus.Models.Journey;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Journey;

/// <summary>
/// W8-9: integration tests for the public-share surface
/// (<c>JourneyShareController</c> + <c>JourneySnapshotManager</c>).
///
/// <para>
/// Covers the five guarantees the SPA / external preview probes depend on:
/// </para>
/// <list type="number">
///  <item>Token creation requires auth.</item>
///  <item>Public read by valid token returns the payload (no auth required).</item>
///  <item>Public read of an expired token returns 404.</item>
///  <item>Public read of a rotated (deleted) token returns 404.</item>
///  <item>Concurrent reads each increment ViewCount exactly once (idempotency
///        via the atomic UPDATE introduced in W1-14).</item>
/// </list>
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public class JourneyShareControllerTests
    : IClassFixture<JourneyShareControllerTests.JourneyShareFactory>, IAsyncLifetime
{
    private const string TestUserId = "voyage-share-user";

    private readonly JourneyShareFactory _factory;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public JourneyShareControllerTests(JourneyShareFactory factory)
    {
        _factory = factory;
    }

    public async Task InitializeAsync()
    {
        await _factory.SeedTestDataAsync();
        // CreateShare resolves the bearer subject through the Identity store.
        await _factory.EnsureIdentityUserAsync(TestUserId);
    }
    public Task DisposeAsync() => Task.CompletedTask;

    // ============================================================
    // 1. POST /api/journey/share — auth required + token round-trips.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreateShare_Authenticated_ReturnsTokenAndPublicUrl()
    {
        using var client = _factory.CreateAuthenticatedClient(TestUserId);
        var response = await client.PostAsJsonAsync("/api/journey/share",
            new JourneyShareController_CreateShareRequest { DisplayName = "Captain Test" });

        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"POST /api/journey/share must return 200; got {(int)response.StatusCode}. Body: {raw}");

        var body = JsonSerializer.Deserialize<ApiResponse<VoyageShareResponse>>(raw, JsonOptions);
        Assert.NotNull(body);
        Assert.True(body!.Success, $"share envelope must be successful; message={body.Message}");
        Assert.NotNull(body.Data);
        Assert.False(string.IsNullOrEmpty(body.Data!.Token), "Token must be present in share response");
        Assert.True(body.Data.Token.Length >= 32,
            $"Token should be high-entropy hex (≥32 chars); got '{body.Data.Token}'");
        Assert.Equal($"/voyage/public/{body.Data.Token}", body.Data.PublicUrl);
        Assert.True(body.Data.ExpiresAt > DateTime.UtcNow.AddDays(30),
            $"ExpiresAt should be ≥30 days out (default 90); got {body.Data.ExpiresAt:o}");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task CreateShare_Anonymous_Returns401()
    {
        using var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/journey/share",
            new JourneyShareController_CreateShareRequest { DisplayName = "Anon" });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // ============================================================
    // 2. GET /api/journey/public/{token} — valid token returns payload, no auth.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPublic_WithValidToken_ReturnsAnonymousPayload()
    {
        var token = await CreateSnapshotDirectAsync(
            aspNetUserId: TestUserId, expiresAt: DateTime.UtcNow.AddDays(30));

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/journey/public/{token}");

        var raw = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK,
            $"GET /api/journey/public/{{token}} must return 200 for a valid token; got {(int)response.StatusCode}. Body: {raw}");
        var body = JsonSerializer.Deserialize<ApiResponse<VoyageSnapshotPayload>>(raw, JsonOptions);
        Assert.NotNull(body);
        Assert.True(body!.Success);
        Assert.NotNull(body.Data);
    }

    // ============================================================
    // 3. Expired token → 404 (TTL contract).
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPublic_WithExpiredToken_Returns404()
    {
        var token = await CreateSnapshotDirectAsync(
            aspNetUserId: TestUserId, expiresAt: DateTime.UtcNow.AddSeconds(-30));

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/journey/public/{token}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ============================================================
    // 4. Rotated (deleted) token → 404 (revoke contract).
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPublic_WithRotatedToken_Returns404()
    {
        var token = await CreateSnapshotDirectAsync(
            aspNetUserId: TestUserId, expiresAt: DateTime.UtcNow.AddDays(30));

        // Delete the row to simulate a rotation (the user clicked "regenerate").
        await DeleteSnapshotAsync(token);

        using var anon = _factory.CreateClient();
        var response = await anon.GetAsync($"/api/journey/public/{token}");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // ============================================================
    // 5. View-count idempotency: each GET bumps ViewCount by exactly one.
    //    W1-14's atomic UPDATE guarantees no write-skew under concurrency.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPublic_ConcurrentReads_IncrementViewCountOncePerRead()
    {
        var token = await CreateSnapshotDirectAsync(
            aspNetUserId: TestUserId, expiresAt: DateTime.UtcNow.AddDays(30));

        const int parallelReads = 8;
        using var anon = _factory.CreateClient();

        var tasks = Enumerable.Range(0, parallelReads)
            .Select(_ => anon.GetAsync($"/api/journey/public/{token}"))
            .ToArray();
        var responses = await Task.WhenAll(tasks);

        Assert.All(responses, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var finalCount = await ReadViewCountAsync(token);
        Assert.True(finalCount == parallelReads,
            $"Concurrent reads must each bump ViewCount exactly once (atomic UPDATE); " +
            $"expected {parallelReads}, got {finalCount}");
    }

    // ============================================================
    // Helpers — bypass the manager and write directly so we can pre-construct
    // expired / revoked snapshots that CreateAsync would never produce.
    // ============================================================

    private async Task<string> CreateSnapshotDirectAsync(string aspNetUserId, DateTime expiresAt)
    {
        var token = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N")[..16]; // 48 hex chars
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        db.VoyageSnapshots.Add(new VoyageSnapshot
        {
            Token = token,
            AspNetUserId = aspNetUserId,
            DisplayName = "Test",
            CreatedAt = DateTime.UtcNow.AddDays(-1),
            ExpiresAt = expiresAt,
            ViewCount = 0,
            PayloadJson = """{"displayName":"Test","publishedAt":"2026-01-01T00:00:00Z","currentStage":0,"currentStageName":"Dreaming","totalEvents":0,"portsVisited":0,"totalNauticalMiles":0,"daysAtSea":0,"voyageDayCount":1,"significantEvents":[],"topBoats":[],"stages":[],"milestones":[],"callouts":[]}"""
        });
        await db.SaveChangesAsync();
        return token;
    }

    private async Task DeleteSnapshotAsync(string token)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        // ExecuteDeleteAsync is not supported by EF Core's in-memory provider.
        // Use Find + Remove instead for compatibility.
        var snapshot = await db.VoyageSnapshots.FirstOrDefaultAsync(s => s.Token == token);
        if (snapshot != null)
        {
            db.VoyageSnapshots.Remove(snapshot);
            await db.SaveChangesAsync();
        }
    }

    private async Task<int> ReadViewCountAsync(string token)
    {
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SailboatNexusContext>();
        return await db.VoyageSnapshots
            .AsNoTracking()
            .Where(s => s.Token == token)
            .Select(s => s.ViewCount)
            .FirstAsync();
    }

    /// <summary>Minimal POJO mirroring the controller's nested CreateShareRequest.</summary>
    private sealed class JourneyShareController_CreateShareRequest
    {
        public string? DisplayName { get; set; }
    }

    /// <summary>
    /// Factory: the real <see cref="Services.Journey.JourneySnapshotManager"/>
    /// is wired against the in-memory SQLite database the
    /// <see cref="TestWebApplicationFactory"/> provides. We don't stub it —
    /// these tests exercise the public-share path end-to-end.
    /// </summary>
    public sealed class JourneyShareFactory : TestWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            // Use the real JourneySnapshotManager + JourneyManager. The
            // base factory already mocks IPythonScraperHttpClient / Redis /
            // local-LLM; the journey path itself is pure DB + collectors.
        }
    }
}
