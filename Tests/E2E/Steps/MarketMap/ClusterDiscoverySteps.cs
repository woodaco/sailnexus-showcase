using System.Net;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.MarketMap;

/// <summary>
/// Step bindings for the ClusterDiscovery.feature scenarios. Adds the
/// HTTP-level steps the feature needs ("I GET …", "the response should
/// be a JSON array", …) plus the UI testid visibility helpers used by
/// the SimilarBoatsPanel scenarios. Background steps for login and
/// cluster seeding are bound here (previously unbound).
/// </summary>
[Binding]
public sealed class ClusterDiscoverySteps
{
    private const int DefaultTimeoutMs = 15_000;
    private const string LastResponseKey = "ClusterDiscovery.LastResponse";
    private const string LastBodyKey = "ClusterDiscovery.LastBody";
    private const string CapturesKey = "ClusterDiscovery.Captures";

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public ClusterDiscoverySteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    private E2ETestServerFixture ServerFixture =>
        _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private Dictionary<string, string> Captures
    {
        get
        {
            if (!_scenarioContext.TryGetValue(CapturesKey, out Dictionary<string, string>? value)
                || value is null)
            {
                value = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                _scenarioContext[CapturesKey] = value;
            }
            return value;
        }
    }

    private string ResolveCaptures(string input)
    {
        if (string.IsNullOrEmpty(input) || !input.Contains('{')) return input;
        var output = input;
        foreach (var (k, v) in Captures)
        {
            output = output.Replace("{" + k + "}", v, StringComparison.OrdinalIgnoreCase);
        }
        return output;
    }

    // HTTP goes through the shared probe so the request carries the same
    // identity the scenario's Background logged in with (UI login → page
    // localStorage, or API login → ScenarioContext["JwtToken"]).
    private E2EApiProbe Probe => new(_scenarioContext, _featureContext);

    // ─── Background steps ────────────────────────────────────────────

