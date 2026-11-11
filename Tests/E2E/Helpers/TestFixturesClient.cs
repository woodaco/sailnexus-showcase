using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using SailNexus.Testing.Contracts;
using SailNexus.Tests.E2E.Fixtures;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Typed HttpClient wrapper for the backend's
/// <c>/api/admin/test-fixtures/*</c> endpoints. Used by the E2E suite to
/// seed/mutate per-scenario data against the docker-compose backend
/// without holding a DbContext or DI scope in the test process.
///
/// Pulls the base URL from <see cref="E2ETestServerFixture.BaseUrl"/>
/// (so it works in both in-process and external-stack modes) and the
/// X-API-Key from <c>E2E_FIXTURES_API_KEY</c> env var, falling back to
/// the default scraper API key. Every request fails loudly on non-2xx
/// — there are no swallowed errors, no fallbacks.
/// </summary>
public sealed class TestFixturesClient : IDisposable
{
    // The backend serializes E2ESeedScenario as a string via the global
    // JsonStringEnumConverter. Without registering the same converter on
    // this deserializer, every GetSnapshotAsync() throws JsonException at
    // $.scenario. Match the backend wire contract.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(namingPolicy: null, allowIntegerValues: true) },
    };
    private readonly HttpClient _http;
    private readonly bool _ownsClient;

    public TestFixturesClient(string baseUrl, string apiKey)
    {
        _http = new HttpClient
        {
            BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(60),
        };
        _http.DefaultRequestHeaders.Add("X-API-Key", apiKey);
        _ownsClient = true;
    }

    public TestFixturesClient(E2ETestServerFixture fixture)
        : this(
            baseUrl: fixture.BaseUrl,
            // Read the api key from the fixture's cached value, NOT from
            // env vars. TestWebApplicationFactory's static ctor calls
            // ApplyTestEnvironmentDefaults() which clobbers
            // PythonScraperService__ApiKey with the integration-test key
            // ("test-api-key-for-integration-tests"). The fixture caches
            // the real e2e key BEFORE that pollution happens — re-reading
            // env here would land on the wrong key and 401 every call.
            apiKey: ResolveApiKey(fixture))
    {
    }

    // Resolve the X-API-Key with the same poison-filter the fixture
    // applies. The fixture caches its key at construction, but if the
    // cache itself was populated AFTER TestWebApplicationFactory's
    // static ctor ran (e.g. another test collection loaded the factory
    // first), the cached value can be the integration-test sentinel.
    // Treat that sentinel as missing and prefer E2E_FIXTURES_API_KEY,
    // which the e2e runner exports explicitly.
    internal static string ResolveApiKey(E2ETestServerFixture fixture)
    {
        const string IntegrationTestSentinel = "test-api-key-for-integration-tests";
        var cached = fixture.FixturesApiKey;
        if (string.Equals(cached, IntegrationTestSentinel, StringComparison.Ordinal))
            cached = null;
        var envExplicit = Environment.GetEnvironmentVariable("E2E_FIXTURES_API_KEY");
        var envPython = Environment.GetEnvironmentVariable("PythonScraperService__ApiKey");
        if (string.Equals(envPython, IntegrationTestSentinel, StringComparison.Ordinal))
            envPython = null;
        return envExplicit ?? cached ?? envPython ?? "test-api-key-for-e2e";
    }

    public void Dispose()
    {
        if (_ownsClient) _http.Dispose();
    }

    // ── Snapshot / users ────────────────────────────────────────────────

    public async Task<E2ESeedSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var resp = await _http.GetAsync("api/admin/test-fixtures/snapshot", ct);
        resp.EnsureSuccessStatusCode();
        var snap = await resp.Content.ReadFromJsonAsync<E2ESeedSnapshot>(Json, ct);
        return snap ?? E2ESeedSnapshot.Empty;
    }

    public async Task<int> GetInternalUserIdAsync(string aspNetUserId, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync(
            $"api/admin/test-fixtures/users/internal-id?aspNetUserId={Uri.EscapeDataString(aspNetUserId)}", ct);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return body.GetProperty("userId").GetInt32();
    }

    // ── External logins ─────────────────────────────────────────────────

    /// <summary>
    /// Attach an external login to an identity user (idempotent per provider)
    /// so unlink flows can run without a real OAuth round trip.
    /// </summary>
    public async Task LinkExternalLoginAsync(string aspNetUserId, string provider, string providerKey, CancellationToken ct = default)
    {
        var resp = await _http.PutAsJsonAsync("api/admin/test-fixtures/external-logins",
            new { aspNetUserId, provider, providerKey }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    /// <summary>Remove every external login for <paramref name="provider"/> from the user; no-op when none.</summary>
    public async Task UnlinkExternalLoginAsync(string aspNetUserId, string provider, CancellationToken ct = default)
    {
        var resp = await _http.DeleteAsync(
            $"api/admin/test-fixtures/external-logins/{Uri.EscapeDataString(provider)}?aspNetUserId={Uri.EscapeDataString(aspNetUserId)}", ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Scenario seeding ────────────────────────────────────────────────

    /// <summary>
    /// Seed a named scenario data set on top of the current snapshot.
    /// Mirrors <c>E2ETestServerFixture.SeedScenarioAsync(TestDataScenario)</c>
    /// for external-stack mode where the test process has no DI scope.
    /// </summary>
    public async Task SeedScenarioAsync(string scenario, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/seed-scenario",
            new { scenario }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Saved searches ──────────────────────────────────────────────────

    public sealed record SavedSearchCreated(int Id, int UserId, string Name);

    public async Task<SavedSearchCreated> CreateSavedSearchAsync(
        int userId, string name,
        string? make = null, decimal? minPrice = null, decimal? maxPrice = null,
        bool notificationsEnabled = false, string? filtersJson = null,
        bool clearExisting = false,
        CancellationToken ct = default)
    {
        var body = new
        {
            userId, name, make, minPrice, maxPrice, notificationsEnabled, filtersJson, clearExisting,
        };
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/saved-searches", body, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<SavedSearchCreated>(Json, ct))!;
    }

    public async Task<int> ClearSavedSearchesAsync(int userId, CancellationToken ct = default)
    {
        var resp = await _http.DeleteAsync($"api/admin/test-fixtures/users/{userId}/saved-searches", ct);
        resp.EnsureSuccessStatusCode();
        var body = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return body.GetProperty("count").GetInt32();
    }

    public async Task UpdateSavedSearchNewMatchCountAsync(int searchId, int newMatchCount, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync(
            $"api/admin/test-fixtures/saved-searches/{searchId}/new-match-count",
            new { newMatchCount }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Price alerts ────────────────────────────────────────────────────

    public sealed record PriceAlertCreated(int Id, int UserId, string Kind);

    public async Task<PriceAlertCreated> CreatePriceAlertAsync(
        int userId,
        int? boatListingId = null,
        string? make = null, string? model = null,
        decimal? minPrice = null, decimal? maxPrice = null,
        decimal? minLength = null, decimal? maxLength = null,
        int? minYear = null, int? maxYear = null,
        decimal? targetPrice = null, int? percentageDrop = null,
        string name = "E2E Test Alert",
        bool isActive = true, bool clearExisting = false,
        CancellationToken ct = default)
    {
        var body = new
        {
            userId, boatListingId, make, model, minPrice, maxPrice, minLength, maxLength,
            minYear, maxYear, targetPrice, percentageDrop, name, isActive, clearExisting,
        };
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/price-alerts", body, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<PriceAlertCreated>(Json, ct))!;
    }

    // ── Favorites & recent views ────────────────────────────────────────

    public sealed record FavoritesSetupResult(int FirstBoatId, int Count);

    public async Task<FavoritesSetupResult> SetupFavoritesAsync(
        int userId, int count, bool clearExisting = true, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/favorites/setup",
            new { userId, count, clearExisting }, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<FavoritesSetupResult>(Json, ct))!;
    }

    public async Task SetupRecentViewsAsync(
        int userId, int count, bool clearExisting = true, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/recent-views/setup",
            new { userId, count, clearExisting }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Journey events ──────────────────────────────────────────────────

    public sealed record JourneyEventSeed(string EventType, int BoatId, string TimestampOffset);

    public async Task SeedJourneyEventsAsync(
        string aspNetUserId, string email, IReadOnlyList<JourneyEventSeed> events,
        CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/journey-events",
            new { aspNetUserId, email, events }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Atlas seed ──────────────────────────────────────────────────────

    public async Task SeedAtlasAsync(CancellationToken ct = default)
    {
        // The global request-validation middleware rejects POSTs without an
        // application/json body (415/400). The atlas-seed endpoint takes no
        // payload, so post an empty JSON object to satisfy the content-type
        // check.
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/atlas-seed",
            new { }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── Boats ───────────────────────────────────────────────────────────

    public sealed record BoatCreated(int Id, string Title, string Make);

    public async Task<BoatCreated> CreateBoatAsync(
        string title, string make, string model, int year, decimal price, decimal lengthOverall,
        string? location = null, string? hullMaterial = null, string? rigType = null,
        CancellationToken ct = default)
    {
        var body = new { title, make, model, year, price, lengthOverall, location, hullMaterial, rigType };
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/boats", body, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<BoatCreated>(Json, ct))!;
    }

    public async Task UpdateBoatPriceAsync(int boatId, decimal newPrice, string? currency = null, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync($"api/admin/test-fixtures/boats/{boatId}/price",
            new { newPrice, currency }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task MarkBoatSoldAsync(int boatId, CancellationToken ct = default)
    {
        var resp = await _http.PostAsync($"api/admin/test-fixtures/boats/{boatId}/sold", content: null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public sealed record BoatSearchPage(
        IReadOnlyList<JsonElement> Items,
        int TotalCount,
        int Page,
        int PageSize,
        int TotalPages);

    public async Task<BoatSearchPage> SearchBoatsAsync(
        string? make = null, decimal? minPrice = null, decimal? maxPrice = null,
        int? minYear = null, int? maxYear = null, int page = 1, int pageSize = 20,
        CancellationToken ct = default)
    {
        var body = new { make, minPrice, maxPrice, minYear, maxYear, page, pageSize };
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/boats/search", body, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<BoatSearchPage>(Json, ct))!;
    }

    // ── Scrapers ────────────────────────────────────────────────────────

    public sealed record ScraperSummary(
        int Id, string Name, string? Description, string TargetUrl,
        bool IsActive, string Status, int IntervalMinutes,
        int SuccessfulRuns, int FailedRuns);

    public async Task<ScraperSummary?> GetScraperByNameAsync(string name, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync(
            $"api/admin/test-fixtures/scrapers/by-name?name={Uri.EscapeDataString(name)}", ct);
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        resp.EnsureSuccessStatusCode();
        return await resp.Content.ReadFromJsonAsync<ScraperSummary>(Json, ct);
    }

    public async Task<IReadOnlyList<ScraperSummary>> ListScrapersAsync(bool? activeOnly = null, CancellationToken ct = default)
    {
        var url = "api/admin/test-fixtures/scrapers";
        if (activeOnly == true) url += "?activeOnly=true";
        var resp = await _http.GetAsync(url, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<List<ScraperSummary>>(Json, ct))!;
    }

    public sealed record ScraperRunSummary(
        int Id, int ScraperConfigurationId, string Status,
        DateTime StartTime, DateTime? EndTime,
        int ItemsFound, int ItemsProcessed, int ItemsAdded, int ItemsUpdated,
        int ItemsSkipped, int ItemsErrored, string? ErrorMessage, IReadOnlyList<string> Errors);

    public async Task<IReadOnlyList<ScraperRunSummary>> GetScraperRunsAsync(int scraperId, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync($"api/admin/test-fixtures/scrapers/{scraperId}/runs", ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<List<ScraperRunSummary>>(Json, ct))!;
    }

    public sealed record ActivityLogSummary(
        int Id, int ScraperConfigurationId, int ScraperRunId,
        DateTime Timestamp, string? Phase, string? CurrentUrl, string? CurrentAction);

    public async Task<IReadOnlyList<ActivityLogSummary>> GetScraperActivityLogsAsync(
        int scraperId, string? phase = null, CancellationToken ct = default)
    {
        var url = $"api/admin/test-fixtures/scrapers/{scraperId}/activity-logs";
        if (!string.IsNullOrEmpty(phase)) url += $"?phase={Uri.EscapeDataString(phase)}";
        var resp = await _http.GetAsync(url, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<List<ActivityLogSummary>>(Json, ct))!;
    }

    public async Task SeedScraperRunsAsync(
        int scraperConfigurationId,
        bool ensureCompletedRun = false,
        bool ensureRunHistory = false,
        bool ensureFailedRun = false,
        CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/scrapers/seed-runs",
            new { scraperConfigurationId, ensureCompletedRun, ensureRunHistory, ensureFailedRun }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── MFA / Identity users ────────────────────────────────────────────

    public sealed record CreateMfaUserResponse(
        string Id, string Email, string TotpSecret, IReadOnlyList<string> RecoveryCodes);

    public async Task<CreateMfaUserResponse> CreateMfaUserAsync(string email, string password, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/mfa/users",
            new { email, password }, Json, ct);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<CreateMfaUserResponse>(Json, ct))!;
    }

    public async Task<(string Id, bool Reused)> CreateBasicUserAsync(string email, string password, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/users/basic",
            new { email, password }, Json, ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return (doc.GetProperty("id").GetString()!, doc.TryGetProperty("reused", out var r) && r.GetBoolean());
    }

    public async Task<bool> UserExistsAsync(string email, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync(
            $"api/admin/test-fixtures/users/exists?email={Uri.EscapeDataString(email)}", ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return doc.GetProperty("exists").GetBoolean();
    }

    public async Task SetRemainingRecoveryCodesAsync(string userId, int count, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/recovery-codes/set-count",
            new { count }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task MarkRecoveryCodeUsedAsync(string userId, string recoveryCode, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/recovery-codes/mark-used",
            new { recoveryCode }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task<string> IssueFreshRecoveryCodeAsync(string userId, CancellationToken ct = default)
    {
        var resp = await _http.PostAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/recovery-codes/issue-fresh",
            content: null, ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return doc.GetProperty("recoveryCode").GetString()!;
    }

    public async Task<bool> CheckRecoveryCodeAsync(string userId, string code, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/recovery-codes/check?code={Uri.EscapeDataString(code)}", ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return doc.GetProperty("valid").GetBoolean();
    }

    public async Task<int> GetRecoveryCodeCountAsync(string userId, CancellationToken ct = default)
    {
        var resp = await _http.GetAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/recovery-codes/count", ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return doc.GetProperty("count").GetInt32();
    }

    public async Task<string> EnableMfaForUserAsync(string userId, CancellationToken ct = default)
    {
        var resp = await _http.PostAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/enable",
            content: null, ct);
        resp.EnsureSuccessStatusCode();
        var doc = await resp.Content.ReadFromJsonAsync<JsonElement>(Json, ct);
        return doc.GetProperty("totpSecret").GetString()!;
    }

    public async Task DisableMfaForUserAsync(string userId, CancellationToken ct = default)
    {
        var resp = await _http.PostAsync(
            $"api/admin/test-fixtures/mfa/users/{Uri.EscapeDataString(userId)}/disable",
            content: null, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task CleanupIdentityUsersAsync(IReadOnlyList<string> userIds, CancellationToken ct = default)
    {
        if (userIds.Count == 0) return;
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/mfa/users/cleanup",
            new { userIds }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task CreateTrustedDevicesAsync(string userId, int count, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync(
            "api/admin/test-fixtures/mfa/trusted-devices",
            new { userId, count }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    // ── SignalR hub broadcast ───────────────────────────────────────────

    public async Task SignalRScraperStatusAsync(string scraperId, string status, object? details, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/status",
            new { scraperId, status, details }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRScraperProgressAsync(string scraperId, object progress, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/progress",
            new { scraperId, progress }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRScraperStartedAsync(string scraperId, object? payload, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/started",
            new { scraperId, payload }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRScraperCompletedAsync(string scraperId, object? payload, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/completed",
            new { scraperId, payload }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRScraperErrorAsync(string scraperId, object? payload, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/error",
            new { scraperId, payload }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRScraperSubscriptionNotificationAsync(int scraperId, string status, object? details, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/scraper/subscription-notification",
            new { scraperId, status, details }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRNotificationUserAsync(string userId, object notification, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/notification/user",
            new { userId, notification }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRNotificationAllAsync(object notification, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/notification/all",
            new { notification }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRNotificationAdminsAsync(object notification, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/notification/admins",
            new { notification }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRPriceAlertAsync(string? userId, object alertData, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/price-alert",
            new { userId, alertData }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRPriceDropAsync(string? userId, int boatId, decimal oldPrice, decimal newPrice, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/price-drop",
            new { userId, boatId, oldPrice, newPrice }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRPriceUpdateAsync(int boatId, decimal newPrice, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/price-update",
            new { boatId, newPrice }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRMarketTrendAsync(string category, object trendData, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/market-trend",
            new { category, trendData }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRAlertTriggeredAsync(string? userId, int alertId, string alertName, int matchCount, object[] boats, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/alert-triggered",
            new { userId, alertId, alertName, matchCount, boats }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRSemanticAnalysisStartedAsync(string analysisId, object? data, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/semantic/analysis-started",
            new { analysisId, data }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRSemanticAnalysisCompletedAsync(string analysisId, object? data, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/semantic/analysis-completed",
            new { analysisId, data }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRSemanticClusteringAsync(string analysisId, object data, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/semantic/clustering",
            new { analysisId, data }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRSemanticRecommendationsAsync(string userId, object data, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/semantic/recommendations",
            new { userId, data }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }

    public async Task SignalRSemanticMarketIntelligenceAsync(string scraperId, string status, object? details, CancellationToken ct = default)
    {
        var resp = await _http.PostAsJsonAsync("api/admin/test-fixtures/signalr/semantic/market-intelligence",
            new { scraperId, status, details }, Json, ct);
        resp.EnsureSuccessStatusCode();
    }
}
