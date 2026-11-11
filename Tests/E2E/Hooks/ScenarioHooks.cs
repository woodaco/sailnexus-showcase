using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Testing.Contracts;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;

namespace SailNexus.Tests.E2E.Hooks;

/// <summary>
/// Reqnroll hooks that run before/after each scenario.
/// Manages browser context lifecycle and screenshot capture on failure.
/// </summary>
[Binding]
public class ScenarioHooks
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private IBrowserContext? _context;
    private IPage? _page;
    private List<string>? _consoleLogs;

    public ScenarioHooks(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    // Stderr is NOT buffered per-test by xUnit's console logger, so
    // anything we write there appears in the live `tee`d log stream
    // even while a scenario is mid-flight. The default scenario
    // start/step output is buffered until xUnit emits the test result,
    // which makes a hung step indistinguishable from a slow one. We
    // mirror BeforeStep / AfterStep / scenario boundaries to stderr
    // with a UTC timestamp so a watchdog hit always points at the
    // exact step that wedged.
    private static void Trace(string msg)
    {
        try
        {
            Console.Error.WriteLine($"[E2E-TRACE {DateTime.UtcNow:HH:mm:ss.fff}] {msg}");
            Console.Error.Flush();
        }
        catch { /* logging is best-effort */ }
    }

    [BeforeScenario(Order = 0)]
    public void TraceScenarioStart()
        => Trace($"BeforeScenario   feature='{_featureContext.FeatureInfo.Title}' scenario='{_scenarioContext.ScenarioInfo.Title}'");

    [AfterScenario(Order = 0)]
    public void TraceScenarioEnd()
        => Trace($"AfterScenario    feature='{_featureContext.FeatureInfo.Title}' scenario='{_scenarioContext.ScenarioInfo.Title}' status={_scenarioContext.ScenarioExecutionStatus}");

    [BeforeStep]
    public void TraceStepStart()
        => Trace($"  -> step start  '{_scenarioContext.StepContext.StepInfo.Text}'");

    [AfterStep]
    public void TraceStepEnd()
        => Trace($"  <- step end    '{_scenarioContext.StepContext.StepInfo.Text}' status={_scenarioContext.StepContext.Status}");

    /// <summary>
    /// Per-feature DB reset. Runs once before the first scenario of
    /// each feature instead of before every scenario — the previous
    /// per-scenario reset truncated + reseeded both DB contexts ~24s
    /// each × 522 scenarios, which exceeded CI timeouts. Most scenarios
    /// are read-only assertions on shared seed data, so a single reset
    /// per feature is sufficient. Scenarios that mutate state in a way
    /// later scenarios in the same feature would observe must be
    /// tagged explicitly with `@reset` or `@isolated` (handled below).
    /// </summary>
    [BeforeFeature(Order = 5)]
    public static async Task ResetTestDataForFeatureAsync(FeatureContext featureContext)
    {
        var serverFixture = featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var scenario = ResolveScenarioFromFeatureTags(featureContext);
        await serverFixture.ResetTestDataAsync(scenario);
    }

    /// <summary>
    /// Per-scenario DB reset, gated on the scenario carrying an
    /// explicit `@reset` or `@isolated` tag. This is the override for
    /// scenarios that demand a clean DB independent of feature-level
    /// reset — destructive flows (account deletion), scenarios that
    /// assert empty-state, and write-then-read sequences whose ordering
    /// would otherwise be fragile.
    /// </summary>
    /// <summary>
    /// Re-seeds before a scenario when it asks for isolation (@reset /
    /// @isolated) or when its tags resolve to a different seed scenario
    /// than the database currently holds. The second case covers both
    /// directions: a @favorites-limit-50 scenario inside a Default feature,
    /// and the plain scenario that follows it.
    /// </summary>
    [BeforeScenario(Order = 1)]
    public async Task ResetTestDataIfTaggedAsync()
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var scenarioTags = _scenarioContext.ScenarioInfo.Tags
            .Select(t => t.ToLowerInvariant())
            .ToHashSet();
        var scenario = ResolveScenarioFromTags(
            _scenarioContext.ScenarioInfo.Tags,
            _featureContext.FeatureInfo.Tags,
            _featureContext.FeatureInfo.Title,
            _scenarioContext.ScenarioInfo.Title);

        var isolated = scenarioTags.Contains("reset") || scenarioTags.Contains("isolated");
        if (!isolated && serverFixture.CurrentSeedScenario == scenario)
        {
            return;
        }

        await serverFixture.ResetTestDataAsync(scenario);
    }

    private static E2ESeedScenario ResolveScenarioFromFeatureTags(FeatureContext featureContext)
        => ResolveScenarioFromTags(
            scenarioTags: Array.Empty<string>(),
            featureTags: featureContext.FeatureInfo.Tags,
            featureTitle: featureContext.FeatureInfo.Title,
            scenarioTitle: "<feature-level>");

    /// <summary>
    /// Resolves the <see cref="E2ESeedScenario"/> from feature- and
    /// scenario-level Gherkin tags. Falls back to
    /// <see cref="E2ESeedScenario.Default"/> with a console warning so
    /// CI artifacts surface untagged features instead of silently
    /// running with the wrong seed depth.
    /// </summary>
    private static E2ESeedScenario ResolveScenarioFromTags(
        IEnumerable<string> scenarioTags,
        IEnumerable<string> featureTags,
        string featureTitle,
        string scenarioTitle)
    {
        var tags = scenarioTags
            .Concat(featureTags)
            .Select(t => t.ToLowerInvariant())
            .ToHashSet();

        // Order matters: most-specific tag wins. A feature tagged
        // "@boats @comparison" should resolve to BoatAudit; one tagged
        // "@admin @scrapers" to ScraperManagement.
        if (tags.Contains("favorites-limit-50")) return E2ESeedScenario.UserFavoritesLimitTest;
        if (tags.Contains("scrapers") && tags.Contains("admin")) return E2ESeedScenario.ScraperManagement;
        if (tags.Contains("scrapers")) return E2ESeedScenario.ScraperManagement;
        if (tags.Contains("comparison")) return E2ESeedScenario.BoatAudit;
        if (tags.Contains("deals")) return E2ESeedScenario.Deals;
        if (tags.Contains("journey")) return E2ESeedScenario.Journey;
        if (tags.Contains("atlas")) return E2ESeedScenario.AtlasContent;
        if (tags.Contains("page-health")) return E2ESeedScenario.PageHealth;
        // A catalog too small to cluster: users + subscriptions and a
        // couple of listings, no segments (Market Map empty state).
        if (tags.Contains("sparse-catalog")) return E2ESeedScenario.Subscription;
        if (tags.Contains("subscription") || tags.Contains("billing")
            || tags.Contains("checkout") || tags.Contains("pricing"))
            return E2ESeedScenario.Subscription;
        if (tags.Contains("search") && tags.Contains("boats")) return E2ESeedScenario.SearchTesting;
        if (tags.Contains("admin")) return E2ESeedScenario.AdminAnalytics;
        if (tags.Contains("boats") || tags.Contains("favorites") || tags.Contains("details")
            || tags.Contains("market-map"))
            return E2ESeedScenario.Default;
        if (tags.Contains("auth")) return E2ESeedScenario.BasicUsersOnly;

        Console.WriteLine(
            $"[E2E] ScenarioHooks: no tag→scenario match for feature='{featureTitle}' " +
            $"scenario='{scenarioTitle}' tags=[{string.Join(',', tags)}]; " +
            "falling back to Default.");
        return E2ESeedScenario.Default;
    }

    [BeforeScenario(Order = 10)]
    public async Task CreateBrowserContextAsync()
    {
        var playwrightFixture = _featureContext.Get<PlaywrightFixture>("PlaywrightFixture");
        var frontendUrl = _featureContext.Get<string>("FrontendUrl");
        var testName = GetTestName();

        // Create a new browser context for this scenario, using the collection-specific frontend URL
        _context = await playwrightFixture.CreateContextAsync(testName, baseUrl: frontendUrl);

        // Create a new page
        _page = await _context.NewPageAsync();

        // Firefox doesn't expose navigator.clipboard.readText() in headless
        // mode without a user gesture, even with FirefoxUserPrefs. Polyfill it
        // by intercepting writeText() and parking the value in window state so
        // tests can assert what was copied. Idempotent — production code keeps
        // the real writeText behavior; we only attach a tap.
        await _context.AddInitScriptAsync(@"
            (function () {
                if (typeof navigator === 'undefined' || !navigator.clipboard) return;
                var origWrite = navigator.clipboard.writeText
                    ? navigator.clipboard.writeText.bind(navigator.clipboard)
                    : null;
                navigator.clipboard.writeText = function (text) {
                    window.__e2eLastClipboard = text;
                    return origWrite ? origWrite(text) : Promise.resolve();
                };
                if (typeof navigator.clipboard.readText !== 'function') {
                    navigator.clipboard.readText = function () {
                        return Promise.resolve(window.__e2eLastClipboard || '');
                    };
                }
            })();
        ");

        // Block external resources that slow down navigation (Google Fonts, analytics, etc.)
        await _page.RouteAsync("**/*.googleapis.com/**", route => route.AbortAsync());
        await _page.RouteAsync("**/*.gstatic.com/**", route => route.AbortAsync());
        await _page.RouteAsync("**/*.google-analytics.com/**", route => route.AbortAsync());
        await _page.RouteAsync("**/*.googletagmanager.com/**", route => route.AbortAsync());

        // No global aborts on /api/scraper-status* or any SignalR hub. The
        // SPA's signalrService.start() connects to real hubs against the e2e
        // backend; real-time UI updates are part of the user-visible flow
        // and tests should observe them. Scenarios that explicitly want a
        // SignalR-free environment can install per-page aborts in their
        // step bindings.

        // No global fast-path mocks for recommendation, market, or
        // notification endpoints. Real backend serves whatever the seeded
        // DB contains (typically empty for an unseeded user); LLM-backed
        // endpoints in Testing env are expected to short-circuit fast.
        // If the real backend hangs on these endpoints during a test, that
        // is a real backend bug for the Testing environment that needs a
        // fast-fail path — not something to paper over with a route mock.
        // Scenarios that need deterministic data install per-scenario
        // RouteAsync overrides in their step bindings.

        // No global mock for /api/subscription/plans either. The backend's
        // SubscriptionPlanCatalog is the single source for prices, limits
        // and marketing bullets; a copy here drifted (it still advertised
        // "1 price alert" on Free after the catalog moved to 3) and the
        // pricing scenarios were asserting on the copy, not the product.

        // No global subscription /status or /usage mock. Each persona's real
        // seeded subscription tier (Standard/Pro/Basic per E2ESubscriptionSeeder)
        // is what the UI sees, so plan-tier-aware behaviour is actually
        // exercised. Scenario-level overrides in SubscriptionSteps.cs still
        // apply via Page.RouteAsync — those take precedence per Playwright's
        // LIFO route handler order.

        // Mock create-checkout-session to fail fast so the frontend falls back to local checkout.
        // Without this, the request hits the real backend which tries Stripe and takes time to fail.
        // S06 (FIND-107): the mock is the exact answer the backend gives with no Stripe keys —
        // 503 with the canonical envelope's BILLING_UNAVAILABLE code, which the SPA keys on
        // (no toast; /checkout renders the order summary with a billing-unavailable notice).
        await _page.RouteAsync("**/api/subscription/create-checkout-session", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 503,
            ContentType = "application/json",
            Body = """{"success":false,"data":null,"message":"Billing is unavailable right now: payments are not configured on this server. Nothing has been charged.","error":{"code":"BILLING_UNAVAILABLE","message":"Billing is unavailable right now: payments are not configured on this server. Nothing has been charged."}}"""
        }));

        // No global mock for /api/listings/search, /api/boats/search-listings,
        // /api/enums, or /api/listings/filter-options. The seeded DB has real
        // boat listings (E2EBoatListingSeeder), real enum values, and real
        // filter options. Letting the SPA hit the real backend means the
        // listings/favorites/comparison flows operate on real boat IDs that
        // can be favorited / removed / compared without 404s on the
        // production endpoints. Per-scenario overrides can still install
        // RouteAsync handlers for specific assertions that need a fixed
        // dataset.

        // No init-script-level suppression of the UpgradePrompt dialog or the
        // BoatCard location-intelligence overlay. Real users see both — the
        // tests should too. Scenarios that need to dismiss them do so via the
        // existing DismissBlockingOverlaysAsync helpers (click "Maybe Later",
        // press Escape, etc.) which mirror real user behavior.


        // Set up console log capture
        var screenshotHelper = new ScreenshotHelper(playwrightFixture.ArtifactsPath);
        _consoleLogs = screenshotHelper.SetupConsoleCapture(_page);

        // Store in scenario context for use in step definitions
        _scenarioContext.Set(_context, "BrowserContext");
        _scenarioContext.Set(_page, "Page");
        _scenarioContext.Set(_consoleLogs, "ConsoleLogs");
    }

    [AfterScenario(Order = 10)]
    public async Task CleanupBrowserContextAsync()
    {
        var playwrightFixture = _featureContext.Get<PlaywrightFixture>("PlaywrightFixture");
        var testName = GetTestName();

        // All Playwright-touching cleanup is wrapped in Task.WhenAny
        // hard caps. A wedged Firefox content process makes every RPC
        // hang forever — including screenshot, trace export, and video
        // save. Bound each at 10s; on a healthy browser the operation
        // takes <1s, on a dead one we just give up and move on.
        // Capture screenshot on failure
        if (_scenarioContext.TestError != null && _page != null)
        {
            var screenshotHelper = new ScreenshotHelper(playwrightFixture.ArtifactsPath);
            try { await Task.WhenAny(screenshotHelper.CaptureOnFailureAsync(_page, testName, _scenarioContext.TestError), Task.Delay(10_000)); }
            catch { /* dead browser */ }

            // Save console logs
            if (_consoleLogs != null && _consoleLogs.Count > 0)
            {
                try { await Task.WhenAny(screenshotHelper.CaptureConsoleLogsAsync(_page, testName, _consoleLogs), Task.Delay(10_000)); }
                catch { /* dead browser */ }
            }
        }

        // Stop tracing — retain trace only on failure.
        if (_context != null)
        {
            var testFailed = _scenarioContext.TestError != null;
            try { await Task.WhenAny(playwrightFixture.StopTracingAsync(_context, testName, testFailed), Task.Delay(10_000)); }
            catch { /* dead browser */ }
        }

        // Save video if recording was enabled
        if (_page != null && playwrightFixture.Config.VideoRecording)
        {
            var screenshotHelper = new ScreenshotHelper(playwrightFixture.ArtifactsPath);
            try { await Task.WhenAny(screenshotHelper.SaveVideoAsync(_page, testName), Task.Delay(10_000)); }
            catch { /* dead browser */ }
        }

        // Close page and context with hard wall-clock caps. A wedged
        // Firefox content process makes every Playwright RPC hang
        // forever, including CloseAsync — without these caps, a single
        // dead browser would stall AfterScenario indefinitely and the
        // next scenario's BeforeScenario (which would have detected
        // the dead browser via GetHealthyBrowserAsync and relaunched)
        // never runs.
        //
        // Close any extra pages (multi-tab scenarios open secondary
        // tabs via context.NewPageAsync; without explicit cleanup the
        // tabs leak across scenarios and the next BeforeScenario's
        // Goto / hangs because Firefox is still arbitrating focus
        // between competing tabs in the same context).
        if (_context != null)
        {
            try
            {
                foreach (var extraPage in _context.Pages)
                {
                    if (extraPage == _page) continue;
                    try { await Task.WhenAny(extraPage.CloseAsync(), Task.Delay(2000)); }
                    catch { /* dead page */ }
                }
            }
            catch { /* dead context */ }
        }

        if (_page != null)
        {
            try
            {
                await Task.WhenAny(_page.CloseAsync(), Task.Delay(5000));
            }
            catch { /* dead browser */ }
        }

        if (_context != null)
        {
            try
            {
                await Task.WhenAny(_context.CloseAsync(), Task.Delay(5000));
            }
            catch { /* dead browser */ }
        }

        // Force-invalidate the browser only when the failure pattern
        // matches a wedged-process signature: hard-timeout, target-closed,
        // or browser-disconnect errors. Plain assertion failures or
        // timeouts on locator waits do NOT indicate a dead browser, and
        // relaunching for them leaks Firefox processes (the close call
        // has its own 5s cap; any close that hangs leaves a zombie). On
        // a 522-scenario suite a per-failure relaunch leaks GBs.
        if (_scenarioContext.TestError is { } err)
        {
            var msg = err.Message ?? string.Empty;
            var indicatesBrowserWedge =
                msg.Contains("E2E hard-timeout", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Target page, context or browser has been closed", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Browser has been closed", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Browser closed", StringComparison.OrdinalIgnoreCase)
                || msg.Contains("Browser not initialized", StringComparison.OrdinalIgnoreCase);
            if (indicatesBrowserWedge)
            {
                playwrightFixture.MarkBrowserInvalid();
            }
        }
    }

    [BeforeScenario("authenticated")]
    public async Task LoginBeforeScenarioAsync()
    {
        if (_page == null) return;

        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var frontendUrl = _featureContext.Get<string>("FrontendUrl");
        var authHelper = new AuthenticationHelper(serverFixture, frontendUrl);

        await authHelper.LoginAsStandardUserAsync(_page);
    }

    [BeforeScenario("admin")]
    public async Task LoginAsAdminBeforeScenarioAsync()
    {
        if (_page == null) return;

        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var frontendUrl = _featureContext.Get<string>("FrontendUrl");
        var authHelper = new AuthenticationHelper(serverFixture, frontendUrl);

        await authHelper.LoginAsAdminAsync(_page);
    }

    [BeforeScenario("pro")]
    public async Task LoginAsProUserBeforeScenarioAsync()
    {
        if (_page == null) return;

        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var frontendUrl = _featureContext.Get<string>("FrontendUrl");
        var authHelper = new AuthenticationHelper(serverFixture, frontendUrl);

        await authHelper.LoginAsProUserAsync(_page);

        // Override subscription mocks with Pro plan data.
        // The default mocks already return Pro (set in CreateBrowserContextAsync), but this
        // ensures the @pro tag explicitly establishes Pro subscription context in case
        // step-level mocks later override the defaults and then need to be reset.
        var proStatusBody = """{"success":true,"data":{"plan":"pro","status":"active","nextBillingDate":"2026-12-31","features":["AI-powered recommendations","Market intelligence","Unlimited alerts","Unlimited saved searches"]}}""";
        await _page.RouteAsync("**/api/subscription/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = proStatusBody
        }));
        await _page.RouteAsync("**/api/subscriptions/status", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = proStatusBody
        }));
    }

    [AfterScenario]
    public async Task CleanupTestDataAsync()
    {
        // Clean up any test data created during the scenario
        if (_scenarioContext.TryGetValue<ApiTestDataHelper>("ApiTestDataHelper", out var testDataHelper))
        {
            await testDataHelper.CleanupAsync();
        }
    }

    /// <summary>
    /// Re-seed AFTER a scenario tagged <c>@destructive</c> finishes. The
    /// regular <c>@reset</c> tag fires BEFORE the scenario, which is fine
    /// for scenarios that want a clean slate going in. But scenarios that
    /// permanently mutate the seeded user (password changes, account
    /// deletion, role flips) need the reverse: a reset AFTER they finish
    /// so the next scenario's login still works.
    /// </summary>
    [AfterScenario("destructive")]
    public async Task ResetAfterDestructiveScenarioAsync()
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var scenario = ResolveScenarioFromTags(
            _scenarioContext.ScenarioInfo.Tags,
            _featureContext.FeatureInfo.Tags,
            _featureContext.FeatureInfo.Title,
            _scenarioContext.ScenarioInfo.Title);
        await serverFixture.ResetTestDataAsync(scenario);
    }

    private string GetTestName()
    {
        var featureTitle = _featureContext.FeatureInfo.Title;
        var scenarioTitle = _scenarioContext.ScenarioInfo.Title;

        return $"{featureTitle}_{scenarioTitle}";
    }
}

/// <summary>
/// Hook methods for step-level events
/// </summary>
