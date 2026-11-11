using System.Diagnostics;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Wave0;

/// <summary>
/// "Page still hydrates after the manager split" bindings for the T-0688
/// admin / config-family / config-llm features. Each scenario opens the
/// admin page the way an operator would and then asserts that the page's
/// own request to the endpoint under test came back as a successful
/// envelope. That is the regression these features guard: a manager
/// split that dropped a DI registration, moved a URL or lost the
/// [Authorize] gate shows up as that request failing (500 / 404 / 401)
/// while the page shell still renders — a pure DOM check would miss it.
///
/// Every response the page makes is recorded from the moment of
/// navigation, so a request that finished before the assertion polled
/// is still seen.
/// </summary>
[Binding]
public sealed class AdminPageHydrationSteps
{
    private const string ResponsesKey = "Hydration.Responses";
    private const string DiagnosticsKey = "Hydration.Diagnostics";
    private const string AuditedActionKey = "Hydration.AuditedAction";
    private const int HydrationTimeoutMs = 30_000;

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private readonly E2EApiProbe _probe;

    public AdminPageHydrationSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
        _probe = new E2EApiProbe(scenarioContext, featureContext);
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    // ─── Recorded responses ─────────────────────────────────────────

    private sealed class Recorded
    {
        public required string Url { get; init; }
        public required int Status { get; init; }
        public required Task<string> Body { get; init; }
    }

    /// <summary>
    /// Everything the browser did that is NOT a completed /api/ response:
    /// requests still in flight, transport-level failures (chunk 404s,
    /// aborted fetches) and console errors. Only read when an assertion
    /// times out — it turns "the page never requested X" into a statement
    /// about WHY (never asked vs. asked and the backend never answered vs.
    /// the page itself failed to load).
    /// </summary>
    private sealed class Diagnostics
    {
        public HashSet<string> PendingApiRequests { get; } = new();
        public List<string> FailedRequests { get; } = new();
        public List<string> ConsoleErrors { get; } = new();
    }

