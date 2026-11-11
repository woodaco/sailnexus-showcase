using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Common;

/// <summary>
/// The generic HTTP-contract vocabulary the T-0688 god-class-split
/// features share ("the backend is up", "I POST … with body", "I receive
/// a 200 OK response", …). Every request goes through
/// <see cref="E2EApiProbe"/> so the scenario's identity (UI login or API
/// login) and the recorded last response are the same ones
/// ClusterDiscoverySteps' "the response status should be …" reads.
/// </summary>
[Binding]
public sealed class HttpContractSteps
{
    private const string ScraperIdKey = "HttpContract.ScraperId";

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private readonly E2EApiProbe _probe;

    public HttpContractSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
        _probe = new E2EApiProbe(scenarioContext, featureContext);
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private AuthenticationHelper Auth => new(ServerFixture, FrontendUrl);

    // ─── Preconditions ──────────────────────────────────────────────

    [Given(@"^(?:the backend is up|the application is running)$")]
    public async Task GivenTheBackendIsUp()
    {
        var response = await _probe.GetAsync("health", authenticated: false);
        Assert.True(response.StatusCode == 200, $"backend health check failed: {response.Describe()}");
    }

    [Given(@"^I am a guest visitor$")]
    public Task GivenIAmAGuestVisitor() => _probe.ClearIdentityAsync();

    [Given(@"^I am authenticated as an admin$")]
    public Task GivenIAmAuthenticatedAsAnAdmin() => _probe.ApiLoginAsync(E2ETestFixtureConstants.AdminUserEmail);

    [Given(@"^I am logged in as a normal user$")]
    public async Task GivenIAmLoggedInAsANormalUser()
    {
        await Auth.LoginAsStandardUserAsync(Page);
        SetCurrentUser(E2ETestFixtureConstants.StandardUserId, E2ETestFixtureConstants.StandardUserEmail);
    }

    [Given(@"^I am logged in as a PRO subscriber$")]
    public async Task GivenIAmLoggedInAsAProSubscriber()
    {
        await Auth.LoginAsProUserAsync(Page);
        SetCurrentUser(E2ETestFixtureConstants.ProUserId, E2ETestFixtureConstants.ProUserEmail);
    }

    [Given(@"^I am logged in as a basic user$")]
    public async Task GivenIAmLoggedInAsABasicUser()
    {
        // The "basic" persona sits on the plan WITHOUT the AI feature, so
        // it is the one that exercises the 402 FEATURE_LOCKED gate.
        await Auth.LoginAsFreeUserAsync(Page);
        SetCurrentUser(E2ETestFixtureConstants.BasicUserId, E2ETestFixtureConstants.BasicUserEmail);
    }

    private void SetCurrentUser(string id, string email)
        => E2EApiProbe.AdoptUiIdentity(_scenarioContext, id, email);

    // ─── Requests ───────────────────────────────────────────────────

    [When(@"^I GET the backend health endpoint$")]
    public Task WhenIGetTheBackendHealthEndpoint() => _probe.GetAsync("health", authenticated: false);

    [When(@"^I GET ""([^""]+)"" with the worker API key$")]
    public Task WhenIGetWithTheWorkerApiKey(string path)
        => _probe.GetAsync(path, authenticated: false, withWorkerApiKey: true);

    [When(@"^I POST (?:to )?""([^""]+)"" with (?:JSON|body):?$")]
    public Task WhenIPostWithBody(string path, string body)
        => _probe.SendAsync(HttpMethod.Post, path, body.Trim());

    [When(@"^I POST to ""([^""]+)"" with no body$")]
    public Task WhenIPostWithNoBody(string path) => _probe.SendAsync(HttpMethod.Post, path);

