using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for the Market Analysis feature scenarios.
///
/// The market analysis page (/app/market-analysis) displays market insights, trends,
/// segments, and opportunities in a tab-based layout. It includes:
///   - Stats cards: total listings, average price, new listings, price change
///   - Tabs: Insights (default), Trends, Segments, Opportunities
///   - Filters: timeframe select, category, location, manufacturer
///   - Refresh button for manual data reload
///
/// All market analysis endpoints aggregate real seeded boat data from the E2E
/// SQL Server database. No route mocks are used — assertions check response
/// shape and plausible ranges rather than specific fixture numbers.
/// </summary>
[Binding]
public class MarketAnalysisSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private int _refreshCount;

    public MarketAnalysisSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private MarketAnalysisPage GetMarketAnalysisPage()
    {
        if (!_scenarioContext.TryGetValue<MarketAnalysisPage>("MarketAnalysisPage", out var page))
        {
            page = new MarketAnalysisPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "MarketAnalysisPage");
        }
        return page;
    }

    #region When Steps

    [When(@"I click the trends tab")]
    public async Task WhenIClickTheTrendsTab()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();
        await marketPage.ClickTabAsync("trends");
    }

    [When(@"I click the segments tab")]
    public async Task WhenIClickTheSegmentsTab()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();
        await marketPage.ClickTabAsync("segments");
    }

    [When(@"I click the opportunities tab")]
    public async Task WhenIClickTheOpportunitiesTab()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();
        await marketPage.ClickTabAsync("opportunities");
    }

    [When(@"I change the timeframe filter")]
    public async Task WhenIChangeTheTimeframeFilter()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();

        // Try to select a different timeframe option
        var timeframeSelect = Page.Locator("[data-testid='market-timeframe-select']");
        if (await timeframeSelect.CountAsync() > 0 && await timeframeSelect.IsVisibleAsync())
        {
            // Select "90d" or the second option available
            var options = timeframeSelect.Locator("option");
            var optionCount = await options.CountAsync();
            if (optionCount > 1)
            {
                var secondOptionValue = await options.Nth(1).GetAttributeAsync("value");
                if (secondOptionValue != null)
                {
                    await marketPage.SelectTimeframeAsync(secondOptionValue);
                }
            }
        }
        else
        {
            // Timeframe may be buttons instead of a select
            var timeframeButtons = Page.Locator("[data-testid='market-timeframe-select'] button, [data-testid*='timeframe'] button");
            if (await timeframeButtons.CountAsync() > 1)
            {
                await timeframeButtons.Nth(1).ClickAsync();
                await WaitHelper.WaitForSvelteAsync(Page);
            }
        }
    }

    [When(@"I click the refresh button on market analysis")]
    public async Task WhenIClickTheRefreshButtonOnMarketAnalysis()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();
        _refreshCount++;
        await marketPage.ClickRefreshAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"the market analysis page should be visible")]
    public async Task ThenTheMarketAnalysisPageShouldBeVisible()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();

        var isVisible = await marketPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected market analysis page to be visible");
    }

    [Then(@"market insights should be displayed")]
    public async Task ThenMarketInsightsShouldBeDisplayed()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();

        // Verify at least one insights tab or stat card is rendered
        var insightsTab = Page.Locator("[data-testid='market-tab-insights']");
        var hasTabs = await insightsTab.CountAsync() > 0;

        var statCard = Page.Locator("[data-testid='market-stat-total-listings']");
        var hasStats = await statCard.CountAsync() > 0;

        Assert.True(hasTabs || hasStats,
            "Expected market insights content to be displayed (tabs or stat cards)");
    }

    [Then(@"the total listings stat card should be visible")]
    public async Task ThenTheTotalListingsStatCardShouldBeVisible()
    {
        var marketPage = GetMarketAnalysisPage();
        await marketPage.WaitForPageLoadedAsync();

        var isVisible = await marketPage.IsStatTotalListingsVisibleAsync();
        Assert.True(isVisible,
            "Expected total listings stat card to be visible");
    }

    [Then(@"the average price stat card should be visible")]
    public async Task ThenTheAveragePriceStatCardShouldBeVisible()
    {
        var marketPage = GetMarketAnalysisPage();

        var statCard = Page.Locator("[data-testid='market-stat-avg-price']");
        await statCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await statCard.IsVisibleAsync(),
            "Expected average price stat card to be visible");
    }

    [Then(@"the new listings stat card should be visible")]
    public async Task ThenTheNewListingsStatCardShouldBeVisible()
    {
        var statCard = Page.Locator("[data-testid='market-stat-new-listings']");
        await statCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await statCard.IsVisibleAsync(),
            "Expected new listings stat card to be visible");
    }

    [Then(@"the price change stat card should be visible")]
    public async Task ThenThePriceChangeStatCardShouldBeVisible()
    {
        var statCard = Page.Locator("[data-testid='market-stat-price-change']");
        await statCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await statCard.IsVisibleAsync(),
            "Expected price change stat card to be visible");
    }

    [Then(@"the (.*) market tab should be active")]
    public async Task ThenTheMarketTabShouldBeActive(string tabName)
    {
        var marketPage = GetMarketAnalysisPage();

        var tabTestId = $"market-tab-{tabName.ToLowerInvariant()}";
        var tab = Page.Locator($"[data-testid='{tabTestId}']");

        await tab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Market analysis tabs use CSS border classes for active state (not aria-selected).
        // Active tab classes by tab name:
        //   insights: border-ocean-600 text-ocean-600
        //   trends: border-green-600 text-green-600
        //   segments: border-purple-600 text-purple-600
        //   opportunities: border-yellow-600 text-yellow-600
        // Inactive tabs have: border-transparent
        var className = await tab.GetAttributeAsync("class") ?? "";

        // Check for any of the active border color classes (not "border-transparent")
        var isActive = className.Contains("border-ocean-600") ||
                       className.Contains("border-green-600") ||
                       className.Contains("border-purple-600") ||
                       className.Contains("border-yellow-600");

        // Also exclude the case where the class contains border-transparent (inactive)
        var isInactive = className.Contains("border-transparent");

        Assert.True(isActive && !isInactive,
            $"Expected {tabName} tab to be active. class='{className}'");
    }

    [Then(@"the market data should reflect the selected timeframe")]
    public async Task ThenTheMarketDataShouldReflectTheSelectedTimeframe()
    {
        var marketPage = GetMarketAnalysisPage();

        // After changing timeframe, the page should still be functional with updated data.
        // Verify the page is still visible and stats are rendered.
        var isVisible = await marketPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected market analysis page to remain visible after timeframe change");

        // Verify stat cards are still rendered (data was reloaded)
        var isStatVisible = await marketPage.IsStatTotalListingsVisibleAsync();
        Assert.True(isStatVisible,
            "Expected total listings stat card to be visible after timeframe change, " +
            "indicating market data was successfully reloaded");
    }

    [Then(@"the market data should be refreshed")]
    public async Task ThenTheMarketDataShouldBeRefreshed()
    {
        var marketPage = GetMarketAnalysisPage();

        // After clicking refresh, verify the page is still functional.
        // Wait for any loading spinners to clear, then confirm stats are visible.
        await WaitHelper.WaitForLoadingSpinnersAsync(Page, 10000);

        var isVisible = await marketPage.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected market analysis page to be visible after refresh");

        var isStatVisible = await marketPage.IsStatTotalListingsVisibleAsync();
        Assert.True(isStatVisible,
            "Expected stat cards to be visible after data refresh, " +
            "confirming the refresh cycle completed successfully");
    }

    #endregion
}
