using System.Globalization;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Admin;

/// <summary>
/// Step bindings for AdaptiveLearning.feature (/admin/adaptive-learning).
/// The data comes from <c>E2EAdaptiveLearningSeeder</c> (AdminAnalytics
/// scenario): ten rules over the three seeded scrapers, their
/// applications, and an optimizer run, shaped so the insight and
/// recommendation providers produce cards from real rows. Admin login and
/// navigation are the shared steps; everything here is scoped to the
/// feature so its wording cannot collide with other admin features.
/// </summary>
[Binding]
[Scope(Feature = "Admin — Adaptive Learning")]
public sealed class AdaptiveLearningSteps
{
    private const int TimeoutMs = 15_000;
    private const string LearningApi = "api/semanticintelligence/learning";

    private static readonly string[] ExpectedTabs =
    {
        "Dashboard", "Rejections", "Rules", "Scrapers", "Events",
        "Performance", "Recommendations", "Insights", "Configuration",
    };

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public AdaptiveLearningSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    private E2EApiProbe Probe => new(_scenarioContext, _featureContext);

    private ILocator LearningRateInput => Page.GetByTestId("config-learning-rate");

    // ─── Dashboard ───────────────────────────────────────────────────

    [Then(@"^I should see the adaptive learning tab strip with the (\d+) expected tabs$")]
    public async Task ThenIShouldSeeTheTabStrip(int count)
    {
        Assert.Equal(ExpectedTabs.Length, count);
        var tabs = Page.GetByRole(AriaRole.Tablist).First.GetByRole(AriaRole.Tab);
        await Assertions.Expect(tabs).ToHaveCountAsync(count, new() { Timeout = TimeoutMs });
        for (var i = 0; i < count; i++)
        {
            await Assertions.Expect(tabs.Nth(i)).ToContainTextAsync(ExpectedTabs[i]);
        }
    }

    [Then(@"^I should see the dashboard system stats card$")]
    public async Task ThenIShouldSeeTheDashboardSystemStatsCard()
    {
        await Assertions.Expect(Page.GetByTestId("dashboard-system-stats"))
            .ToBeVisibleAsync(new() { Timeout = TimeoutMs });

        // "Real data": the active-rules card shows what the API reports,
        // and the seeded rules make that non-zero.
        var stats = await Probe.GetAsync($"{LearningApi}/statistics");
        Assert.True(stats.EnvelopeOk, stats.Describe());
        Assert.True(ProbeResponse.TryProp(stats.Data!.Value, "activeRules", out var activeRules),
            $"no activeRules in {stats.Describe()}");
        var expected = activeRules.GetInt32();
        Assert.True(expected > 0, "the seeded learning rules are missing: statistics report 0 active rules");
        await Assertions.Expect(Page.GetByTestId("dashboard-stat-rules"))
            .ToContainTextAsync(expected.ToString("N0", CultureInfo.GetCultureInfo("en-US")), new() { Timeout = TimeoutMs });
    }

    // ─── Configuration ───────────────────────────────────────────────