    [Given(@"^a scraper configuration exists with a reachable target URL$")]
    public async Task GivenAScraperConfigurationExists()
    {
        var response = await _probe.GetAsync("api/scrapers?page=1&pageSize=1");
        Assert.True(response.StatusCode == 200, $"GET /api/scrapers: {response.Describe()}");
        var items = response.Items;
        Assert.True(items is { } list && list.GetArrayLength() > 0, $"no scraper configuration is seeded: {response.Describe()}");
        var first = items!.Value[0];
        Assert.True(ProbeResponse.TryProp(first, "id", out var id) && id.ValueKind == JsonValueKind.Number, "scraper row has no integer id");
        var scraperId = id.GetInt32();
        Assert.True(ProbeResponse.TryProp(first, "targetUrl", out var url) && !string.IsNullOrWhiteSpace(url.GetString()),
            "seeded scraper has no targetUrl — the health probe would have nothing to reach");
        _scenarioContext.Set(scraperId, ScraperIdKey);
    }

    [When(@"^I POST a health-check probe through ScraperManagementController$")]
    public Task WhenIPostAHealthCheckProbe()
    {
        var scraperId = _scenarioContext.Get<int>(ScraperIdKey);
        return _probe.PostJsonAsync($"api/scrapers/{scraperId}/test", new { });
    }

    // ─── Assertions ─────────────────────────────────────────────────

    [Then(@"^I receive a (\d+) (?:OK )?response$")]
    public void ThenIReceiveAResponse(int expected)
    {
        var last = _probe.Last();
        Assert.True(last.StatusCode == expected, $"expected HTTP {expected}, got {last.Describe()}");
    }

    [Then(@"^I receive a non-5xx response$")]
    public void ThenIReceiveANon5xxResponse()
    {
        var last = _probe.Last();
        Assert.True(last.StatusCode < 500, $"expected a non-5xx response, got {last.Describe()}");
    }

    [Then(@"^the response status should be one of ([\d, ]+)$")]
    public void ThenTheResponseStatusShouldBeOneOf(string list)
    {
        var allowed = list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(int.Parse).ToArray();
        var last = _probe.Last();
        Assert.True(allowed.Contains(last.StatusCode), $"expected one of [{string.Join(", ", allowed)}], got {last.Describe()}");
    }

    [Then(@"^the response body should include a ""([^""]+)"" field$")]
    public void ThenTheResponseBodyShouldIncludeAField(string field)
    {
        var last = _probe.Last();
        var data = last.Data;
        Assert.True(data is { ValueKind: JsonValueKind.Object } d && ProbeResponse.TryProp(d, field, out _),
            $"response has no \"{field}\" field (looked in the envelope's data and at the root): {last.Describe()}");
    }

    [Then(@"^the response body should be a non-empty JSON array$")]
    public void ThenTheResponseBodyShouldBeANonEmptyJsonArray()
    {
        var last = _probe.Last();
        Assert.True(last.Items is { } items && items.GetArrayLength() > 0,
            $"response carries no non-empty JSON array (root, data, or data.items): {last.Describe()}");
    }

    [Then(@"^the response body should include the fields (.+)$")]
    public void ThenTheResponseBodyShouldIncludeTheFields(string quotedList)
    {
        // `"overallScore", "priceScore" and "conditionScore"` → the quoted names.
        var fields = System.Text.RegularExpressions.Regex.Matches(quotedList, "\"([^\"]+)\"")
            .Select(m => m.Groups[1].Value)
            .ToList();
        Assert.NotEmpty(fields);
        var last = _probe.Last();
        var data = last.Data;
        Assert.True(data is { ValueKind: JsonValueKind.Object }, $"response body is not a JSON object: {last.Describe()}");
        var missing = fields.Where(f => !ProbeResponse.TryProp(data!.Value, f, out _)).ToList();
        Assert.True(missing.Count == 0, $"response is missing field(s) {string.Join(", ", missing)}: {last.Describe()}");
    }

    [Then(@"^the response body should be a JSON array \(possibly empty\)$")]
    public void ThenTheResponseBodyShouldBeAJsonArray()
    {
        // The canonical list contract is the ApiResponse<PagedResult<T>>
        // envelope (CLAUDE.md "API conventions"): data.items is the array.
        // A bare array or a bare data array is accepted too so the step
        // documents the shape rather than the wrapping.
        var last = _probe.Last();
        Assert.True(last.Items is not null, $"response carries no JSON array (root, data, or data.items): {last.Describe()}");
    }
}