    [Given(@"I am logged in as a user with an active AI subscription")]
    public async Task GivenLoggedInWithAiSubscriptionAsync()
    {
        // Standard user is seeded on the Pro plan by E2ESubscriptionSeeder.
        // Login via UI so the page's localStorage carries the JWT for
        // both the browser and the API probe.
        var authHelper = new AuthenticationHelper(ServerFixture, ServerFixture.FrontendUrl);
        await authHelper.LoginAsStandardUserAsync(Page);
        // Adopt the identity so the probe can resolve a bearer token.
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.StandardUserId, E2ETestServerFixture.StandardUserEmail);
    }

    [Given(@"the database has seed listings clustered into segments")]
    public async Task GivenDatabaseHasSeedListingsClusteredIntoSegments()
    {
        // Verify the cluster seeder has run by hitting the segments endpoint.
        var resp = await Probe.GetAsync("api/clusters/segments?pageSize=1");
        Assert.True(resp.Status == System.Net.HttpStatusCode.OK,
            $"Expected /api/clusters/segments to return 200 after seeding, got {resp.Status}: {E2EApiProbe.Truncate(resp.Body)}");
    }

    // ─── HTTP probe steps ────────────────────────────────────────────

    [When(@"I GET ""([^""]+)""")]
    public async Task WhenIGet(string path)
    {
        var resolved = ResolveCaptures(path).TrimStart('/');
        // Records status + body under LastResponseKey / LastBodyKey.
        await Probe.GetAsync(resolved);
    }

    [When(@"I GET ""([^""]+)"" and capture the first segment key as ""([^""]+)""")]
    public async Task WhenIGetAndCaptureFirstSegmentKey(string path, string captureName)
    {
        await WhenIGet(path);
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        // Unwrap ApiResponse envelope: {success, data:[...]}
        var root = doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data)
            ? data
            : doc.RootElement;
        Assert.True(
            root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0,
            $"Expected a non-empty JSON array from {path}; got {body[..Math.Min(200, body.Length)]}");
        var key = root[0].GetProperty("key").GetString();
        Assert.False(string.IsNullOrEmpty(key), "First segment must expose a non-empty 'key' property");
        Captures[captureName] = key!;
    }

    [Then(@"the response status should be (\d+)")]
    public void ThenResponseStatusShouldBe(int expected)
    {
        var status = (HttpStatusCode)_scenarioContext[LastResponseKey];
        var body = _scenarioContext.TryGetValue(LastBodyKey, out string? b) ? b ?? "" : "";
        Assert.True(expected == (int)status,
            $"expected HTTP {expected}, got {(int)status}: {E2EApiProbe.Truncate(body)}");
    }

    [Then(@"the response should be a JSON array")]
    public void ThenResponseShouldBeJsonArray()
    {
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        // Unwrap ApiResponse envelope: {success, data:[...]}
        JsonElement root;
        if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data))
        {
            root = data;
        }
        else
        {
            root = doc.RootElement;
        }
        Assert.Equal(JsonValueKind.Array, root.ValueKind);
    }

    [Then(@"every item should have keys ""([^""]+)"", ""([^""]+)"", ""([^""]+)""")]
    public void ThenEveryItemShouldHaveThreeKeys(string k1, string k2, string k3)
        => AssertEveryItemHasKeys(k1, k2, k3);

    [Then(@"every item should have keys ""([^""]+)"", ""([^""]+)"", ""([^""]+)"", ""([^""]+)""")]
    public void ThenEveryItemShouldHaveFourKeys(string k1, string k2, string k3, string k4)
        => AssertEveryItemHasKeys(k1, k2, k3, k4);

    private void AssertEveryItemHasKeys(params string[] keys)
    {
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        // Unwrap ApiResponse envelope: {success, data:[...]}
        JsonElement root;
        if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data))
        {
            root = data;
        }
        else
        {
            root = doc.RootElement;
        }
        Assert.Equal(JsonValueKind.Array, root.ValueKind);
        foreach (var item in root.EnumerateArray())
        {
            foreach (var key in keys)
            {
                Assert.True(
                    item.TryGetProperty(key, out _),
                    $"Item missing required key '{key}': {item.GetRawText()[..Math.Min(200, item.GetRawText().Length)]}");
            }
        }
    }

    [Then(@"the array should contain at least (\d+) non-outlier segments")]
    public void ThenArrayShouldContainAtLeastNonOutlierSegments(int min)
    {
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        // Unwrap ApiResponse envelope: {success, data:[...]}
        JsonElement root;
        if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data))
        {
            root = data;
        }
        else
        {
            root = doc.RootElement;
        }
        var count = root.EnumerateArray()
            .Count(e => !e.TryGetProperty("isOutlier", out var v) || !v.GetBoolean());
        Assert.True(count >= min, $"Expected ≥{min} non-outlier segments, got {count}");
    }

    [Then(@"the array should not contain an item with id (\d+)")]
    public void ThenArrayShouldNotContainItemWithId(int id)
    {
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        // Unwrap ApiResponse envelope: {success, data:[...]}
        JsonElement root;
        if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("data", out var data))
        {
            root = data;
        }
        else
        {
            root = doc.RootElement;
        }
        Assert.DoesNotContain(
            root.EnumerateArray(),
            e => e.TryGetProperty("id", out var v) && v.GetInt32() == id);
    }

    [Then(@"the response body should have key ""(.+)"" equal to ""(.+)""")]
    public void ThenResponseBodyKeyEquals(string key, string expected)
    {
        var resolvedExpected = ResolveCaptures(expected);
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty(key, out var prop),
            $"Response body missing key '{key}'");
        Assert.Equal(resolvedExpected, prop.GetString());
    }

    [Then(@"the response body should have key ""(.+)"" of type array")]
    public void ThenResponseBodyKeyOfTypeArray(string key)
    {
        var body = (string)_scenarioContext[LastBodyKey];
        using var doc = JsonDocument.Parse(body);
        Assert.True(doc.RootElement.TryGetProperty(key, out var prop),
            $"Response body missing key '{key}'");
        Assert.Equal(JsonValueKind.Array, prop.ValueKind);
    }

    // ─── UI testid visibility steps ─────────────────────────────────

    [Then(@"the ""(.+)"" testid should be visible")]
    public async Task ThenTestidShouldBeVisible(string testid)
    {
        await Page.Locator($"[data-testid='{testid}']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"the ""(.+)"" testid should NOT be visible")]
    public async Task ThenTestidShouldNotBeVisible(string testid)
    {
        var locator = Page.Locator($"[data-testid='{testid}']");
        // Give the page a beat to settle then assert count == 0.
        await Page.WaitForTimeoutAsync(500);
        var count = await locator.CountAsync();
        Assert.Equal(0, count);
    }

    [Then(@"the panel should list at least (\d+) ""(.+)""")]
    public async Task ThenPanelShouldListAtLeast(int min, string testid)
    {
        var locator = Page.Locator($"[data-testid='{testid}']");
        await locator.First.WaitForAsync(
            new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        var count = await locator.CountAsync();
        Assert.True(count >= min, $"Expected ≥{min} '{testid}' nodes, got {count}");
    }

    // ─── Test-data setup helpers (Given steps) ──────────────────────

    [Given(@"a clustered boat with ID (\d+)")]
    public async Task GivenClusteredBoatWithId(int boatId)
    {
        // Confirm there's a boat with this id, in any cluster within the
        // active analysis. The dev seeder + ClusterDevBootstrap usually
        // satisfy this for boat id 1 in dev/E2E.
        var resp = await Probe.GetAsync($"api/clusters/similar/{boatId}?limit=1");
        Assert.True(
            resp.Status == HttpStatusCode.OK || resp.Status == HttpStatusCode.NotFound,
            $"Probe for clustered boat {boatId} returned unexpected {resp.Status}");
        if (resp.Status == HttpStatusCode.NotFound)
        {
            Assert.Fail(
                $"Boat {boatId} is not in any active cluster — Background seeder must place it there");
        }
    }

    [Given(@"an active boat with ID (\d+) that is NOT in any cluster")]
    public async Task GivenActiveUnclusteredBoatWithId(int boatId)
    {
        var resp = await Probe.GetAsync($"api/clusters/similar/{boatId}?limit=1");
        Assert.True(
            resp.Status == HttpStatusCode.NotFound,
            $"Expected boat {boatId} to be unclustered (404), but got {resp.Status}");
    }
}