    private Diagnostics PageDiagnostics
    {
        get
        {
            if (!_scenarioContext.TryGetValue(DiagnosticsKey, out Diagnostics? diag) || diag is null)
            {
                diag = new Diagnostics();
                _scenarioContext[DiagnosticsKey] = diag;
                Page.Request += (_, request) =>
                {
                    if (!request.Url.Contains("/api/", StringComparison.OrdinalIgnoreCase)) return;
                    lock (diag) diag.PendingApiRequests.Add($"{request.Method} {request.Url}");
                };
                Page.Response += (_, response) =>
                {
                    lock (diag) diag.PendingApiRequests.Remove($"{response.Request.Method} {response.Url}");
                };
                Page.RequestFailed += (_, request) =>
                {
                    lock (diag)
                    {
                        diag.PendingApiRequests.Remove($"{request.Method} {request.Url}");
                        diag.FailedRequests.Add($"{request.Method} {request.Url} -> {request.Failure ?? "unknown"}");
                    }
                };
                Page.Console += (_, message) =>
                {
                    if (!string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase)) return;
                    lock (diag) diag.ConsoleErrors.Add(E2EApiProbe.Truncate(message.Text));
                };
            }
            return diag;
        }
    }

    private async Task<string> DescribePageStateAsync()
    {
        var diag = PageDiagnostics;
        string pending, failed, console;
        lock (diag)
        {
            pending = diag.PendingApiRequests.Count == 0 ? "  (none)" : string.Join("\n", diag.PendingApiRequests.Select(r => "  " + r));
            failed = diag.FailedRequests.Count == 0 ? "  (none)" : string.Join("\n", diag.FailedRequests.Take(20).Select(r => "  " + r));
            console = diag.ConsoleErrors.Count == 0 ? "  (none)" : string.Join("\n", diag.ConsoleErrors.Take(20).Select(r => "  " + r));
        }

        string title, mainText;
        try { title = await Page.TitleAsync(); } catch (PlaywrightException e) { title = $"<unavailable: {e.Message}>"; }
        try
        {
            mainText = await Page.EvaluateAsync<string>(
                "() => ((document.querySelector('main') ?? document.body)?.innerText ?? '').replace(/\\s+/g, ' ').slice(0, 400)");
        }
        catch (PlaywrightException e) { mainText = $"<unavailable: {e.Message}>"; }

        return $"page url: {Page.Url}\npage title: {title}\nvisible text: {mainText}\n" +
               $"/api/ requests still in flight:\n{pending}\nfailed requests:\n{failed}\nconsole errors:\n{console}";
    }

    private List<Recorded> Responses
    {
        get
        {
            if (!_scenarioContext.TryGetValue(ResponsesKey, out List<Recorded>? list) || list is null)
            {
                list = new List<Recorded>();
                _scenarioContext[ResponsesKey] = list;
                _ = PageDiagnostics; // attach the failure-diagnostics listeners alongside the recorder
                Page.Response += (_, response) =>
                {
                    if (!response.Url.Contains("/api/", StringComparison.OrdinalIgnoreCase)) return;
                    var body = Task.Run(async () =>
                    {
                        try { return await response.TextAsync(); }
                        catch (PlaywrightException) { return ""; }
                    });
                    lock (list)
                    {
                        list.Add(new Recorded { Url = response.Url, Status = response.Status, Body = body });
                    }
                };
            }
            return list;
        }
    }

    private async Task NavigateAsync(string path)
    {
        _ = Responses; // attach the recorder before the first navigation
        await Page.GotoAsync(FrontendUrl.TrimEnd('/') + path, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = HydrationTimeoutMs,
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
        await WaitHelper.WaitForSvelteAsync(Page);
    }

    /// <summary>
    /// Waits until the page has received a successful envelope from an
    /// endpoint whose URL contains <paramref name="urlFragment"/> and
    /// returns its parsed body. Fails with the failing responses to that
    /// URL when the page only ever got errors, or with the list of API
    /// calls it did make when it never asked at all.
    /// </summary>
    private async Task<ProbeResponse> HydratedAsync(string urlFragment, string? excludeFragment = null, int timeoutMs = HydrationTimeoutMs)
    {
        var responses = Responses;
        var sw = Stopwatch.StartNew();
        bool Matches(Recorded r) =>
            r.Url.Contains(urlFragment, StringComparison.OrdinalIgnoreCase)
            && (excludeFragment is null || !r.Url.Contains(excludeFragment, StringComparison.OrdinalIgnoreCase));
        while (true)
        {
            Recorded[] snapshot;
            lock (responses) snapshot = responses.ToArray();

            foreach (var r in snapshot.Where(Matches))
            {
                if (r.Status is < 200 or >= 300) continue;
                var body = await r.Body;
                var parsed = new ProbeResponse((System.Net.HttpStatusCode)r.Status, body, null);
                if (parsed.EnvelopeOk)
                {
                    _probe.Record(parsed.Status, body);
                    return parsed;
                }
            }

            if (sw.ElapsedMilliseconds > timeoutMs)
            {
                var failed = snapshot.Where(Matches).ToArray();
                if (failed.Length > 0)
                {
                    var detail = string.Join("\n", failed.Select(r => $"  {r.Status} {r.Url}: {E2EApiProbe.Truncate(r.Body.IsCompletedSuccessfully ? r.Body.Result : "")}"));
                    Assert.Fail($"the page called {urlFragment} but never got a successful envelope:\n{detail}");
                }
                var calls = string.Join("\n", snapshot.Select(r => $"  {r.Status} {r.Url}").Distinct().Take(40));
                var state = await DescribePageStateAsync();
                Assert.Fail($"the page never got a response for {urlFragment} within {timeoutMs} ms. API calls it completed:\n{calls}\n{state}");
            }
            await Task.Delay(250);
        }
    }

    private static void AssertNonEmptyData(ProbeResponse response, string what)
    {
        var data = response.Data;
        Assert.True(data is { } d && d.ValueKind is JsonValueKind.Object or JsonValueKind.Array, $"{what}: envelope has no data: {response.Describe()}");
        if (data!.Value.ValueKind == JsonValueKind.Object)
        {
            Assert.True(data.Value.EnumerateObject().Any(), $"{what}: data object is empty: {response.Describe()}");
        }
    }

    private static void AssertPaged(ProbeResponse response, string what)
    {
        Assert.True(response.Items is not null, $"{what}: expected the canonical PagedResult (data.items): {response.Describe()}");
    }

    // ═══ Admin analytics / audit (T-0688-god-class-split-admin) ══════

    [When(@"^I navigate to the admin analytics dashboard$")]
    public Task WhenINavigateToTheAdminAnalyticsDashboard() => NavigateAsync("/admin/analytics");

    [Then(@"^the analytics overview card should be populated$")]
    public async Task ThenTheAnalyticsOverviewCardShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/admin/analytics/overview"), "analytics overview");

    [Then(@"^the scraper statistics table should render$")]
    public async Task ThenTheScraperStatisticsTableShouldRender()
        => AssertNonEmptyData(await HydratedAsync("/api/admin/analytics/scrapers"), "scraper statistics");

    [Then(@"^the data quality breakdown should be visible$")]
    public async Task ThenTheDataQualityBreakdownShouldBeVisible()
        => AssertNonEmptyData(await HydratedAsync("/api/admin/analytics/quality"), "data quality");

    [Then(@"^the performance metrics panel should be visible$")]
    public async Task ThenThePerformanceMetricsPanelShouldBeVisible()
        => AssertNonEmptyData(await HydratedAsync("/api/admin/analytics/performance"), "performance metrics");

    [Then(@"^the data volume chart should display 7 days$")]
    public async Task ThenTheDataVolumeChartShouldDisplay7Days()
    {
        var response = await HydratedAsync("/api/admin/analytics/volume-stats");
        var data = response.Data!.Value;
        Assert.True(ProbeResponse.TryProp(data, "labels", out var labels) && labels.ValueKind == JsonValueKind.Array,
            $"volume-stats has no labels array: {response.Describe()}");
        Assert.True(labels.GetArrayLength() == 7, $"volume-stats should cover 7 days, got {labels.GetArrayLength()} labels: {response.Describe()}");
    }

    [Then(@"^the scraper run history should render$")]
    public async Task ThenTheScraperRunHistoryShouldRender()
    {
        // The run-history widget (RecentScraperRunsTable) lives on the admin
        // overview dashboard, not under /admin/analytics — the analytics
        // route only loads overview/scrapers/quality/performance.
        await NavigateAsync("/admin");
        AssertPaged(await HydratedAsync("/api/admin/analytics/scraper-runs"), "scraper runs");
    }

    [When(@"^I navigate to the admin audit log page$")]
    public Task WhenINavigateToTheAdminAuditLogPage() => NavigateAsync("/admin/audit");

    [Then(@"^the audit log table should render$")]
    public async Task ThenTheAuditLogTableShouldRender()
        => AssertPaged(await HydratedAsync("/api/admin/audit?"), "audit log");

    [Then(@"^the audit statistics widget should be visible$")]
    public async Task ThenTheAuditStatisticsWidgetShouldBeVisible()
        => AssertNonEmptyData(await HydratedAsync("/api/admin/audit/statistics"), "audit statistics");

    [When(@"^I trigger an audited admin action$")]
    public async Task WhenITriggerAnAuditedAdminAction()
    {
        // POST /api/user/{id}/reset-password is one of the seven
        // IAdminAuditWriter.LogAdminActionAsync call sites the feature names
        // (UserRolesController). Resetting the seeded disabled user's
        // password to the shared fixture password changes nothing the other
        // scenarios rely on, but still writes an "AdminPasswordReset" row.
        var response = await _probe.PostJsonAsync(
            $"api/user/{E2ETestFixtureConstants.DisabledUserId}/reset-password",
            new { newPassword = E2ETestFixtureConstants.DefaultPassword });
        Assert.True(response.StatusCode == 200, $"admin password reset failed: {response.Describe()}");
        _scenarioContext.Set("AdminPasswordReset", AuditedActionKey);
    }

    [Then(@"^the most recent audit entry should reflect that action$")]
    public async Task ThenTheMostRecentAuditEntryShouldReflectThatAction()
    {
        var expectedAction = _scenarioContext.Get<string>(AuditedActionKey);
        var response = await _probe.GetAsync("api/admin/audit?page=1&pageSize=1");
        Assert.True(response.StatusCode == 200, $"GET /api/admin/audit: {response.Describe()}");
        var items = response.Items;
        Assert.True(items is { } list && list.GetArrayLength() == 1, $"audit log is empty after an audited action: {response.Describe()}");
        var newest = items!.Value[0];
        Assert.True(ProbeResponse.TryProp(newest, "action", out var action) && action.GetString() == expectedAction,
            $"newest audit entry is not the {expectedAction} just performed: {newest}");
        Assert.True(ProbeResponse.TryProp(newest, "userId", out var userId) && userId.GetString() == E2ETestFixtureConstants.AdminUserId,
            $"newest audit entry is not attributed to the admin who acted: {newest}");
    }

    // ═══ Configuration family (T-0688-god-class-split-config-family) ═

    [When(@"^I navigate to the tool calling configuration admin page$")]
    public Task WhenINavigateToTheToolCallingConfigurationAdminPage() => NavigateAsync("/admin/config/ai/tool-calling");

    [Then(@"^the tool calling configuration form should be populated$")]
    public async Task ThenTheToolCallingConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/toolcallingconfiguration"), "tool calling configuration");

    // The image-processing, scraper-service, service-URL, resilience and
    // system-settings forms are all sections of the one system
    // configuration page (/admin/config/system), which hydrates every
    // section on load.
    [When(@"^I navigate to the image processing configuration admin page$")]
    public Task WhenINavigateToTheImageProcessingConfigurationAdminPage() => NavigateAsync("/admin/config/system#image-processing");

    [Then(@"^the image processing configuration form should be populated$")]
    public async Task ThenTheImageProcessingConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/imageprocessingconfiguration"), "image processing configuration");

    [When(@"^I navigate to the scraping behavior configuration admin page$")]
    public Task WhenINavigateToTheScrapingBehaviorConfigurationAdminPage() => NavigateAsync("/admin/scraper-config/behavior");

    [Then(@"^the scraping behavior configuration form should be populated$")]
    public async Task ThenTheScrapingBehaviorConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/scrapingbehaviorconfiguration"), "scraping behavior configuration");

    [When(@"^I navigate to the scraper service configuration admin page$")]
    public Task WhenINavigateToTheScraperServiceConfigurationAdminPage() => NavigateAsync("/admin/config/system#scraper-service");

    [Then(@"^the scraper service configuration form should be populated$")]
    public async Task ThenTheScraperServiceConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/scraperserviceconfiguration"), "scraper service configuration");

    [When(@"^I navigate to the service url configuration admin page$")]
    public Task WhenINavigateToTheServiceUrlConfigurationAdminPage() => NavigateAsync("/admin/config/system#service-urls");

    [Then(@"^the service url configuration form should be populated$")]
    public async Task ThenTheServiceUrlConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/serviceurlconfiguration"), "service url configuration");

    [When(@"^I navigate to the proxy provider configuration admin page$")]
    public Task WhenINavigateToTheProxyProviderConfigurationAdminPage() => NavigateAsync("/admin/config/proxy-providers");

    [Then(@"^the proxy provider list should render$")]
    public async Task ThenTheProxyProviderListShouldRender()
    {
        // An empty provider list is a valid state for the E2E database; the
        // contract is that the endpoint answers with a successful envelope.
        var response = await HydratedAsync("/api/proxyproviderconfiguration");
        Assert.True(response.Data is not null, $"proxy providers: {response.Describe()}");
    }

    [When(@"^I navigate to the quality thresholds configuration admin page$")]
    public Task WhenINavigateToTheQualityThresholdsConfigurationAdminPage() => NavigateAsync("/admin/scraper-config/quality");

    [Then(@"^the quality thresholds configuration form should be populated$")]
    public async Task ThenTheQualityThresholdsConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/qualitythresholdsconfiguration"), "quality thresholds configuration");

    [When(@"^I navigate to the resilience configuration admin page$")]
    public Task WhenINavigateToTheResilienceConfigurationAdminPage() => NavigateAsync("/admin/config/system#resilience");

    [Then(@"^the resilience configuration form should be populated$")]
    public async Task ThenTheResilienceConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/resilienceconfiguration"), "resilience configuration");

    [When(@"^I navigate to the system settings admin page$")]
    public Task WhenINavigateToTheSystemSettingsAdminPage() => NavigateAsync("/admin/config/system");

    [Then(@"^the system settings form should be populated$")]
    public async Task ThenTheSystemSettingsFormShouldBePopulated()
    {
        // "/api/systemsettings" also prefixes the history routes; the form
        // hydrates from the bare resource.
        var response = await HydratedAsync("/api/systemsettings", excludeFragment: "/history");
        AssertNonEmptyData(response, "system settings");
    }

    [When(@"^I trigger a configuration export from the admin panel$")]
    public async Task WhenITriggerAConfigurationExportFromTheAdminPanel()
    {
        await NavigateAsync("/admin/settings/import-export");
        var button = Page.GetByTestId("export-download-button");
        await button.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = HydrationTimeoutMs });

        // The page fetches /api/configuration/export/download with the JWT and
        // hands the bytes to the browser as a download.
        var download = await Page.RunAndWaitForDownloadAsync(
            () => button.ClickAsync(),
            new PageRunAndWaitForDownloadOptions { Timeout = HydrationTimeoutMs });
        var path = await download.PathAsync();
        Assert.False(string.IsNullOrEmpty(path), "the export download produced no file");
        _scenarioContext.Set(await File.ReadAllTextAsync(path!), "Hydration.ExportJson");
    }

    [Then(@"^the export download should include every supported section$")]
    public async Task ThenTheExportDownloadShouldIncludeEverySupportedSection()
    {
        var json = _scenarioContext.Get<string>("Hydration.ExportJson");
        using var export = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Object, export.RootElement.ValueKind);

        // The backend advertises which sections it can export; a full export
        // (no section filter) must carry a value for each of them.
        var sections = await _probe.GetAsync("api/configuration/sections");
        Assert.True(sections.StatusCode == 200, $"GET /api/configuration/sections: {sections.Describe()}");
        var names = sections.Items!.Value.EnumerateArray()
            .Select(s => ProbeResponse.TryProp(s, "name", out var n) ? n.GetString() : null)
            .Where(n => !string.IsNullOrEmpty(n))
            .Select(n => n!)
            .ToList();
        Assert.NotEmpty(names);

        var missing = names
            .Where(n => !ProbeResponse.TryProp(export.RootElement, n, out var v) || v.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
            .ToList();
        Assert.True(missing.Count == 0, $"export is missing section(s): {string.Join(", ", missing)}. Export keys: {string.Join(", ", export.RootElement.EnumerateObject().Select(p => p.Name))}");
    }

    // ═══ LLM family (T-0688-god-class-split-config-llm) ═══════════════

    [When(@"^I navigate to the LLM configuration page$")]
    public Task WhenINavigateToTheLlmConfigurationPage() => NavigateAsync("/admin/config/ai");

    [Then(@"^the LLM configuration form should be populated$")]
    public async Task ThenTheLlmConfigurationFormShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/llmconfiguration"), "LLM configuration");

    [When(@"^I navigate to the LLM server admin page$")]
    public Task WhenINavigateToTheLlmServerAdminPage() => NavigateAsync("/admin/config/ai/servers");

    [Then(@"^the LLM server list should render$")]
    public async Task ThenTheLlmServerListShouldRender()
        => AssertPaged(await HydratedAsync("/api/llmserver", excludeFragment: "/api/llmserver/"), "LLM servers");

    [When(@"^I open the model configuration drawer for the first LLM server$")]
    public async Task WhenIOpenTheModelConfigurationDrawerForTheFirstLlmServer()
    {
        await NavigateAsync("/admin/config/ai/servers");
        var servers = await HydratedAsync("/api/llmserver", excludeFragment: "/api/llmserver/");
        Assert.True(servers.Items is { } items && items.GetArrayLength() > 0,
            $"no LLM server is seeded, so there is no card to open: {servers.Describe()}");
    }

    [Then(@"^the per-server model config table should render$")]
    public async Task ThenThePerServerModelConfigTableShouldRender()
    {
        // The server card renders its model configuration inline (ServerCard
        // "Model Configuration" section) — there is no separate drawer.
        var heading = Page.GetByText("Model Configuration", new PageGetByTextOptions { Exact = true }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = HydrationTimeoutMs });
        Assert.True(await heading.IsVisibleAsync(), "the first server card shows no Model Configuration section");
    }

    [When(@"^I navigate to the LLM provider admin page$")]
    public Task WhenINavigateToTheLlmProviderAdminPage() => NavigateAsync("/admin/config/ai/providers");

    [Then(@"^the LLM provider list should render$")]
    public async Task ThenTheLlmProviderListShouldRender()
    {
        var response = await HydratedAsync("/api/llmprovider");
        Assert.True(response.Data is not null, $"LLM providers: {response.Describe()}");
    }

    // The model-type routing matrix (ModelTypeRoutingPanel, "Model Routing"
    // section) lives on the global LLM settings page. /admin/config/ai/models
    // is the GGUF model library, which never requests /api/modeltyperoute.
    [When(@"^I navigate to the LLM model routing page$")]
    public Task WhenINavigateToTheLlmModelRoutingPage() => NavigateAsync("/admin/config/ai");

    [Then(@"^the model routing matrix should render$")]
    public async Task ThenTheModelRoutingMatrixShouldRender()
    {
        var response = await HydratedAsync("/api/modeltyperoute");
        Assert.True(response.Data is not null, $"model type routes: {response.Describe()}");
    }

    [When(@"^I navigate to the LLM request log page$")]
    public Task WhenINavigateToTheLlmRequestLogPage() => NavigateAsync("/admin/config/ai/logs");

    [Then(@"^the LLM request log table should render$")]
    public async Task ThenTheLlmRequestLogTableShouldRender()
    {
        var response = await HydratedAsync("/api/llmrequestlog", excludeFragment: "/stats");
        Assert.True(response.Data is not null, $"LLM request log: {response.Describe()}");
    }

    [Then(@"^the LLM overall stats card should be populated$")]
    public async Task ThenTheLlmOverallStatsCardShouldBePopulated()
        => AssertNonEmptyData(await HydratedAsync("/api/llmrequestlog/stats"), "LLM request stats");
}
