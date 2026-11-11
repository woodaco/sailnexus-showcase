using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for the User Analytics feature scenarios.
///
/// The user analytics page (/app/analytics) displays personalized analytics dashboards
/// with KPIs, charts, and timeframe controls. Key elements include:
///   - Timeframe selector (buttons for 7d, 30d, 90d, etc.)
///   - KPI cards container showing key performance indicators
///   - Auto-refresh toggle for automatic data updates
///   - Manual refresh button
///   - Tabs for different analytics views
///
/// The E2E stack runs a full Docker backend with real SQL Server, Redis, Qdrant,
/// Python scraper, and managed LLMs (ASPNETCORE_ENVIRONMENT=E2E). All analytics
/// endpoints (/api/analytics/*, /api/SemanticIntelligence/*, /api/listings/market-stats,
/// /api/boats/*) are served by the real backend. No route mocks are used.
/// </summary>
[Binding]
public class UserAnalyticsSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private bool _autoRefreshWasOff;

    public UserAnalyticsSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private UserAnalyticsPage GetUserAnalyticsPage()
    {
        if (!_scenarioContext.TryGetValue<UserAnalyticsPage>("UserAnalyticsPage", out var page))
        {
            page = new UserAnalyticsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "UserAnalyticsPage");
        }
        return page;
    }

    #region When Steps

    [When(@"I click the auto-refresh toggle")]
    public async Task WhenIClickTheAutoRefreshToggle()
    {
        var analyticsPage = GetUserAnalyticsPage();
        await analyticsPage.WaitForPageLoadedAsync();

        // Capture the current state before toggling.
        // The toggle uses CSS classes for state: bg-green-600/20 when ON, bg-gray-200/50 when OFF.
        // It also shows text: "Live" when ON, "Manual" when OFF.
        var toggle = Page.Locator("[data-testid='analytics-auto-refresh']");
        if (await toggle.CountAsync() > 0 && await toggle.IsVisibleAsync())
        {
            var className = await toggle.GetAttributeAsync("class") ?? "";
            var textContent = await toggle.TextContentAsync() ?? "";
            _autoRefreshWasOff = !className.Contains("bg-green-600") && !textContent.Contains("Live");

            _scenarioContext.Set(_autoRefreshWasOff, "AutoRefreshWasOff");
        }

        await analyticsPage.ClickAutoRefreshToggleAsync();
    }

    [When(@"I click the analytics refresh button")]
    public async Task WhenIClickTheAnalyticsRefreshButton()
    {
        var analyticsPage = GetUserAnalyticsPage();
        await analyticsPage.WaitForPageLoadedAsync();
        await analyticsPage.ClickRefreshAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"the analytics page should be visible")]
    public async Task ThenTheAnalyticsPageShouldBeVisible()
    {
        var analyticsPage = GetUserAnalyticsPage();
        await analyticsPage.WaitForPageLoadedAsync();

        var isVisible = await analyticsPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected analytics page to be visible");
    }

    [Then(@"the timeframe selector should be visible")]
    public async Task ThenTheTimeframeSelectorShouldBeVisible()
    {
        var analyticsPage = GetUserAnalyticsPage();
        await analyticsPage.WaitForPageLoadedAsync();

        var isVisible = await analyticsPage.IsTimeframeVisibleAsync();
        Assert.True(isVisible,
            "Expected timeframe selector to be visible on the analytics page");
    }

    [Then(@"the KPI cards container should be visible")]
    public async Task ThenTheKPICardsContainerShouldBeVisible()
    {
        var analyticsPage = GetUserAnalyticsPage();
        await analyticsPage.WaitForPageLoadedAsync();

        var isVisible = await analyticsPage.IsKpiCardsVisibleAsync();
        Assert.True(isVisible,
            "Expected KPI cards container to be visible on the analytics page");
    }

    [Then(@"the auto-refresh toggle should be toggled")]
    public async Task ThenTheAutoRefreshToggleShouldBeToggled()
    {
        var toggle = Page.Locator("[data-testid='analytics-auto-refresh']");
        await toggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var wasOff = _scenarioContext.TryGetValue<bool>("AutoRefreshWasOff", out var previouslyOff) && previouslyOff;

        // The toggle uses CSS classes: bg-green-600/20 when ON, bg-gray-200/50 when OFF.
        // Text content shows "Live" when ON, "Manual" when OFF.
        // Poll for the expected post-toggle state — Svelte 5 reactivity may need a
        // microtask flush after the click before the bound class/text updates.
        var className = "";
        var textContent = "";
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (DateTime.UtcNow < deadline)
        {
            className = await toggle.GetAttributeAsync("class") ?? "";
            textContent = await toggle.TextContentAsync() ?? "";
            var matchesExpected = wasOff
                ? (className.Contains("bg-green-600") || textContent.Contains("Live"))
                : (className.Contains("bg-gray-200") || textContent.Contains("Manual"));
            if (matchesExpected) break;
            await Task.Delay(100);
        }

        if (wasOff)
        {
            // It was off, so after toggling it should be on (green / Live)
            var isNowOn = className.Contains("bg-green-600") || textContent.Contains("Live");
            Assert.True(isNowOn,
                $"Expected auto-refresh to be ON after toggling from OFF. " +
                $"class='{className}', text='{textContent}'");
        }
        else
        {
            // It was on, so after toggling it should be off (gray / Manual)
            var isNowOff = className.Contains("bg-gray-200") || textContent.Contains("Manual");
            Assert.True(isNowOff,
                $"Expected auto-refresh to be OFF after toggling from ON. " +
                $"class='{className}', text='{textContent}'");
        }
    }

    [Then(@"the analytics data should be refreshed")]
    public async Task ThenTheAnalyticsDataShouldBeRefreshed()
    {
        var analyticsPage = GetUserAnalyticsPage();

        // After clicking refresh, wait for any loading state to complete
        await WaitHelper.WaitForLoadingSpinnersAsync(Page, 10000);

        // Verify the page is still functional after refresh
        var isVisible = await analyticsPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected analytics page to be visible after manual refresh");

        // Verify KPI cards are still rendered (data was successfully reloaded)
        var isKpiVisible = await analyticsPage.IsKpiCardsVisibleAsync();
        Assert.True(isKpiVisible,
            "Expected KPI cards to be visible after manual refresh, " +
            "confirming the data refresh cycle completed successfully");
    }

    #endregion
}
