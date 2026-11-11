using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Testing.Contracts;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for deal finder feature scenarios.
///
/// The deal finder page (/app/deals) displays a grid of boat deals with scoring,
/// filters, and AI insights. Each deal card shows:
///   - Title (data-testid='deal-title')
///   - Price (data-testid='deal-price')
///   - Score badge (data-testid='deal-score-badge')
///   - View details button (data-testid='deal-view-details')
///   - Add to favorites button (data-testid='deal-add-favorite')
///   - AI insight section (data-testid='deal-ai-insight')
///
/// Stats bar shows: total deals, amazing deals, price drops, average score.
///
/// All scenarios run against the real Docker backend with seeded data.
/// The Deals seed scenario populates boats with varied DealScore values.
/// The "no deals" scenario resets the DB to BasicUsersOnly (no boats)
/// so the frontend's deals-empty-state element is rendered naturally.
/// </summary>
[Binding]
public class DealFinderSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private bool _emptyDealsOverride;

    public DealFinderSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private DealFinderPage GetDealFinderPage()
    {
        if (!_scenarioContext.TryGetValue<DealFinderPage>("DealFinderPage", out var page))
        {
            page = new DealFinderPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "DealFinderPage");
        }
        return page;
    }

    #region Given Steps

    [Given(@"the deals API returns an empty response")]
    public async Task GivenTheDealsAPIReturnsAnEmptyResponse()
    {
        // Reset the DB to BasicUsersOnly — no boats, no deal scores.
        // This causes the real backend to return an empty listings result,
        // which makes the frontend render deals-empty-state naturally.
        // The "AI insight on deal card" scenario that follows this one
        // is tagged @reset so it reseeds the Deals boat catalog before running.
        _emptyDealsOverride = true;
        await ServerFixture.ResetTestDataAsync(E2ESeedScenario.BasicUsersOnly);
    }

    #endregion

    #region When Steps

    [When(@"I click the filters toggle")]
    public async Task WhenIClickTheFiltersToggle()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();
        await dealFinderPage.ClickFiltersToggleAsync();
    }

    [When(@"I click view details on the first deal")]
    public async Task WhenIClickViewDetailsOnTheFirstDeal()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();
        await dealFinderPage.ClickViewDetailsAsync(0);
    }

    [When(@"I click add to favorites on the first deal")]
    public async Task WhenIClickAddToFavoritesOnTheFirstDeal()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();
        await dealFinderPage.ClickAddToFavoritesAsync(0);
    }

    [When(@"I click the refresh deals button")]
    public async Task WhenIClickTheRefreshDealsButton()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();
        await dealFinderPage.ClickRefreshAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"I should see the deals page")]
    public async Task ThenIShouldSeeTheDealsPage()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        var pageContainer = Page.Locator("[data-testid='deals-page']");
        await pageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        Assert.True(await pageContainer.IsVisibleAsync(),
            "Expected deals page container to be visible");
    }

    [Then(@"I should see the deals grid")]
    public async Task ThenIShouldSeeTheDealsGrid()
    {
        var dealFinderPage = GetDealFinderPage();
        var isVisible = await dealFinderPage.IsDealsGridVisibleAsync();
        Assert.True(isVisible,
            "Expected deals grid to be visible on the deals page");

        // Wait for at least one deal card to appear. The deals page loads data
        // asynchronously via $effect -> loadDeals(), so deal cards may not be
        // in the DOM immediately after the grid container renders.
        var dealCard = Page.Locator("[data-testid='deal-card']").First;
        await dealCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        var cardCount = await dealFinderPage.GetDealCardCountAsync();
        Assert.True(cardCount > 0,
            $"Expected at least one deal card in the deals grid, found {cardCount}");
    }

    [Then(@"I should see the deals stats bar")]
    public async Task ThenIShouldSeeTheDealsStatsBar()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();
        var isVisible = await dealFinderPage.IsStatsBarVisibleAsync();
        Assert.True(isVisible,
            "Expected deals stats bar to be visible");
    }

    [Then(@"the stats bar should show total deals")]
    public async Task ThenTheStatsBarShouldShowTotalDeals()
    {
        var statTotal = Page.Locator("[data-testid='deals-stat-total']");
        await statTotal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await statTotal.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Total deals stat should contain text content");
    }

    [Then(@"the stats bar should show amazing deals count")]
    public async Task ThenTheStatsBarShouldShowAmazingDealsCount()
    {
        var statAmazing = Page.Locator("[data-testid='deals-stat-amazing']");
        await statAmazing.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await statAmazing.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Amazing deals stat should contain text content");
    }

    [Then(@"the stats bar should show price drops count")]
    public async Task ThenTheStatsBarShouldShowPriceDropsCount()
    {
        var statDrops = Page.Locator("[data-testid='deals-stat-drops']");
        await statDrops.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await statDrops.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Price drops stat should contain text content");
    }

    [Then(@"the stats bar should show average score")]
    public async Task ThenTheStatsBarShouldShowAverageScore()
    {
        var statAvg = Page.Locator("[data-testid='deals-stat-avg-score']");
        await statAvg.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await statAvg.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Average score stat should contain text content");
    }

    [Then(@"the first deal card should show a title")]
    public async Task ThenTheFirstDealCardShouldShowATitle()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        var dealTitle = Page.Locator("[data-testid='deal-title']").First;
        await dealTitle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await dealTitle.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Deal card title should contain text content");
    }

    [Then(@"the first deal card should show a price")]
    public async Task ThenTheFirstDealCardShouldShowAPrice()
    {
        var dealPrice = Page.Locator("[data-testid='deal-price']").First;
        await dealPrice.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var text = await dealPrice.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Deal card price should contain text content");
        Assert.Contains("$", text!,
            StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the first deal card should show a score badge")]
    public async Task ThenTheFirstDealCardShouldShowAScoreBadge()
    {
        var dealFinderPage = GetDealFinderPage();
        var score = await dealFinderPage.GetFirstDealScoreAsync();
        Assert.NotNull(score);
        Assert.False(string.IsNullOrWhiteSpace(score),
            "Deal score badge should contain a score value");
    }

    [Then(@"the deal score badge should be visible")]
    public async Task ThenTheDealScoreBadgeShouldBeVisible()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        var scoreBadge = Page.Locator("[data-testid='deal-score-badge']").First;
        await scoreBadge.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await scoreBadge.IsVisibleAsync(),
            "Deal score badge should be visible");
    }

    [Then(@"the deal score badge should contain a numeric score")]
    public async Task ThenTheDealScoreBadgeShouldContainANumericScore()
    {
        var dealFinderPage = GetDealFinderPage();
        var score = await dealFinderPage.GetFirstDealScoreAsync();
        Assert.NotNull(score);

        // The score text may contain additional text like "92/100" or just "92"
        var hasDigit = score!.Any(char.IsDigit);
        Assert.True(hasDigit,
            $"Deal score badge should contain a numeric value, got: '{score}'");
    }

    [Then(@"the filters panel should be visible")]
    public async Task ThenTheFiltersPanelShouldBeVisible()
    {
        var dealFinderPage = GetDealFinderPage();
        var isVisible = await dealFinderPage.IsFiltersPanelVisibleAsync();
        Assert.True(isVisible,
            "Filters panel should be visible after clicking the filters toggle");
    }

    [Then(@"the filters panel should not be visible")]
    public async Task ThenTheFiltersPanelShouldNotBeVisible()
    {
        var filtersPanel = Page.Locator("[data-testid='deals-filters-panel']");
        var count = await filtersPanel.CountAsync();
        if (count > 0)
        {
            var isVisible = await filtersPanel.IsVisibleAsync();
            Assert.False(isVisible,
                "Filters panel should not be visible after toggling the filters off");
        }
        // If count == 0, the panel was removed from the DOM, which is also acceptable
    }

    [Then(@"I should be navigated to the boat detail page")]
    public async Task ThenIShouldBeNavigatedToTheBoatDetailPage()
    {
        // Wait for navigation to a boat detail page (URL contains /boat-listings/ or /listings/)
        await WaitHelper.WaitForConditionAsync(
            () =>
            {
                var url = Page.Url;
                return Task.FromResult(url.Contains("/boat-listings/") || url.Contains("/listings/") || url.Contains("/app/boat-listings/"));
            },
            timeout: 10000,
            pollInterval: 200);

        Assert.True(
            Page.Url.Contains("/boat-listings/") || Page.Url.Contains("/listings/") || Page.Url.Contains("/app/boat-listings/"),
            $"Expected navigation to boat detail page, got: {Page.Url}");
    }

    [Then(@"the deals grid should reload")]
    public async Task ThenTheDealsGridShouldReload()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        // Verify the grid is still visible after refresh
        var isVisible = await dealFinderPage.IsDealsGridVisibleAsync();
        Assert.True(isVisible,
            "Deals grid should be visible after refresh");

        // Wait for deal cards to re-appear after the refresh triggers a new loadDeals()
        var dealCard = Page.Locator("[data-testid='deal-card']").First;
        await dealCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        var cardCount = await dealFinderPage.GetDealCardCountAsync();
        Assert.True(cardCount > 0,
            $"Expected deal cards to be present after refresh, found {cardCount}");
    }

    [Then(@"I should see the deals empty state")]
    public async Task ThenIShouldSeeTheDealsEmptyState()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        var isEmptyVisible = await dealFinderPage.IsEmptyStateVisibleAsync();
        Assert.True(isEmptyVisible,
            "Expected empty state to be visible when no deals are available");
    }

    [Then(@"I should see an AI insight section on a deal card")]
    public async Task ThenIShouldSeeAnAIInsightSectionOnADealCard()
    {
        var dealFinderPage = GetDealFinderPage();
        await dealFinderPage.WaitForPageLoadedAsync();

        var isVisible = await dealFinderPage.IsAiInsightVisibleAsync();
        Assert.True(isVisible,
            "Expected AI insight section to be visible on at least one deal card");

        var aiInsight = Page.Locator("[data-testid='deal-ai-insight']").First;
        var text = await aiInsight.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "AI insight section should contain descriptive text");
    }

    #endregion
}