    /// <summary>
    /// Holds the configuration request back, reloads, and checks that the
    /// page shows its loading state instead of a form painted with
    /// built-in defaults while the request is in flight.
    ///
    /// The hold lives in the page (a one-shot fetch wrapper armed through
    /// sessionStorage, released by the test) rather than in Playwright
    /// routing, so no Playwright callback is left pending while the page
    /// reloads.
    /// </summary>
    [Then(@"^I should NOT see hardcoded default values before hydration completes$")]
    public async Task ThenIShouldNotSeeDefaultsBeforeHydration()
    {
        await Page.AddInitScriptAsync(@"(() => {
            if (sessionStorage.getItem('e2e-hold-learning-config') !== '1') return;
            sessionStorage.removeItem('e2e-hold-learning-config');
            const realFetch = window.fetch;
            let held = false;
            let release;
            const gate = new Promise(r => { release = r; });
            window.__e2eReleaseLearningConfig = () => release();
            window.__e2eLearningConfigHeld = () => held;
            window.fetch = function (input, init) {
                const url = typeof input === 'string' ? input : (input && input.url) || String(input);
                const method = ((init && init.method) || (input && input.method) || 'GET').toUpperCase();
                if (!held && method === 'GET' && /\/learning\/configuration(\?|$)/.test(url)) {
                    held = true;
                    return gate.then(() => realFetch.call(this, input, init));
                }
                return realFetch.call(this, input, init);
            };
        })();");
        await Page.EvaluateAsync("() => sessionStorage.setItem('e2e-hold-learning-config', '1')");
        // Never Page.ReloadAsync: Firefox under Playwright wedges it with no
        // timeout (see WaitHelper.ReloadPageAsync).
        await WaitHelper.ReloadPageAsync(Page, "AdaptiveLearning: reload with the configuration held", TimeoutMs);
        try
        {
            // Polled with EvaluateAsync: WaitForFunctionAsync compiles its
            // predicate with eval(), which the app's CSP blocks.
            var deadline = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
            while (!await Page.EvaluateAsync<bool>(
                       "() => typeof window.__e2eLearningConfigHeld === 'function' && window.__e2eLearningConfigHeld()"))
            {
                Assert.True(DateTime.UtcNow < deadline,
                    "the configuration GET was never issued after the reload");
                await Task.Delay(100);
            }
            // While the configuration is outstanding the section layout
            // (which loads it alongside the other tabs) shows its own
            // loading state, and the page's config-loading placeholder
            // covers a store that is still empty after that; either is
            // correct. What must not exist is the form painted with
            // defaults.
            var loading = Page.Locator(
                "[data-testid='config-loading'], [role='status']:has-text('Loading')");
            await Assertions.Expect(loading.First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
            await Assertions.Expect(Page.GetByTestId("config-form")).ToHaveCountAsync(0);
            await Assertions.Expect(LearningRateInput).ToHaveCountAsync(0);
        }
        finally
        {
            await Page.EvaluateAsync(
                "() => { if (typeof window.__e2eReleaseLearningConfig === 'function') window.__e2eReleaseLearningConfig(); }");
        }
    }

    [Then(@"^after hydration the configuration form should reflect the persisted values$")]
    public async Task ThenTheFormShouldReflectPersistedValues()
    {
        var config = await Probe.GetAsync($"{LearningApi}/configuration");
        Assert.True(config.EnvelopeOk, config.Describe());
        Assert.True(ProbeResponse.TryProp(config.Data!.Value, "learningRate", out var rate), config.Describe());
        await AssertLearningRateAsync(rate.GetDouble());
    }

    [When(@"^I change the LearningRate input to ""([^""]+)""$")]
    public async Task WhenIChangeTheLearningRateInput(string value)
    {
        await Assertions.Expect(LearningRateInput).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await LearningRateInput.FillAsync(value);
    }

    [When(@"^I click the configuration Save button$")]
    public async Task WhenIClickTheConfigurationSaveButton()
    {
        var saved = Page.WaitForResponseAsync(
            r => r.Url.Contains("/learning/configuration", StringComparison.OrdinalIgnoreCase)
                 && r.Request.Method == "PUT",
            new() { Timeout = TimeoutMs });
        await Page.GetByTestId("config-save").ClickAsync();
        var response = await saved;
        Assert.True(response.Ok, $"PUT configuration answered {response.Status}");
    }

    [When(@"^I click the configuration Reset button$")]
    public async Task WhenIClickTheConfigurationResetButton()
    {
        await Assertions.Expect(Page.GetByTestId("config-reset")).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Page.GetByTestId("config-reset").ClickAsync();
    }

    [When(@"^I confirm the reset modal$")]
    public async Task WhenIConfirmTheResetModal()
    {
        var action = Page.GetByTestId("shared-confirm-action");
        await Assertions.Expect(action).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await action.ClickAsync();
    }

