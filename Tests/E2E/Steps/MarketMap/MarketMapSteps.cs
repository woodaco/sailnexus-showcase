using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.MarketMap;

/// <summary>
/// Step bindings for MarketMap.feature (/app/market-map). The Background
/// steps (AI-subscribed login, clustered seed listings) live in
/// <see cref="ClusterDiscoverySteps"/>; navigation, URL and admin-login
/// steps are the shared ones. Everything here is scoped to the feature so
/// the generic wording ("the heading … should be visible", "a toast
/// notification … should appear") cannot collide with other features.
///
/// The segments come from <c>E2EClusterSeeder</c> (Default and
/// AdminAnalytics scenarios). The empty-state scenario is tagged
/// <c>@sparse-catalog</c>, which reseeds the Subscription scenario: the
/// same users and plans with a couple of listings and no clusters.
/// </summary>
[Binding]
[Scope(Feature = "Market Map")]
public sealed class MarketMapSteps
{
    private const int TimeoutMs = 15_000;
    private const string DocumentStatusKey = "MarketMap.DocumentStatus";
    private const string ConsoleErrorsKey = "MarketMap.ConsoleErrors";
    private const string ReclusterResponseKey = "MarketMap.ReclusterResponse";

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public MarketMapSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    private E2ETestServerFixture ServerFixture =>
        _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private E2EApiProbe Probe => new(_scenarioContext, _featureContext);

    private List<string> ConsoleErrors => _scenarioContext.Get<List<string>>(ConsoleErrorsKey);

    // ─── Hooks ───────────────────────────────────────────────────────

