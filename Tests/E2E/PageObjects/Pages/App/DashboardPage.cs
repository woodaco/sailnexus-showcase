using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the user dashboard page.
/// The dashboard uses a tab-based UI with four tabs: Overview, Favorites, Saved Searches, Price Alerts.
/// The Overview tab shows favorites-widget, price-alerts-widget, recommendations-widget,
/// recently-viewed-widget, and activity-timeline.
/// Each widget is wrapped in a CollapsibleWidget with a collapse-btn.
/// Stats cards (favorites-count, saved-searches-count, alerts-count, total-searches-count) are always visible.
/// </summary>
public class DashboardPage : BasePage
{
    public override string Path => "/app/dashboard";

    public DashboardPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Header elements
    private ILocator WelcomeMessage => Page.Locator("[data-testid='welcome-message']");
    private ILocator UserName => Page.Locator("[data-testid='user-name']");

    // Stats cards (always visible above tabs when not loading)
    private ILocator FavoritesCount => Page.Locator("[data-testid='dashboard-favorites-count']");
    private ILocator SavedSearchesCount => Page.Locator("[data-testid='saved-searches-count']");
    private ILocator ActiveAlertsCount => Page.Locator("[data-testid='alerts-count']");
    private ILocator TotalSearchesCount => Page.Locator("[data-testid='total-searches-count']");

    // Tab buttons
    private ILocator TabOverview => Page.Locator("[data-testid='tab-overview']");
    private ILocator TabFavorites => Page.Locator("[data-testid='tab-favorites']");
    private ILocator TabSearches => Page.Locator("[data-testid='tab-searches']");
    private ILocator TabAlerts => Page.Locator("[data-testid='tab-alerts']");

    // Widgets visible in Overview tab
    private ILocator FavoritesWidget => Page.Locator("[data-testid='favorites-widget']");
    private ILocator PriceAlertsWidget => Page.Locator("[data-testid='price-alerts-widget']");
    private ILocator RecommendationsWidget => Page.Locator("[data-testid='recommendations-widget']");

    // Recently Viewed widget
    private ILocator RecentlyViewedWidget => Page.Locator("[data-testid='recently-viewed-widget']");
    private ILocator RecentlyViewedItems => Page.Locator("[data-testid='recently-viewed-item']");

    // Activity Timeline widget
    private ILocator ActivityTimeline => Page.Locator("[data-testid='activity-timeline']");
    private ILocator ActivityItems => Page.Locator("[data-testid='activity-item']");
    private ILocator ActivityTimestamps => Page.Locator("[data-testid='activity-timestamp']");

    // Navigation links -- the overview tab has "View All" links inside widgets
    private ILocator ViewAllFavoritesLink => Page.Locator("[data-testid='favorites-widget'] a:has-text('View All'), a[href*='/favorites']:has-text('View All')");
    private ILocator ViewAllAlertsLink => Page.Locator("[data-testid='price-alerts-widget'] a:has-text('View All'), a[href*='/alerts']:has-text('View All')");
    // Saved Searches is a tab, not a widget in overview -- click the tab instead
    private ILocator ViewAllSearchesLink => Page.Locator("[data-testid='tab-searches']");

    // Quick action buttons
    private ILocator BrowseBoatsLink => Page.Locator("[data-testid='browse-boats'], a:has-text('Browse Boats'), button:has-text('Browse Boats')");
    private ILocator CreateAlertButton => Page.Locator("[data-testid='create-alert-btn'], button:has-text('Create Alert'), a:has-text('Create Alert')");
    private ILocator SearchBoatsButton => Page.Locator("[data-testid='search-boats-btn'], button:has-text('Search Boats'), a:has-text('Search Boats')");

