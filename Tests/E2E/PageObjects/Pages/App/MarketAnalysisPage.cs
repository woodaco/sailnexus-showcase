using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the market analysis page (/app/market-analysis).
/// Displays market insights, trends, segments, and opportunities.
///
/// The filter dropdowns are custom Svelte Select components (not native &lt;select&gt; elements).
/// They render a div[role="combobox"] with a listbox dropdown that appears on click.
/// SelectOptionAsync (Playwright's native select helper) does NOT work with these custom
/// components. Instead, we must click the combobox to open the dropdown, then click the
/// desired button[role="option"] element inside the listbox.
/// </summary>
public class MarketAnalysisPage : BasePage
{
    public override string Path => "/app/market-analysis";

    public MarketAnalysisPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='market-analysis-page']");

    // Tabs
    private ILocator TabInsights => Page.Locator("[data-testid='market-tab-insights']");
    private ILocator TabTrends => Page.Locator("[data-testid='market-tab-trends']");
    private ILocator TabSegments => Page.Locator("[data-testid='market-tab-segments']");
    private ILocator TabOpportunities => Page.Locator("[data-testid='market-tab-opportunities']");

    // Filters - these are custom Svelte Select components with role="combobox"
    private ILocator TimeframeSelect => Page.Locator("[data-testid='market-timeframe-select']");
    private ILocator CategorySelect => Page.Locator("[data-testid='market-category-select']");
    private ILocator LocationSelect => Page.Locator("[data-testid='market-location-select']");
    private ILocator ManufacturerSelect => Page.Locator("[data-testid='market-manufacturer-select']");
    private ILocator RefreshButton => Page.Locator("[data-testid='market-refresh']");

    // Stats cards
    private ILocator StatTotalListings => Page.Locator("[data-testid='market-stat-total-listings']");
    private ILocator StatAvgPrice => Page.Locator("[data-testid='market-stat-avg-price']");
    private ILocator StatNewListings => Page.Locator("[data-testid='market-stat-new-listings']");
    private ILocator StatPriceChange => Page.Locator("[data-testid='market-stat-price-change']");

    /// <summary>
    /// Override NavigateAsync to use about:blank first.
    /// LoginViaTokenAsync navigates to "/" which redirects to /app/dashboard. If we then
    /// navigate to /app/market-analysis, SvelteKit may reuse the in-memory page state
    /// from the dashboard load. By navigating to about:blank first, we force a clean
    /// full-page load of the market analysis route, ensuring the $effect fires fresh
    /// and the Playwright route mocks intercept all API calls from the beginning.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await Page.GotoAsync("about:blank", new PageGotoOptions { Timeout = 5000 });

        await Page.GotoAsync(Url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Waits for the market analysis page to be fully loaded with data.
    /// The page uses a Svelte 5 $effect that fires asynchronously after mount to call
    /// loadAllMarketData(). We must wait not just for the container to appear, but for
    /// the stat cards to render (proving that the API mocks responded and data is hydrated).
    /// </summary>
    public async Task WaitForPageLoadedAsync()
    {
        // Wait for the page container to exist in the DOM
        await PageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });

        // Wait for any loading spinners to disappear (LoadingSpinner has data-testid="loading-spinner")
        await WaitForLoadingToCompleteAsync();

        // Wait for Svelte reactivity to settle
        await WaitForSvelteAsync();

        // Wait for at least one stat card to be visible. This ensures the $effect has fired,
        // the API mocks have responded, and the data has been rendered. Without this, the
        // WaitForLoadingToCompleteAsync might return before the $effect has even started
        // (the loading spinner appears only AFTER the $effect sets loading=true, which
        // happens asynchronously after mount).
        try
        {
            await StatTotalListings.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // If the stat card doesn't appear within 15s, the page may be in an error state
            // or the mocks didn't respond correctly. Continue and let the assertion catch it.
        }
    }

    public async Task ClickTabAsync(string tabName)
    {
        var tab = tabName.ToLowerInvariant() switch
        {
            "insights" => TabInsights,
            "trends" => TabTrends,
            "segments" => TabSegments,
            "opportunities" => TabOpportunities,
            _ => Page.Locator($"[data-testid='market-tab-{tabName.ToLowerInvariant()}']")
        };
        await tab.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsStatTotalListingsVisibleAsync()
    {
        return await IsVisibleAsync(StatTotalListings, timeout: 10000);
    }

    public async Task<string?> GetTotalListingsAsync()
    {
        return await GetTextContentAsync(StatTotalListings);
    }

    /// <summary>
    /// Selects a timeframe option in the custom Select dropdown.
    /// The Select component is a custom Svelte combobox, NOT a native &lt;select&gt;.
    /// Interaction: click the combobox div to open the dropdown, then click the
    /// button[role="option"] that matches the desired value label.
    ///
    /// The dropdown listbox is rendered as a sibling of the combobox div, both inside
    /// a parent container div. Dropdown options are button[role="option"] elements.
    /// We locate them via the parent container using the data-testid on the combobox
    /// to find the surrounding .relative container, then search for options within it.
    /// </summary>
    public async Task SelectTimeframeAsync(string optionLabel)
    {
        await SelectCustomDropdownOptionAsync(TimeframeSelect, optionLabel);
    }

    public async Task SelectCategoryAsync(string optionLabel)
    {
        await SelectCustomDropdownOptionAsync(CategorySelect, optionLabel);
    }

    public async Task SelectLocationAsync(string optionLabel)
    {
        await SelectCustomDropdownOptionAsync(LocationSelect, optionLabel);
    }

    public async Task SelectManufacturerAsync(string optionLabel)
    {
        await SelectCustomDropdownOptionAsync(ManufacturerSelect, optionLabel);
    }

    /// <summary>
    /// Selects an option from a custom Svelte Select component.
    /// Steps:
    /// 1. Click the combobox div to open the dropdown
    /// 2. Wait for the dropdown listbox to appear
    /// 3. Click the option button matching the desired label
    /// 4. Wait for Svelte reactivity to settle
    /// </summary>
    private async Task SelectCustomDropdownOptionAsync(ILocator combobox, string optionLabel)
    {
        // Click the combobox to open the dropdown
        await combobox.ClickAsync();
        await WaitForSvelteAsync();

        // The dropdown listbox appears as a sibling of the combobox, inside the same
        // parent .relative container. Find options via the page-level role locator.
        // button[role="option"] elements appear when the dropdown is open.
        var option = Page.Locator($"button[role='option']:has-text('{optionLabel}')");
        await option.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await option.First.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickRefreshAsync()
    {
        await RefreshButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }

    public async Task<bool> IsTabVisibleAsync(string tabName)
    {
        var tab = Page.Locator($"[data-testid='market-tab-{tabName.ToLowerInvariant()}']");
        return await IsVisibleAsync(tab, timeout: 5000);
    }
}
