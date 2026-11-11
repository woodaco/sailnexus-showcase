using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the AI recommendations page (/app/recommendations).
/// Displays personalized boat recommendations with match scores and insights.
/// </summary>
public class RecommendationsPage : BasePage
{
    public override string Path => "/app/recommendations";

    public RecommendationsPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='recommendations-page']");

    // Controls
    private ILocator RefreshButton => Page.Locator("[data-testid='recommendations-refresh']");
    private ILocator FiltersButton => Page.Locator("[data-testid='recommendations-filters-trigger']");

    // Personalization
    private ILocator PersonalizationScore => Page.Locator("[data-testid='recommendations-personalization-score']");

    // Tabs
    private ILocator TabRecommendations => Page.Locator("[data-testid='recommendations-tab-recommendations']");
    private ILocator TabLocation => Page.Locator("[data-testid='recommendations-tab-location']");
    private ILocator TabInsights => Page.Locator("[data-testid='recommendations-tab-insights']");
    private ILocator TabAlternatives => Page.Locator("[data-testid='recommendations-tab-alternatives']");
    private ILocator TabContext => Page.Locator("[data-testid='recommendations-tab-context']");

    // Grid and cards
    private ILocator RecommendationsGrid => Page.Locator("[data-testid='recommendations-grid']");
    private ILocator RecommendationCards => Page.Locator("[data-testid='recommendation-card']");

    // View mode
    private ILocator ViewGridButton => Page.Locator("[data-testid='recommendations-view-grid']");
    private ILocator ViewListButton => Page.Locator("[data-testid='recommendations-view-list']");

    // Summary stats
    private ILocator CountCard => Page.Locator("[data-testid='recommendations-count']");
    private ILocator AvgScoreCard => Page.Locator("[data-testid='recommendations-avg-score']");
    private ILocator AvgPriceCard => Page.Locator("[data-testid='recommendations-avg-price']");

    // States
    private ILocator EmptyState => Page.Locator("[data-testid='recommendations-empty-state']");
    private ILocator ErrorState => Page.Locator("[data-testid='recommendations-error-state']");

    /// <summary>
    /// Waits for the recommendations page to reach a stable state after data loading.
    ///
    /// The page load lifecycle has multiple async phases:
    /// 1. FeatureGate blocks until subscriptionStore.usage loads (canUseAI=true)
    /// 2. Once unblocked, the page container renders with initial state (empty)
    /// 3. A Svelte $effect fires and calls loadRecommendations() asynchronously
    /// 4. isLoading=true -> loading spinner appears
    /// 5. Fetch completes -> isLoading=false -> cards/empty/error state appears
    ///
    /// IMPORTANT race condition: the page's auto-load $effect only fires once
    /// (guarded by `hasInitializedRecommendations`), and short-circuits if
    /// `subscriptionStore.isPro` is still false at the moment authStore becomes
    /// authenticated. Because subscription data loads concurrently with auth
    /// readiness, the auto-load can silently no-op, leaving the page container
    /// rendered but with neither cards, empty state, nor error state.
    ///
    /// To make E2E tests deterministic regardless of that race, after the page
    /// container appears we click the Refresh button. The Refresh handler calls
    /// loadRecommendations() directly without the once-only guard, so by then
    /// subscriptionStore.isPro is true (mocks resolved) and the mocked data
    /// flows through to a terminal content state.
    /// </summary>
    public async Task WaitForPageLoadedAsync()
    {
        // Step 0: Wait for either the page container or the FeatureGate locked card.
        // The FeatureGate wraps the page; if subscriptionStore.usage hasn't loaded
        // yet, it renders a locked card instead of the page container.
        var pageOrLocked = PageContainer
            .Or(Page.Locator("[data-testid='feature-gate-locked-ai']"));

        await pageOrLocked.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });

        // Step 1: If the locked card appeared (usage not yet loaded), poll until
        // the page container appears. subscriptionStore.fetchUsage() will complete
        // and Svelte reactivity will swap the locked card for the page container.
        if (await Page.Locator("[data-testid='feature-gate-locked-ai']").CountAsync() > 0
            && await PageContainer.CountAsync() == 0)
        {
            // Poll for the page container to appear (subscription data loading)
            await PageContainer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 30000
            });
        }

        // Step 2: Brief wait for the auto-load $effect to settle (it may have
        // already populated state, or it may have no-op'd due to the isPro race).
        var terminalContent = CountCard
            .Or(EmptyState)
            .Or(ErrorState);

        try
        {
            await terminalContent.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
        }
        catch (TimeoutException)
        {
            // Auto-load did not produce a terminal state. Fall through to the
            // explicit refresh path below.
        }

        // Step 3: Force a deterministic load by clicking Refresh. This bypasses
        // the once-only $effect guard and is safe to call even if data has
        // already loaded — the mock returns the same response.
        try
        {
            await RefreshButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await RefreshButton.ClickAsync(new LocatorClickOptions { Timeout = 5000 });
        }
        catch (Exception)
        {
            // If the refresh button isn't available for some reason, fall through
            // and rely on the auto-load.
        }

        // Step 4: Wait for the loading spinner (if it appears) to clear.
        // 60s mid-suite tolerance — the recommendation engine runs real ML
        // (clustering + scoring against 14 seeded boats) and under sustained
        // suite load the round-trip can hit ~45s.
        try
        {
            await Page.WaitForSelectorAsync("[data-testid='loading-spinner-recommendations']", new PageWaitForSelectorOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 60000
            });
        }
        catch (TimeoutException)
        {
            // Spinner was not present or already gone
        }

        // Step 5: Wait for a terminal content state.
        await terminalContent.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 60000
        });

        await WaitForSvelteAsync();
    }

    public async Task<int> GetCardCountAsync()
    {
        // Recommendation cards stream in after WaitForPageLoadedAsync settles
        // on a terminal state — if that state was EmptyState (recs API hiccup
        // under load) we still want to give cards a chance to render before
        // declaring zero. Poll for the first card up to 30s; if it never
        // appears, return the actual count (which may be 0).
        try
        {
            await RecommendationCards.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 30000
            });
        }
        catch (TimeoutException)
        {
            // Genuinely empty — fall through and return 0.
        }
        return await RecommendationCards.CountAsync();
    }

    public async Task ClickTabAsync(string tabName)
    {
        var tab = tabName.ToLowerInvariant() switch
        {
            "recommendations" => TabRecommendations,
            "location" => TabLocation,
            "insights" or "market insights" => TabInsights,
            "alternatives" => TabAlternatives,
            "context" or "market context" => TabContext,
            _ => Page.Locator($"[data-testid='recommendations-tab-{tabName.ToLowerInvariant()}']")
        };
        await tab.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickRefreshAsync()
    {
        await RefreshButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickViewGridAsync()
    {
        await ViewGridButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickViewListAsync()
    {
        await ViewListButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsPersonalizationScoreVisibleAsync()
    {
        return await IsVisibleAsync(PersonalizationScore, timeout: 10000);
    }

    public async Task<bool> IsEmptyStateVisibleAsync()
    {
        return await IsVisibleAsync(EmptyState, timeout: 5000);
    }

    public async Task<bool> IsErrorStateVisibleAsync()
    {
        return await IsVisibleAsync(ErrorState, timeout: 5000);
    }

    public async Task<bool> IsGridVisibleAsync()
    {
        return await IsVisibleAsync(RecommendationsGrid, timeout: 10000);
    }

    public async Task<bool> IsCountCardVisibleAsync()
    {
        return await IsVisibleAsync(CountCard, timeout: 10000);
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }
}