    /// <summary>
    /// Waits for all stats cards to be visible. Stats cards only render once
    /// the dashboard exits its loading state (loading=false). This ensures
    /// checkAuth() and loadDashboardData() have completed before reading values.
    ///
    /// The dashboard rendering sequence is:
    ///   1. Page script starts executing (dashboard-page container appears)
    ///   2. checkAuth() runs -> isReady becomes true (may include SignalR timeout)
    ///   3. $effect fires loadDashboardData() -> loading=true -> spinner visible
    ///   4. 8 API calls complete via Promise.allSettled
    ///   5. loading=false -> spinner hides, stats cards render with in:fly transition
    ///   6. fly transitions animate opacity 0->1 over 400ms (with staggered delays up to 300ms)
    ///
    /// WaitForLoadingToCompleteAsync() may return before step 3 if called too early
    /// (spinner not yet in DOM). To handle this, we first wait for the dashboard-page
    /// container to prove the page script has started, then wait for any stats card to
    /// become visible (which proves loading completed and fly transitions finished).
    /// </summary>
    public async Task WaitForStatsCardsAsync()
    {
        // Wait for the dashboard-page container to prove the Svelte component has mounted.
        // This prevents WaitForLoadingToCompleteAsync from running before JS has executed.
        await Page.Locator("[data-testid='dashboard-page']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });

        await WaitForLoadingToCompleteAsync();

        // Wait for any stat card to appear (they all render together after loading=false).
        // The 30s timeout accounts for checkAuth() SignalR timeout (up to ~5s) +
        // loadDashboardData() + fly animation (up to 700ms).
        await Page.Locator("[data-testid='dashboard-favorites-count'], [data-testid='saved-searches-count'], [data-testid='alerts-count'], [data-testid='total-searches-count']").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });

        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Gets the welcome message text
    /// </summary>
    public async Task<string?> GetWelcomeMessageAsync()
    {
        return await GetTextContentAsync(WelcomeMessage);
    }

    /// <summary>
    /// Gets the displayed user name
    /// </summary>
    public async Task<string?> GetUserNameAsync()
    {
        return await GetTextContentAsync(UserName);
    }

    /// <summary>
    /// Gets the favorites count from the stats card
    /// </summary>
    public async Task<int> GetFavoritesCountAsync()
    {
        await WaitForStatsCardsAsync();
        var text = await GetTextContentAsync(FavoritesCount);
        if (int.TryParse(text?.Trim(), out var count))
        {
            return count;
        }
        return 0;
    }

    /// <summary>
    /// Gets the saved searches count from the stats card
    /// </summary>
    public async Task<int> GetSavedSearchesCountAsync()
    {
        await WaitForStatsCardsAsync();
        var text = await GetTextContentAsync(SavedSearchesCount);
        if (int.TryParse(text?.Trim(), out var count))
        {
            return count;
        }
        return 0;
    }

    /// <summary>
    /// Gets the active alerts count from the stats card
    /// </summary>
    public async Task<int> GetActiveAlertsCountAsync()
    {
        await WaitForStatsCardsAsync();
        var text = await GetTextContentAsync(ActiveAlertsCount);
        if (int.TryParse(text?.Trim(), out var count))
        {
            return count;
        }
        return 0;
    }

