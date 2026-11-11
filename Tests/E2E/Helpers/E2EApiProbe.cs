using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using Xunit;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// One HTTP probe for every step that talks to the backend API directly
/// instead of through the browser ("When I GET …", "When I POST … with
/// body", the hydration checks that read an endpoint back, …).
///
/// Why a shared helper: the HTTP-style scenarios log in through the real
/// login form (AuthenticationHelper), which leaves the JWT in the page's
/// localStorage — nothing ever put it in ScenarioContext. Each steps file
/// grew its own client that looked in a different place, so a scenario
/// whose Given came from one file and whose When came from another went
/// out unauthenticated and failed with a 401 that had nothing to do with
/// the product. This class owns the resolution order:
///   1. ScenarioContext["JwtToken"] (an API login earlier in the scenario)
///   2. the page's localStorage `auth_token` (a UI login)
///   3. an API login for ScenarioContext["CurrentUserEmail"] (the seeded
///      personas share one password)
///   4. anonymous
/// and records every response under the keys ClusterDiscoverySteps
/// already asserts on, so "Then the response status should be …" works
/// no matter which When produced the response.
/// </summary>
public sealed class E2EApiProbe
{
    public const string JwtTokenKey = "JwtToken";
    public const string CurrentUserEmailKey = "CurrentUserEmail";
    public const string CurrentUserIdKey = "CurrentUserId";

    /// <summary>HttpStatusCode of the last probe (ClusterDiscoverySteps' key).</summary>
    public const string LastStatusKey = "ClusterDiscovery.LastResponse";

    /// <summary>Body text of the last probe (ClusterDiscoverySteps' key).</summary>
    public const string LastBodyKey = "ClusterDiscovery.LastBody";

    private const string DefaultWorkerApiKey = "test-api-key-for-e2e";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public E2EApiProbe(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    public string BaseUrl => ServerFixture.BaseUrl.TrimEnd('/') + "/";

    private IPage? PageOrNull =>
        _scenarioContext.TryGetValue("Page", out IPage? page) ? page : null;

    // ─── Identity ───────────────────────────────────────────────────

    /// <summary>
    /// Logs in through the API and makes that identity the scenario's
    /// current principal for every later probe.
    /// </summary>
    public async Task<string> ApiLoginAsync(string email, string? password = null)
    {
        using var client = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(30),
        };
        var body = JsonSerializer.Serialize(new { email, password = password ?? E2ETestFixtureConstants.DefaultPassword });
        using var response = await client.PostAsync("api/auth/login", new StringContent(body, Encoding.UTF8, "application/json"));
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"API login for {email} failed ({(int)response.StatusCode}): {Truncate(text)}");
        using var doc = JsonDocument.Parse(text);
        var hasData = doc.RootElement.TryGetProperty("data", out var data);
        var token = hasData && data.TryGetProperty("token", out var t) ? t.GetString() : null;
        Assert.False(string.IsNullOrEmpty(token), $"login for {email} returned no token: {Truncate(text)}");