    [Then(@"^I should see an? ""([^""]+)"" toast$")]
    [Then(@"^eventually I should see an? ""([^""]+)"" toast$")]
    public async Task ThenIShouldSeeAToast(string title)
    {
        await Assertions.Expect(Page.GetByTestId("notification-toast").Filter(new() { HasText = title }).First)
            .ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [Then(@"^the LearningRate input should read ""([^""]+)""$")]
    public async Task ThenTheLearningRateInputShouldRead(string value)
    {
        await AssertLearningRateAsync(double.Parse(value, CultureInfo.InvariantCulture));
    }

    // ─── Rules ───────────────────────────────────────────────────────

    [Given(@"^at least one active learning rule exists$")]
    public async Task GivenAtLeastOneActiveLearningRuleExists()
    {
        var stats = await Probe.GetAsync($"{LearningApi}/statistics");
        Assert.True(stats.EnvelopeOk, stats.Describe());
        Assert.True(ProbeResponse.TryProp(stats.Data!.Value, "activeRules", out var active) && active.GetInt32() > 0,
            $"no active learning rules: {stats.Describe()}");
    }

    [When(@"^I open the first active rule's detail page$")]
    public async Task WhenIOpenTheFirstActiveRulesDetailPage()
    {
        var link = Page.Locator("[data-testid='rule-row'][data-active='true']").First.GetByTestId("rule-detail-link");
        await Assertions.Expect(link).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        _scenarioContext["AdaptiveLearning.RuleName"] = (await link.InnerTextAsync()).Trim();
        await link.ClickAsync();
        await WaitHelper.WaitForNavigationAsync(Page, "/admin/adaptive-learning/rules/");
    }

    [When(@"^I click the rule detail Deactivate button$")]
    public async Task WhenIClickTheRuleDetailDeactivateButton()
    {
        var button = Page.GetByTestId("rule-deactivate");
        await Assertions.Expect(button).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        // A native prompt() would block here; fail loudly instead.
        Page.Dialog += (_, dialog) => _scenarioContext["AdaptiveLearning.NativeDialog"] = dialog.Type;
        await button.ClickAsync();
    }

    [Then(@"^I should see the deactivation reason modal$")]
    public async Task ThenIShouldSeeTheDeactivationReasonModal()
    {
        await Assertions.Expect(Page.GetByTestId("deactivation-modal")).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        Assert.False(_scenarioContext.ContainsKey("AdaptiveLearning.NativeDialog"),
            "Deactivate opened a native browser dialog instead of the modal");
    }

    [When(@"^I select category ""([^""]+)"" in the deactivation modal$")]
    public async Task WhenISelectCategoryInTheDeactivationModal(string category)
    {
        await Page.GetByTestId("deactivation-category").SelectOptionAsync(category);
    }

    [When(@"^I type ""([^""]+)"" into the deactivation reason field$")]
    public async Task WhenITypeIntoTheDeactivationReasonField(string reason)
    {
        await Page.GetByTestId("deactivation-reason").FillAsync(reason);
        _scenarioContext["AdaptiveLearning.Reason"] = reason;
    }

    [When(@"^I click the deactivation modal Confirm button$")]
    public async Task WhenIClickTheDeactivationModalConfirmButton()
    {
        await Page.GetByTestId("deactivation-confirm").ClickAsync();
        await Assertions.Expect(Page.GetByTestId("deactivation-modal")).ToHaveCountAsync(0, new() { Timeout = TimeoutMs });
    }

    [Then(@"^the rule should display a deactivated banner showing ""([^""]+)""$")]
    public async Task ThenTheRuleShouldDisplayADeactivatedBanner(string category)
    {
        var banner = Page.GetByTestId("rule-deactivated-banner");
        await Assertions.Expect(banner).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(Page.GetByTestId("rule-deactivation-category")).ToHaveTextAsync(category);
        await Assertions.Expect(banner).ToContainTextAsync(_scenarioContext.Get<string>("AdaptiveLearning.Reason"));

        // And the deactivation persisted: a fresh load shows the same banner.
        await WaitHelper.ReloadPageAsync(Page, "AdaptiveLearningSteps: deactivated rule reload", TimeoutMs);
        await Assertions.Expect(Page.GetByTestId("rule-deactivation-category"))
            .ToHaveTextAsync(category, new() { Timeout = TimeoutMs });
    }

    // ─── Scrapers ────────────────────────────────────────────────────

    [Given(@"^at least one scraper with learning rules exists$")]
    public async Task GivenAtLeastOneScraperWithLearningRulesExists()
    {
        var profiles = await Probe.GetAsync($"{LearningApi}/scrapers/profiles");
        Assert.True(profiles.EnvelopeOk, profiles.Describe());
        var count = profiles.Items?.GetArrayLength()
            ?? (profiles.Data is { ValueKind: JsonValueKind.Array } d ? d.GetArrayLength() : 0);
        Assert.True(count > 0, $"no scraper learning profiles: {profiles.Describe()}");
    }

    [When(@"^I click the Optimize button on the first scraper card$")]
    public async Task WhenIClickTheOptimizeButtonOnTheFirstScraperCard()
    {
        var card = Page.GetByTestId("scraper-card").First;
        await Assertions.Expect(card).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        _scenarioContext["AdaptiveLearning.ScraperId"] = await card.GetAttributeAsync("data-scraper-id");
        await card.GetByTestId("scraper-optimize").ClickAsync();
    }

    [Then(@"^I should see the optimization progress indicator on that card$")]
    public async Task ThenIShouldSeeTheOptimizationProgressIndicatorOnThatCard()
    {
        var scraperId = _scenarioContext.Get<string>("AdaptiveLearning.ScraperId");
        var card = Page.Locator($"[data-testid='scraper-card'][data-scraper-id='{scraperId}']");
        await Assertions.Expect(card.GetByTestId("optimization-progress")).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        // Only the optimized scraper shows progress.
        await Assertions.Expect(Page.GetByTestId("optimization-progress")).ToHaveCountAsync(1);
    }

    // ─── Insights ────────────────────────────────────────────────────

    [When(@"^insights are available$")]
    public async Task WhenInsightsAreAvailable()
    {
        await Assertions.Expect(Page.GetByTestId("insight-card").First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [When(@"^I click ""Create rule from this insight"" on the first insight$")]
    public async Task WhenIClickCreateRuleOnTheFirstInsight()
    {
        var card = Page.GetByTestId("insight-card").First;
        _scenarioContext["AdaptiveLearning.InsightTitle"] = (await card.Locator("h5").InnerTextAsync()).Trim();
        await card.GetByRole(AriaRole.Button, new() { Name = "Create rule from this insight" }).ClickAsync();
    }

    [Then(@"^I should see the Create Rule From Insight modal$")]
    public async Task ThenIShouldSeeTheCreateRuleModal()
    {
        var modal = Page.GetByTestId("create-rule-modal");
        await Assertions.Expect(modal).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        await Assertions.Expect(modal).ToContainTextAsync("Create rule from insight");
    }

    [When(@"^I fill in valid rule details and submit$")]
    public async Task WhenIFillInValidRuleDetailsAndSubmit()
    {
        await Page.GetByTestId("create-rule-name").FillAsync("e2e rule from insight");
        var created = Page.WaitForResponseAsync(
            r => r.Url.Contains("/create-rule", StringComparison.OrdinalIgnoreCase) && r.Request.Method == "POST",
            new() { Timeout = TimeoutMs });
        await Page.GetByTestId("create-rule-submit").ClickAsync();
        var response = await created;
        Assert.True(response.Ok, $"create-rule answered {response.Status}: {await response.TextAsync()}");
    }

    // ─── Recommendations ─────────────────────────────────────────────

    [When(@"^recommendations are available$")]
    public async Task WhenRecommendationsAreAvailable()
    {
        await Assertions.Expect(Page.GetByTestId("recommendation-card").First).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
    }

    [When(@"^I click Accept on the first recommendation$")]
    public async Task WhenIClickAcceptOnTheFirstRecommendation()
    {
        var card = Page.GetByTestId("recommendation-card").First;
        var id = await card.GetAttributeAsync("data-recommendation-id");
        Assert.False(string.IsNullOrEmpty(id), "recommendation card has no id");
        _scenarioContext["AdaptiveLearning.RecommendationId"] = id!;
        var accepted = Page.WaitForResponseAsync(
            r => r.Url.Contains("/accept", StringComparison.OrdinalIgnoreCase) && r.Request.Method == "POST",
            new() { Timeout = TimeoutMs });
        await card.GetByTestId("recommendation-accept").ClickAsync();
        var response = await accepted;
        Assert.True(response.Ok, $"accept answered {response.Status}: {await response.TextAsync()}");
    }

    [Then(@"^that recommendation should leave the list$")]
    public async Task ThenThatRecommendationShouldLeaveTheList()
    {
        var id = _scenarioContext.Get<string>("AdaptiveLearning.RecommendationId");
        var selector = $"[data-testid='recommendation-card'][data-recommendation-id='{id.Replace("'", "\\'")}']";
        await Assertions.Expect(Page.Locator(selector)).ToHaveCountAsync(0, new() { Timeout = TimeoutMs });
    }

    // ─── Helpers ─────────────────────────────────────────────────────

    private async Task AssertLearningRateAsync(double expected)
    {
        await Assertions.Expect(LearningRateInput).ToBeVisibleAsync(new() { Timeout = TimeoutMs });
        var deadline = DateTime.UtcNow.AddMilliseconds(TimeoutMs);
        string value;
        while (true)
        {
            value = await LearningRateInput.InputValueAsync();
            if (double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var actual)
                && Math.Abs(actual - expected) < 1e-9)
            {
                return;
            }
            if (DateTime.UtcNow > deadline) break;
            await Task.Delay(200);
        }
        Assert.Fail($"LearningRate input reads '{value}', expected {expected.ToString(CultureInfo.InvariantCulture)}");
    }
}