    /// <summary>
    /// Clicks a tab by its data-testid
    /// </summary>
    public async Task ClickTabAsync(string tabId)
    {
        var tab = Page.Locator($"[data-testid='tab-{tabId}']");
        await tab.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if favorites widget is visible (Overview tab)
    /// </summary>
    public async Task<bool> IsFavoritesWidgetVisibleAsync()
    {
        return await IsVisibleAsync(FavoritesWidget);
    }

    /// <summary>
    /// Checks if recommendations widget is visible (Overview tab).
    /// The recommendations widget is wrapped in a CollapsibleWidget that always renders
    /// its outer div, but it may be below the fold. Scrolls into view before checking.
    /// </summary>
    public async Task<bool> IsRecommendationsWidgetVisibleAsync()
    {
        try
        {
            // Wait for the widget to be attached to the DOM (CollapsibleWidget always renders)
            await RecommendationsWidget.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 15000
            });
            // Scroll into view since the widget is at the bottom of the overview tab
            await RecommendationsWidget.ScrollIntoViewIfNeededAsync();
            await WaitForSvelteAsync();
            return await RecommendationsWidget.IsVisibleAsync();
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    /// <summary>
    /// Checks if price alerts widget is visible (Overview tab)
    /// </summary>
    public async Task<bool> IsPriceAlertsWidgetVisibleAsync()
    {
        return await IsVisibleAsync(PriceAlertsWidget);
    }

    /// <summary>
    /// Checks if Saved Searches tab button is visible
    /// </summary>
    public async Task<bool> IsSavedSearchesTabVisibleAsync()
    {
        return await IsVisibleAsync(TabSearches);
    }

    /// <summary>
    /// Clicks View All Favorites link in the overview widget
    /// </summary>
    public async Task ClickViewAllFavoritesAsync()
    {
        // Ensure we are on the overview tab first
        await EnsureOverviewTabAsync();
        await ViewAllFavoritesLink.First.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Clicks View All Alerts -- navigates via the alert widget link or alerts tab
    /// </summary>
    public async Task ClickViewAllAlertsAsync()
    {
        // The price alerts widget in overview has a "Create Alert" button but no "View All" link.
        // Click the Alerts tab instead which shows all alerts.
        await TabAlerts.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks View All Saved Searches -- navigates to the searches tab
    /// </summary>
    public async Task ClickViewAllSearchesAsync()
    {
        await TabSearches.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks Browse Boats link/button
    /// </summary>
    public async Task ClickBrowseBoatsAsync()
    {
        await BrowseBoatsLink.First.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Clicks Create Alert quick action button
    /// </summary>
    public async Task ClickCreateAlertAsync()
    {
        await CreateAlertButton.First.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks Search Boats quick action button.
    /// The search-boats-btn only appears in the Favorites tab empty state (when user has no favorites).
    /// If the user has favorites, falls back to the Browse Boats button in the overview tab empty state,
    /// or navigates directly to the boat-listings page.
    /// </summary>
    public async Task ClickSearchBoatsAsync()
    {
        // Strategy 1: Try the Favorites tab empty state button
        await TabFavorites.ClickAsync();
        await WaitForSvelteAsync();

        var searchBtnCount = await SearchBoatsButton.CountAsync();
        if (searchBtnCount > 0 && await SearchBoatsButton.First.IsVisibleAsync())
        {
            await SearchBoatsButton.First.ClickAsync();
            await WaitForPageLoadAsync();
            return;
        }

        // Strategy 2: Try the Browse Boats button from the overview tab empty state
        await EnsureOverviewTabAsync();
        var browseBtnCount = await BrowseBoatsLink.CountAsync();
        if (browseBtnCount > 0 && await BrowseBoatsLink.First.IsVisibleAsync())
        {
            await BrowseBoatsLink.First.ClickAsync();
            await WaitForPageLoadAsync();
            return;
        }

        // Strategy 3: Navigate directly to boat-listings (the target of both buttons)
        await Page.GotoAsync(BaseUrl + "/app/boat-listings", new Microsoft.Playwright.PageGotoOptions
        {
            WaitUntil = Microsoft.Playwright.WaitUntilState.DOMContentLoaded
        });
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Gets recommended boat titles from the recommendations widget
    /// </summary>
    public async Task<List<string>> GetRecommendedBoatTitlesAsync()
    {
        var titles = new List<string>();

        if (!await IsRecommendationsWidgetVisibleAsync())
        {
            return titles;
        }

        // The recommendation cards use data-testid="recommendation-card" in DashboardOverviewTab.svelte.
        // Each card has an h4 element containing the title (recTitle = rec.title || year+make+model).
        var boatItems = RecommendationsWidget.Locator("[data-testid='recommendation-card']");
        var count = await boatItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var title = await boatItems.Nth(i).Locator("h4").TextContentAsync();
            if (!string.IsNullOrEmpty(title))
            {
                titles.Add(title.Trim());
            }
        }

        return titles;
    }

    /// <summary>
    /// Checks if the dashboard is fully loaded (welcome message visible).
    /// The welcome message is always rendered (even during loading), but it contains
    /// the user name which requires authStore.user to be populated. Uses a 30s timeout
    /// to account for SignalR connection timeouts during checkAuth().
    /// </summary>
    public async Task<bool> IsLoadedAsync()
    {
        try
        {
            await WelcomeMessage.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 30000
            });
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Waits for all dashboard content to load (stats cards and tab content).
    /// First ensures the dashboard Svelte component has mounted by waiting for
    /// the dashboard-page container, then waits for loading to complete and
    /// dashboard-specific elements to become visible.
    /// </summary>
    public async Task WaitForWidgetsToLoadAsync()
    {
        // Wait for the dashboard-page container to prove JS has started executing
        await Page.Locator("[data-testid='dashboard-page']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });

        await WaitForLoadingToCompleteAsync();

        // Wait for stats cards or tab content to appear (proves loading=false and content rendered)
        await Page.Locator("[data-testid='dashboard-favorites-count'], [data-testid='favorites-widget'], [data-testid='tab-overview']").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });

        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Ensures the Overview tab is active
    /// </summary>
    private async Task EnsureOverviewTabAsync()
    {
        var isSelected = await TabOverview.GetAttributeAsync("aria-selected");
        if (isSelected != "true")
        {
            await TabOverview.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    #region Recently Viewed Widget

    /// <summary>
    /// Checks if the recently viewed widget is visible in the Overview tab
    /// </summary>
    public async Task<bool> IsRecentlyViewedWidgetVisibleAsync()
    {
        await EnsureOverviewTabAsync();
        return await IsVisibleAsync(RecentlyViewedWidget);
    }

    /// <summary>
    /// Gets the count of recently viewed items displayed in the widget
    /// </summary>
    public async Task<int> GetRecentlyViewedCountAsync()
    {
        await EnsureOverviewTabAsync();
        return await RecentlyViewedItems.CountAsync();
    }

    #endregion

    #region Activity Timeline Widget

    /// <summary>
    /// Checks if the activity timeline widget is visible in the Overview tab
    /// </summary>
    public async Task<bool> IsActivityTimelineVisibleAsync()
    {
        await EnsureOverviewTabAsync();
        return await IsVisibleAsync(ActivityTimeline);
    }

    /// <summary>
    /// Gets the count of activity items displayed in the timeline
    /// </summary>
    public async Task<int> GetActivityItemCountAsync()
    {
        await EnsureOverviewTabAsync();
        return await ActivityItems.CountAsync();
    }

    /// <summary>
    /// Checks if activity items have timestamp elements
    /// </summary>
    public async Task<bool> DoActivityItemsHaveTimestampsAsync()
    {
        await EnsureOverviewTabAsync();
        var count = await ActivityTimestamps.CountAsync();
        return count > 0;
    }

    #endregion

    #region Collapsible Widget

    /// <summary>
    /// Clicks the collapse button on a specific widget identified by data-testid.
    /// Each widget wrapped in CollapsibleWidget has a collapse-btn inside it.
    /// </summary>
    public async Task CollapseWidgetAsync(string widgetTestId)
    {
        var widget = Page.Locator($"[data-testid='{widgetTestId}']");
        var collapseBtn = widget.Locator("[data-testid='collapse-btn']");
        await collapseBtn.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if a widget is collapsed by verifying the widget-content element is not present.
    /// When collapsed, the CollapsibleWidget does not render the content div.
    /// </summary>
    public async Task<bool> IsWidgetCollapsedAsync(string widgetTestId)
    {
        var widget = Page.Locator($"[data-testid='{widgetTestId}']");
        var content = widget.Locator("[data-testid='widget-content']");
        var contentCount = await content.CountAsync();
        return contentCount == 0;
    }

    #endregion
}