    /// <summary>
    /// The shared "I navigate to" step discards the document response, so
    /// record every main-frame navigation status and every console error
    /// raised while the browser is on the Market Map. Runs after
    /// ScenarioHooks has created the page (Order 10).
    /// </summary>
    [BeforeScenario(Order = 50)]
    public void CaptureNavigationAndConsole()
    {
        var errors = new List<string>();
        _scenarioContext[ConsoleErrorsKey] = errors;
        var page = Page;
        page.Response += (_, response) =>
        {
            if (response.Request.IsNavigationRequest && response.Frame == page.MainFrame)
            {
                _scenarioContext[DocumentStatusKey] = response.Status;
            }
        };
        page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase)
                && page.Url.Contains("/app/market-map", StringComparison.OrdinalIgnoreCase))
            {
                lock (errors) errors.Add(message.Text);
            }
        };
    }

    // ─── Page load ───────────────────────────────────────────────────

    /// <summary>
    /// The SPA is served by a static fallback, so an unknown client route
    /// still answers its document with 200; the app then renders the
    /// status itself (the /app catch-all 404 page or an +error boundary),
    /// and those pages mark it with <c>data-route-status</c>. The status
    /// the user gets is the document status when that is an error,
    /// otherwise the status the router rendered (200 when none).
    /// </summary>
    [Then(@"^the page should load with HTTP (\d{3})$")]
    public async Task ThenThePageShouldLoadWithHttpStatus(int expected)
    {
        Assert.True(_scenarioContext.TryGetValue(DocumentStatusKey, out int documentStatus),
            "no main-frame navigation was recorded");

        int rendered = documentStatus;
        if (documentStatus < 400)
        {
            await Page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = TimeoutMs });
            // The app shell must have rendered something before "no
            // status marker" can mean 200.
            await Assertions.Expect(Page.Locator("h1").First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
            var marker = Page.Locator("[data-route-status]");
            rendered = await marker.CountAsync() > 0
                ? int.Parse(await marker.First.GetAttributeAsync("data-route-status") ?? "0")
                : 200;
        }

        Assert.True(rendered == expected,
            $"expected {Page.Url} to load with HTTP {expected}, got {rendered} (document {documentStatus}, title '{await Page.TitleAsync()}')");
    }

    [Then(@"^the heading ""([^""]+)"" should be visible$")]
    public async Task ThenTheHeadingShouldBeVisible(string heading)
    {
        await Assertions.Expect(Page.GetByRole(AriaRole.Heading, new() { Name = heading, Exact = true }).First)
            .ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [Then(@"^the headline scatter chart should be visible$")]
    public async Task ThenTheHeadlineScatterShouldBeVisible()
    {
        var scatter = Page.GetByTestId("market-map-scatter");
        await Assertions.Expect(scatter).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(scatter.Locator("canvas")).ToHaveCountAsync(1, new() { Timeout = TimeoutMs });
    }

    [Then(@"^the segment chips bar should list at least (\d+) segments$")]
    public async Task ThenTheSegmentChipsBarShouldListAtLeast(int minimum)
    {
        var chips = Page.GetByTestId("segment-chips-bar").GetByTestId("segment-chip");
        await Assertions.Expect(chips.First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        var count = await chips.CountAsync();
        Assert.True(count >= minimum, $"expected at least {minimum} segment chips, found {count}");
    }

    [Then(@"^there should be no console errors$")]
    public async Task ThenThereShouldBeNoConsoleErrors()
    {
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle, new() { Timeout = TimeoutMs });
        string[] errors;
        lock (ConsoleErrors) errors = ConsoleErrors.ToArray();
        Assert.True(errors.Length == 0,
            $"console errors on the Market Map:\n  {string.Join("\n  ", errors)}");
    }

    // ─── Favorites (Your Match rail) ─────────────────────────────────

    [Given(@"^I have favorited (\d+) boats? spanning (\d+) segments$")]
    public async Task GivenIHaveFavoritedBoatsSpanningSegments(int boats, int segments)
    {
        Assert.True(boats >= segments, "cannot spread fewer boats than segments");
        await ClearFavoritesAsync();

        var segmentIds = await ListSegmentIdsAsync();
        Assert.True(segmentIds.Count >= segments,
            $"need {segments} seeded segments, the API lists {segmentIds.Count}");

        // One boat per segment first, then top up the first segment, so
        // exactly `segments` distinct segments hold a favorite.
        var picks = new List<int>();
        var perSegment = new List<List<int>>();
        foreach (var segmentId in segmentIds.Take(segments))
        {
            perSegment.Add(await ListSegmentBoatIdsAsync(segmentId));
        }
        for (var i = 0; i < segments; i++)
        {
            Assert.NotEmpty(perSegment[i]);
            picks.Add(perSegment[i][0]);
        }
        var extra = perSegment[0].Skip(1).Take(boats - segments).ToList();
        Assert.True(extra.Count == boats - segments,
            $"segment {segmentIds[0]} has too few boats to favorite {boats - segments} more");
        picks.AddRange(extra);

        foreach (var boatId in picks) await FavoriteAsync(boatId);
        _scenarioContext["MarketMap.ExpectedFavoriteSegments"] = segments;
    }

    [Given(@"^I have favorited (\d+) boats?$")]
    public async Task GivenIHaveFavoritedBoats(int boats)
    {
        await ClearFavoritesAsync();
        var segmentIds = await ListSegmentIdsAsync();
        Assert.NotEmpty(segmentIds);
        var boatIds = await ListSegmentBoatIdsAsync(segmentIds[0]);
        Assert.True(boatIds.Count >= boats, $"segment {segmentIds[0]} has {boatIds.Count} boats, need {boats}");
        foreach (var boatId in boatIds.Take(boats)) await FavoriteAsync(boatId);
    }

    [Then(@"^the Your Match rail should list exactly (\d+) favorite segments$")]
    public async Task ThenTheYourMatchRailShouldListExactly(int expected)
    {
        var entries = Page.GetByTestId("your-match-rail").GetByTestId("your-match-segment");
        await Assertions.Expect(entries).ToHaveCountAsync(expected, new() { Timeout = TimeoutMs });
    }

    [Then(@"^each rail entry should show its favorite count$")]
    public async Task ThenEachRailEntryShouldShowItsFavoriteCount()
    {
        var counts = Page.GetByTestId("your-match-rail").GetByTestId("your-match-segment-count");
        var n = await counts.CountAsync();
        Assert.True(n > 0, "the Your Match rail has no entries");

        var total = 0;
        for (var i = 0; i < n; i++)
        {
            var text = (await counts.Nth(i).InnerTextAsync()).Trim();
            var parts = text.Split('/', StringSplitOptions.TrimEntries);
            Assert.True(parts.Length == 2 && int.TryParse(parts[0], out _) && int.TryParse(parts[1], out _),
                $"rail entry {i} shows '{text}', expected 'favorites / boats in segment'");
            var favorites = int.Parse(parts[0]);
            Assert.True(favorites >= 1, $"rail entry {i} shows {favorites} favorites");
            total += favorites;
        }

        // The rail must account for every favorite seeded by the Given.
        var favoritesResponse = await Probe.GetAsync("api/favorites?page=1&pageSize=200");
        Assert.True(favoritesResponse.EnvelopeOk, favoritesResponse.Describe());
        var expected = favoritesResponse.Items?.GetArrayLength() ?? 0;
        Assert.Equal(expected, total);
    }

    [Then(@"^the Your Match rail should display ""([^""]+)""$")]
    public async Task ThenTheYourMatchRailShouldDisplay(string text)
    {
        await Assertions.Expect(Page.GetByTestId("your-match-prompt"))
            .ToContainTextAsync(text, new() { Timeout = TimeoutMs });
        await Assertions.Expect(Page.GetByTestId("your-match-segment")).ToHaveCountAsync(0);
    }

    // ─── Segment detail ──────────────────────────────────────────────

    [When(@"^I click the first segment chip$")]
    public async Task WhenIClickTheFirstSegmentChip()
    {
        var chip = Page.GetByTestId("segment-chips-bar").GetByTestId("segment-chip").First;
        await Assertions.Expect(chip).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await chip.ClickAsync();
    }

    [Then(@"^the (price|year|length) distribution chart should be visible$")]
    public async Task ThenTheDistributionChartShouldBeVisible(string metric)
    {
        var chart = Page.GetByTestId($"segment-{metric}-chart");
        await Assertions.Expect(chart).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(chart.Locator("canvas")).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [Then(@"^the segment Leaflet map should be visible$")]
    public async Task ThenTheSegmentLeafletMapShouldBeVisible()
    {
        var map = Page.GetByTestId("segment-map");
        await Assertions.Expect(map).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        // Leaflet stamps its container class once the map initialises.
        await Assertions.Expect(map.Locator(".leaflet-pane").First).ToBeAttachedAsync(new() { Timeout = TimeoutMs });
    }

    // ─── Boat lookup ─────────────────────────────────────────────────

    [When(@"^I enter a valid boat URL into the lookup box$")]
    public async Task WhenIEnterAValidBoatUrlIntoTheLookupBox()
    {
        var segmentIds = await ListSegmentIdsAsync();
        Assert.NotEmpty(segmentIds);
        var boatId = (await ListSegmentBoatIdsAsync(segmentIds[0])).First();
        _scenarioContext["MarketMap.LookupBoatId"] = boatId;

        var input = Page.GetByTestId("boat-lookup-input");
        await Assertions.Expect(input).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await input.FillAsync($"{ServerFixture.FrontendUrl.TrimEnd('/')}/app/boats/{boatId}");
    }

    [When(@"^I submit the lookup form$")]
    public async Task WhenISubmitTheLookupForm()
    {
        await Page.GetByTestId("boat-lookup-submit").ClickAsync();
        var boatId = _scenarioContext.Get<int>("MarketMap.LookupBoatId");
        await WaitHelper.WaitForNavigationAsync(Page, $"boat={boatId}");
    }

    [Then(@"^the nearest-neighbors list should show ranked boats$")]
    public async Task ThenTheNearestNeighborsListShouldShowRankedBoats()
    {
        var neighbors = Page.GetByTestId("nearest-neighbors-list").GetByTestId("nearest-neighbor");
        await Assertions.Expect(neighbors.First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        var count = await neighbors.CountAsync();
        Assert.True(count >= 2, $"expected a ranked list, got {count} neighbor(s)");
        var lookupBoatId = _scenarioContext.Get<int>("MarketMap.LookupBoatId");
        for (var i = 0; i < count; i++)
        {
            Assert.Equal((i + 1).ToString(), await neighbors.Nth(i).GetAttributeAsync("data-rank"));
            var href = await neighbors.Nth(i).Locator("a").First.GetAttributeAsync("href");
            Assert.False(string.Equals(href, $"/app/boats/{lookupBoatId}", StringComparison.Ordinal),
                "the looked-up boat must not list itself as its own neighbor");
        }
    }

    // ─── Empty state ─────────────────────────────────────────────────

    [Given(@"^the database has fewer than (\d+) active boat listings$")]
    public async Task GivenTheDatabaseHasFewerThanActiveListings(int limit)
    {
        var boats = await Probe.GetAsync("api/boats?page=1&pageSize=1");
        Assert.True(boats.EnvelopeOk, boats.Describe());
        Assert.True(ProbeResponse.TryProp(boats.Data!.Value, "totalCount", out var total),
            $"no totalCount in {boats.Describe()}");
        Assert.True(total.GetInt32() < limit, $"expected fewer than {limit} listings, the API reports {total.GetInt32()}");

        var segments = await Probe.GetAsync("api/marketmap/segments?page=1&pageSize=1");
        Assert.True(segments.EnvelopeOk, segments.Describe());
        Assert.Equal(0, segments.Items?.GetArrayLength() ?? 0);
    }

    [Then(@"^the empty-state copy ""([^""]+)"" should be visible$")]
    public async Task ThenTheEmptyStateCopyShouldBeVisible(string copy)
    {
        var empty = Page.GetByTestId("market-map-empty-state");
        await Assertions.Expect(empty).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(empty).ToHaveAttributeAsync("data-variant", "insufficient");
        await Assertions.Expect(empty).ToContainTextAsync(copy);
    }

    [Then(@"^the ""Browse all listings"" CTA should be visible$")]
    public async Task ThenTheBrowseAllListingsCtaShouldBeVisible()
    {
        var cta = Page.GetByTestId("market-map-browse-all");
        await Assertions.Expect(cta).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(cta).ToHaveAttributeAsync("href", "/app/boats");
    }

    // ─── Admin recluster ─────────────────────────────────────────────

    [When(@"^I open the clustering-controls drawer$")]
    public async Task WhenIOpenTheClusteringControlsDrawer()
    {
        var button = Page.GetByTestId("clustering-controls-button");
        await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await button.ClickAsync();
        await Assertions.Expect(Page.Locator("#algo-select")).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [When(@"^I select ""([^""]+)"" as the algorithm$")]
    public async Task WhenISelectAsTheAlgorithm(string algorithm)
    {
        await Page.Locator("#algo-select").SelectOptionAsync(algorithm);
        // Capture the recluster call the drawer's submit makes.
        _scenarioContext["MarketMap.ReclusterWait"] = Page.WaitForResponseAsync(
            r => r.Url.Contains("/api/marketmap/recluster", StringComparison.OrdinalIgnoreCase)
                 && r.Request.Method == "POST",
            new() { Timeout = TimeoutMs });
    }

    [Then(@"^a SemanticConfigChangeAudit row should be created with ChangeType=""([^""]+)""$")]
    public async Task ThenAnAuditRowShouldBeCreated(string changeType)
    {
        var wait = _scenarioContext.Get<Task<IResponse>>("MarketMap.ReclusterWait");
        var response = await wait;
        Assert.Equal(202, response.Status);
        using var body = JsonDocument.Parse(await response.TextAsync());
        var data = body.RootElement.GetProperty("data");
        var auditId = data.GetProperty("auditId").GetInt32();
        Assert.True(auditId > 0, $"recluster returned audit id {auditId}");

        var audit = await GetAuditAsync(auditId);
        Assert.Equal(changeType, audit.GetProperty("changeType").GetString());
        Assert.Equal(data.GetProperty("analysisId").GetString(), audit.GetProperty("resultingAnalysisId").GetString());
        _scenarioContext[ReclusterResponseKey] = audit;
    }

    /// <summary>
    /// The clustering itself runs in the Python worker against Qdrant and
    /// the LLM, which the E2E stack does not run, so no cluster rows are
    /// written. What the product controls is the request the Hangfire job
    /// is enqueued with: the audit row stores it, and its algorithm must be
    /// the wire name of the one the admin picked.
    /// </summary>
    [Then(@"^the recluster request should carry the algorithm ""([^""]+)""$")]
    public void ThenTheReclusterRequestShouldCarryTheAlgorithm(string wireAlgorithm)
    {
        var audit = _scenarioContext.Get<JsonElement>(ReclusterResponseKey);
        Assert.Equal(wireAlgorithm, audit.GetProperty("algorithm").GetString());
    }

    // ─── Realtime ────────────────────────────────────────────────────

    [When(@"^the clustering worker reports recluster progress$")]
    public async Task WhenTheClusteringWorkerReportsProgress()
    {
        // The SignalR connection starts after the page mounts; retry the
        // broadcast until the page has heard it.
        var status = Page.GetByTestId("market-map-status-line");
        await Assertions.Expect(status).ToBeAttachedAsync(new() { Timeout = TimeoutMs });
        var deadline = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
        while (true)
        {
            await PostFixtureAsync("api/admin/test-fixtures/signalr/semantic/analysis-progress",
                new { analysisId = "e2e-market-map-recluster", stage = "running", percent = 40.0 });
            try
            {
                await Assertions.Expect(status).ToContainTextAsync("Refreshing", new() { Timeout = 1_000 });
                return;
            }
            catch (PlaywrightException) when (DateTime.UtcNow < deadline)
            {
            }
        }
    }

    [Then(@"^the status line should display ""([^""]+)""$")]
    public async Task ThenTheStatusLineShouldDisplay(string text)
    {
        await Assertions.Expect(Page.GetByTestId("market-map-status-line"))
            .ToContainTextAsync(text, new() { Timeout = TimeoutMs });
    }

    [When(@"^the AnalysisCompleted SignalR event fires$")]
    public async Task WhenTheAnalysisCompletedEventFires()
    {
        await PostFixtureAsync("api/admin/test-fixtures/signalr/semantic/analysis-complete",
            new { analysisId = "e2e-market-map-recluster", success = true });
    }

    [Then(@"^a toast notification ""([^""]+)"" should appear$")]
    public async Task ThenAToastNotificationShouldAppear(string title)
    {
        await Assertions.Expect(Page.GetByTestId("notification-toast").Filter(new() { HasText = title }).First)
            .ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    // ─── Boat detail ─────────────────────────────────────────────────

    [Then(@"^the ""Show in Market Map"" button should be visible$")]
    public async Task ThenTheShowInMarketMapButtonShouldBeVisible()
    {
        await Assertions.Expect(Page.GetByTestId("show-in-market-map"))
            .ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [Then(@"^clicking it should route to ""([^""]+)""$")]
    public async Task ThenClickingItShouldRouteTo(string target)
    {
        await Page.GetByTestId("show-in-market-map").ClickAsync();
        await WaitHelper.WaitForNavigationAsync(Page, target);
        var uri = new Uri(Page.Url);
        Assert.Equal(target, uri.PathAndQuery);
    }

    // ─── Helpers ─────────────────────────────────────────────────────

    private async Task<List<string>> ListSegmentIdsAsync()
    {
        var response = await Probe.GetAsync("api/marketmap/segments?page=1&pageSize=50");
        Assert.True(response.EnvelopeOk, response.Describe());
        var items = response.Items;
        Assert.True(items is not null, $"no segment items in {response.Describe()}");
        return items!.Value.EnumerateArray()
            .Select(s => s.GetProperty("id").GetString()!)
            .ToList();
    }

    private async Task<List<int>> ListSegmentBoatIdsAsync(string segmentId)
    {
        var response = await Probe.GetAsync($"api/marketmap/segments/{Uri.EscapeDataString(segmentId)}/boats?page=1&pageSize=50");
        Assert.True(response.EnvelopeOk, response.Describe());
        return response.Items!.Value.EnumerateArray()
            .Select(b => b.GetProperty("boatListingId").GetInt32())
            .ToList();
    }

    private async Task ClearFavoritesAsync()
    {
        var response = await Probe.GetAsync("api/favorites?page=1&pageSize=200");
        Assert.True(response.EnvelopeOk, response.Describe());
        var ids = response.Items?.EnumerateArray()
            .Select(f => f.GetProperty("boatId").GetInt32())
            .ToList() ?? new List<int>();
        foreach (var id in ids)
        {
            var deleted = await Probe.SendAsync(HttpMethod.Delete, $"api/listings/{id}/favorite");
            Assert.True(deleted.StatusCode is >= 200 and < 300, $"unfavorite {id}: {deleted.Describe()}");
        }
    }

    private async Task FavoriteAsync(int boatId)
    {
        var response = await Probe.PostJsonAsync($"api/listings/{boatId}/favorite", null);
        Assert.True(response.StatusCode is >= 200 and < 300, $"favorite {boatId}: {response.Describe()}");
    }

    private async Task<JsonElement> GetAuditAsync(int auditId)
    {
        using var client = FixturesHttpClient();
        var response = await client.GetAsync($"api/admin/test-fixtures/market-map/config-audits/{auditId}");
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"audit {auditId}: {(int)response.StatusCode} {body}");
        using var doc = JsonDocument.Parse(body);
        return doc.RootElement.GetProperty("data").Clone();
    }

    private async Task PostFixtureAsync(string path, object body)
    {
        using var client = FixturesHttpClient();
        var response = await client.PostAsJsonAsync(path, body);
        Assert.True(response.IsSuccessStatusCode,
            $"{path}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    private HttpClient FixturesHttpClient()
    {
        var client = new HttpClient
        {
            BaseAddress = new Uri(ServerFixture.BaseUrl.TrimEnd('/') + "/"),
            Timeout = TimeSpan.FromSeconds(30),
        };
        client.DefaultRequestHeaders.Add("X-API-Key", TestFixturesClient.ResolveApiKey(ServerFixture));
        return client;
    }
}