        _scenarioContext[JwtTokenKey] = token!;
        _scenarioContext[CurrentUserEmailKey] = email;
        if (hasData && data.TryGetProperty("user", out var user) && user.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String)
        {
            _scenarioContext[CurrentUserIdKey] = id.GetString()!;
        }
        return token!;
    }

    /// <summary>
    /// Records a persona the scenario signed in through the browser (or a
    /// token injected into the page) as the current principal. Any bearer
    /// cached by an earlier <see cref="ApiLoginAsync"/> is dropped so
    /// <see cref="ResolveBearerAsync"/> reads the page's token next time:
    /// otherwise a Background that probed as the standard user would keep
    /// answering for a scenario that then logged in as an admin.
    /// </summary>
    public static void AdoptUiIdentity(ScenarioContext scenarioContext, string? userId, string email)
    {
        scenarioContext.Remove(JwtTokenKey);
        scenarioContext[CurrentUserEmailKey] = email;
        if (string.IsNullOrEmpty(userId)) scenarioContext.Remove(CurrentUserIdKey);
        else scenarioContext[CurrentUserIdKey] = userId;
    }

    /// <summary>
    /// Forgets every identity the scenario has established so later probes
    /// go out anonymous. Clears the page's auth too when a page exists.
    /// </summary>
    public async Task ClearIdentityAsync()
    {
        _scenarioContext.Remove(JwtTokenKey);
        _scenarioContext.Remove(CurrentUserEmailKey);
        _scenarioContext.Remove(CurrentUserIdKey);

        var page = PageOrNull;
        if (page is null) return;
        var frontendUrl = _featureContext.Get<string>("FrontendUrl");
        await new AuthenticationHelper(ServerFixture, frontendUrl).ClearAuthenticationAsync(page);
    }

    /// <summary>
    /// The bearer token for the scenario's current principal, or null when
    /// the scenario has not logged anyone in (see the class remarks for the
    /// resolution order).
    /// </summary>
    public async Task<string?> ResolveBearerAsync()
    {
        if (_scenarioContext.TryGetValue(JwtTokenKey, out string? cached) && !string.IsNullOrEmpty(cached))
        {
            return cached;
        }

        var page = PageOrNull;
        if (page is not null)
        {
            try
            {
                var fromPage = await page.EvaluateAsync<string?>(
                    "() => { try { return localStorage.getItem('auth_token'); } catch { return null; } }");
                if (!string.IsNullOrEmpty(fromPage))
                {
                    _scenarioContext[JwtTokenKey] = fromPage;
                    return fromPage;
                }
            }
            catch (PlaywrightException)
            {
                // page closed / never navigated — localStorage is not reachable
            }
        }

        if (_scenarioContext.TryGetValue(CurrentUserEmailKey, out string? email) && !string.IsNullOrEmpty(email))
        {
            return await ApiLoginAsync(email);
        }

        return null;
    }

    /// <summary>Like <see cref="ResolveBearerAsync"/> but fails the scenario when nobody is logged in.</summary>
    public async Task<string> RequireBearerAsync()
    {
        var token = await ResolveBearerAsync();
        Assert.False(string.IsNullOrEmpty(token), "this step needs a logged-in user but the scenario has no identity (no UI login, no API login)");
        return token!;
    }

    // ─── Clients ────────────────────────────────────────────────────

    /// <summary>
    /// A client for the backend. <paramref name="authenticated"/> attaches
    /// the scenario's bearer when there is one; <paramref name="withCsrf"/>
    /// bootstraps the double-submit token the CSRF middleware demands on
    /// state-changing verbs; <paramref name="withWorkerApiKey"/> sends the
    /// Python-worker API key (the ApiKey authentication scheme).
    /// </summary>
    public async Task<HttpClient> CreateClientAsync(bool authenticated = true, bool withCsrf = false, bool withWorkerApiKey = false, int timeoutSeconds = 60)
    {
        var client = new HttpClient(new HttpClientHandler { UseCookies = false })
        {
            BaseAddress = new Uri(BaseUrl),
            Timeout = TimeSpan.FromSeconds(timeoutSeconds),
        };

        if (authenticated)
        {
            var token = await ResolveBearerAsync();
            if (!string.IsNullOrEmpty(token))
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }
        }

        if (withWorkerApiKey)
        {
            client.DefaultRequestHeaders.Add("X-API-Key", ResolveWorkerApiKey());
        }

        if (withCsrf)
        {
            await ApplyCsrfAsync(client);
        }

        return client;
    }

    private static string ResolveWorkerApiKey()
    {
        var explicitKey = Environment.GetEnvironmentVariable("E2E_FIXTURES_API_KEY");
        if (!string.IsNullOrEmpty(explicitKey)) return explicitKey;
        var pythonKey = Environment.GetEnvironmentVariable("PythonScraperService__ApiKey");
        if (!string.IsNullOrEmpty(pythonKey) && pythonKey != "test-api-key-for-integration-tests") return pythonKey;
        return DefaultWorkerApiKey;
    }

    private static async Task ApplyCsrfAsync(HttpClient client)
    {
        // Double-submit: the middleware compares the cookie with the header.
        using var response = await client.GetAsync("api/auth/csrf-token");
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"csrf-token bootstrap failed ({(int)response.StatusCode}): {Truncate(text)}");
        using var doc = JsonDocument.Parse(text);
        var data = doc.RootElement.GetProperty("data");
        var token = data.GetProperty("token").GetString()!;
        var headerName = data.TryGetProperty("headerName", out var h) ? h.GetString()! : "X-XSRF-TOKEN";
        var cookieName = data.TryGetProperty("cookieName", out var c) ? c.GetString()! : "XSRF-TOKEN";
        client.DefaultRequestHeaders.Add(headerName, token);
        client.DefaultRequestHeaders.Add("Cookie", $"{cookieName}={token}");
    }

    // ─── Requests ───────────────────────────────────────────────────

    /// <summary>
    /// Sends one request and records its status + body as the scenario's
    /// last response. Non-GET verbs get the CSRF double-submit
    /// automatically; <paramref name="jsonBody"/> null means no body.
    /// </summary>
    public async Task<ProbeResponse> SendAsync(
        HttpMethod method,
        string path,
        string? jsonBody = null,
        bool authenticated = true,
        bool withWorkerApiKey = false)
    {
        var needsCsrf = method != HttpMethod.Get && method != HttpMethod.Head;
        using var client = await CreateClientAsync(authenticated, withCsrf: needsCsrf, withWorkerApiKey: withWorkerApiKey);
        using var request = new HttpRequestMessage(method, path.TrimStart('/'));
        if (jsonBody is not null)
        {
            request.Content = new StringContent(jsonBody, Encoding.UTF8, "application/json");
        }
        else if (needsCsrf)
        {
            // Some actions bind [FromBody] and reject a missing content type
            // with a 415 that has nothing to do with the contract under test.
            request.Content = new StringContent("", Encoding.UTF8, "application/json");
        }

        using var response = await client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        return Record(response.StatusCode, body, response.Content.Headers.ContentType?.MediaType);
    }

    public Task<ProbeResponse> GetAsync(string path, bool authenticated = true, bool withWorkerApiKey = false)
        => SendAsync(HttpMethod.Get, path, null, authenticated, withWorkerApiKey);

    public Task<ProbeResponse> PostJsonAsync(string path, object? body, bool authenticated = true)
        => SendAsync(HttpMethod.Post, path, body is null ? null : JsonSerializer.Serialize(body, JsonOptions), authenticated);

    public Task<ProbeResponse> PutJsonAsync(string path, object body, bool authenticated = true)
        => SendAsync(HttpMethod.Put, path, JsonSerializer.Serialize(body, JsonOptions), authenticated);

    /// <summary>Records a response produced elsewhere (e.g. by the browser) as the last response.</summary>
    public ProbeResponse Record(HttpStatusCode status, string body, string? mediaType = null)
    {
        _scenarioContext[LastStatusKey] = status;
        _scenarioContext[LastBodyKey] = body;
        return new ProbeResponse(status, body, mediaType);
    }

    /// <summary>The last recorded response; fails the scenario when no request was made yet.</summary>
    public ProbeResponse Last()
    {
        Assert.True(_scenarioContext.TryGetValue(LastStatusKey, out HttpStatusCode status), "no HTTP request has been made in this scenario yet");
        var body = _scenarioContext.TryGetValue(LastBodyKey, out string? b) ? b ?? "" : "";
        return new ProbeResponse(status, body, null);
    }

    public static string Truncate(string text, int max = 300)
        => text.Length <= max ? text : text[..max] + "…";
}

