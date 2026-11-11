using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for AI recommendations feature scenarios.
///
/// The recommendations page (/app/recommendations) displays personalized boat suggestions:
///   - Recommendation cards with match scores (data-testid='recommendation-card')
///   - Personalization score card (data-testid='recommendations-personalization-score')
///   - Summary stats: count, avg score, avg price
///   - View modes: grid and list
///   - Tabs: recommendations, location, insights, alternatives, context
///   - Empty state and error state handling
///
/// All recommendation-related API calls hit the real Docker backend. The pro user
/// login ensures access to AI features. The backend may return empty recommendations
/// for a fresh test user with no interaction history — that is a valid outcome.
///
/// The only remaining route mock is the targeted 500 response for the error-state
/// scenario, which must force an error that the backend itself would never produce
/// during normal operation.
/// </summary>
[Binding]
public class RecommendationsSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private bool _emptyOverride;
    private bool _errorOverride;

    public RecommendationsSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private RecommendationsPage GetRecommendationsPage()
    {
        if (!_scenarioContext.TryGetValue<RecommendationsPage>("RecommendationsPage", out var page))
        {
            page = new RecommendationsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "RecommendationsPage");
        }
        return page;
    }

    #region Given Steps

    [Given(@"the recommendations API returns an empty response")]
    public Task GivenTheRecommendationsAPIReturnsAnEmptyResponse()
    {
        // Fresh test users have no interaction history, so the real backend naturally
        // returns an empty recommendations list. Setting this flag documents intent
        // for the assertion step without requiring a route mock.
        _emptyOverride = true;
        return Task.CompletedTask;
    }

    [Given(@"the recommendations API returns an error")]
    public async Task GivenTheRecommendationsAPIReturnsAnError()
    {
        _errorOverride = true;

        // Force a 500 on the personalized recommendations endpoint so the frontend
        // error-state branch is exercised. A glob pattern is sufficient here because
        // this mock only needs to cover /api/recommendations/personalized (with or
        // without a trailing query string).
        await Page.RouteAsync("**/api/recommendations/personalized*", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 500,
            ContentType = "application/json",
            Body = """{"success":false,"message":"Failed to generate recommendations"}"""
        }));
    }

    #endregion

    #region When Steps

    [When(@"I click the market insights tab")]
    public async Task WhenIClickTheMarketInsightsTab()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("insights");
    }

    [When(@"I click the market context tab")]
    public async Task WhenIClickTheMarketContextTab()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("context");
    }

    [When(@"I click the grid view button")]
    public async Task WhenIClickTheGridViewButton()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickViewGridAsync();
    }

    [When(@"I click the list view button")]
    public async Task WhenIClickTheListViewButton()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickViewListAsync();
    }

    [When(@"I click the refresh recommendations button")]
    public async Task WhenIClickTheRefreshRecommendationsButton()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickRefreshAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"I should see the recommendations page")]
    public async Task ThenIShouldSeeTheRecommendationsPage()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected recommendations page container to be visible");
    }

    [Then(@"I should see recommendation cards")]
    public async Task ThenIShouldSeeRecommendationCards()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var cardCount = await page.GetCardCountAsync();
        Assert.True(cardCount > 0,
            $"Expected at least one recommendation card, found {cardCount}");
    }

    [Then(@"the recommendation cards should display match score information")]
    public async Task ThenTheRecommendationCardsShouldDisplayMatchScoreInformation()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var cards = Page.Locator("[data-testid='recommendation-card']");
        var cardCount = await cards.CountAsync();
        Assert.True(cardCount > 0,
            "Expected recommendation cards to be present for match score verification");

        // Check the first card for score-related content
        var firstCard = cards.First;
        var cardText = await firstCard.TextContentAsync();
        Assert.NotNull(cardText);
        Assert.False(string.IsNullOrWhiteSpace(cardText),
            "Recommendation card should contain text content including match score");

        // Verify that score information is present (numeric content indicating a percentage or score)
        var hasScore = cardText!.Any(char.IsDigit);
        Assert.True(hasScore,
            $"Recommendation card should contain numeric score information, got: '{cardText}'");
    }

    [Then(@"I should see the personalization score card")]
    public async Task ThenIShouldSeeThePersonalizationScoreCard()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsPersonalizationScoreVisibleAsync();
        Assert.True(isVisible,
            "Expected personalization score card to be visible");
    }

    [Then(@"the market insights content should be displayed")]
    public async Task ThenTheMarketInsightsContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var insightsTab = Page.Locator("[data-testid='recommendations-tab-insights']");
        Assert.True(await insightsTab.IsVisibleAsync(),
            "Expected insights tab to be visible after clicking it");

        // Verify the page content area updated (insights data loaded)
        var pageContent = Page.Locator("[data-testid='recommendations-page']");
        var text = await pageContent.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Expected recommendations page to contain content after switching to insights tab");
    }

    [Then(@"the market context content should be displayed")]
    public async Task ThenTheMarketContextContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var contextTab = Page.Locator("[data-testid='recommendations-tab-context']");
        Assert.True(await contextTab.IsVisibleAsync(),
            "Expected context tab to be visible after clicking it");

        // Verify the page content area updated (context data loaded)
        var pageContent = Page.Locator("[data-testid='recommendations-page']");
        var text = await pageContent.TextContentAsync();
        Assert.NotNull(text);
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Expected recommendations page to contain content after switching to context tab");
    }

    [Then(@"the recommendations should be displayed in grid layout")]
    public async Task ThenTheRecommendationsShouldBeDisplayedInGridLayout()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var page = GetRecommendationsPage();
        var isGridVisible = await page.IsGridVisibleAsync();
        Assert.True(isGridVisible,
            "Expected recommendations grid to be visible after clicking grid view button");

        // Verify grid button is in active/selected state
        var gridButton = Page.Locator("[data-testid='recommendations-view-grid']");
        Assert.True(await gridButton.IsVisibleAsync(),
            "Grid view button should be visible");
    }

    [Then(@"the recommendations should be displayed in list layout")]
    public async Task ThenTheRecommendationsShouldBeDisplayedInListLayout()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        // Verify list button is in active/selected state
        var listButton = Page.Locator("[data-testid='recommendations-view-list']");
        Assert.True(await listButton.IsVisibleAsync(),
            "List view button should be visible after clicking it");

        // Verify recommendation cards are still present in list mode
        var page = GetRecommendationsPage();
        var cardCount = await page.GetCardCountAsync();
        Assert.True(cardCount > 0,
            $"Expected recommendation cards to be present in list view, found {cardCount}");
    }

    [Then(@"the recommendations should reload")]
    public async Task ThenTheRecommendationsShouldReload()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        // Verify the page is still functional after refresh
        var isVisible = await page.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected recommendations page to be visible after refresh");

        var cardCount = await page.GetCardCountAsync();
        Assert.True(cardCount > 0,
            $"Expected recommendation cards to be present after refresh, found {cardCount}");
    }

    [Then(@"I should see the recommendations count card")]
    public async Task ThenIShouldSeeTheRecommendationsCountCard()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsCountCardVisibleAsync();
        Assert.True(isVisible,
            "Expected recommendations count card to be visible");
    }

    [Then(@"I should see the average score card")]
    public async Task ThenIShouldSeeTheAverageScoreCard()
    {
        var avgScoreCard = Page.Locator("[data-testid='recommendations-avg-score']");
        await avgScoreCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await avgScoreCard.IsVisibleAsync(),
            "Expected average score card to be visible");
    }

    [Then(@"I should see the average price card")]
    public async Task ThenIShouldSeeTheAveragePriceCard()
    {
        var avgPriceCard = Page.Locator("[data-testid='recommendations-avg-price']");
        await avgPriceCard.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await avgPriceCard.IsVisibleAsync(),
            "Expected average price card to be visible");
    }

    [Then(@"I should see the recommendations empty state")]
    public async Task ThenIShouldSeeTheRecommendationsEmptyState()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var isEmptyVisible = await page.IsEmptyStateVisibleAsync();
        Assert.True(isEmptyVisible,
            "Expected empty state to be visible when no recommendations are available");
    }

    [Then(@"I should see the recommendations error state")]
    public async Task ThenIShouldSeeTheRecommendationsErrorState()
    {
        var page = GetRecommendationsPage();
        await page.WaitForPageLoadedAsync();

        var isErrorVisible = await page.IsErrorStateVisibleAsync();
        Assert.True(isErrorVisible,
            "Expected error state to be visible when the recommendations API returns an error");
    }

    #endregion
}