/// <summary>
/// A recorded response. <see cref="Root"/> is the parsed JSON when the
/// body is JSON; <see cref="Data"/> unwraps the canonical
/// <c>{ success, data }</c> envelope (falling back to the root for bare
/// payloads); <see cref="Items"/> reaches into <c>data.items</c> for the
/// canonical PagedResult and accepts a bare array too.
/// </summary>
public sealed record ProbeResponse(HttpStatusCode Status, string Body, string? MediaType)
{
    public int StatusCode => (int)Status;

    public JsonElement? Root
    {
        get
        {
            if (string.IsNullOrWhiteSpace(Body)) return null;
            try
            {
                using var doc = JsonDocument.Parse(Body);
                return doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }

    public JsonElement? Data
    {
        get
        {
            var root = Root;
            if (root is null) return null;
            if (root.Value.ValueKind == JsonValueKind.Object && TryProp(root.Value, "data", out var data)) return data;
            return root;
        }
    }

    public JsonElement? Items
    {
        get
        {
            var data = Data;
            if (data is null) return null;
            if (data.Value.ValueKind == JsonValueKind.Array) return data;
            if (data.Value.ValueKind == JsonValueKind.Object && TryProp(data.Value, "items", out var items) && items.ValueKind == JsonValueKind.Array) return items;
            return null;
        }
    }

    /// <summary>True when the envelope says <c>success: true</c> (or there is no envelope and the status is 2xx).</summary>
    public bool EnvelopeOk
    {
        get
        {
            var root = Root;
            if (root is { ValueKind: JsonValueKind.Object } r && TryProp(r, "success", out var s) && s.ValueKind is JsonValueKind.True or JsonValueKind.False)
            {
                return s.GetBoolean();
            }
            return StatusCode is >= 200 and < 300;
        }
    }

    public string Describe() => $"{StatusCode}: {E2EApiProbe.Truncate(Body)}";

    /// <summary>Case-insensitive property lookup (the API is camelCase, features often quote PascalCase).</summary>
    public static bool TryProp(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Object) return false;
        if (element.TryGetProperty(name, out value)) return true;
        foreach (var p in element.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        return false;
    }
}
