using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the user analytics page (/app/analytics).
/// Displays analytics dashboards with KPIs, charts, and timeframe controls.
/// </summary>
public class UserAnalyticsPage : BasePage
{
    public override string Path => "/app/analytics";

    public UserAnalyticsPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='analytics-page']");

    // Controls
    private ILocator TimeframeContainer => Page.Locator("[data-testid='analytics-timeframe']");
    private ILocator RegionSelect => Page.Locator("[data-testid='analytics-region-select']");
    private ILocator AutoRefreshToggle => Page.Locator("[data-testid='analytics-auto-refresh']");
    private ILocator RefreshButton => Page.Locator("[data-testid='analytics-refresh']");

    // Content
    private ILocator KpiCards => Page.Locator("[data-testid='analytics-kpi-cards']");
    private ILocator LoadingState => Page.Locator("[data-testid='analytics-loading']");
    private ILocator TabsContainer => Page.Locator("[data-testid='analytics-tabs']");

    public async Task WaitForPageLoadedAsync()
    {
        await PageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsTimeframeVisibleAsync()
    {
        return await IsVisibleAsync(TimeframeContainer, timeout: 10000);
    }

    public async Task ClickTimeframeButtonAsync(string timeframe)
    {
        var button = TimeframeContainer.Locator($"button:has-text('{timeframe}')");
        await button.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task SelectRegionAsync(string region)
    {
        await RegionSelect.SelectOptionAsync(region);
        await WaitForSvelteAsync();
    }

    public async Task ClickAutoRefreshToggleAsync()
    {
        await AutoRefreshToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickRefreshAsync()
    {
        await RefreshButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsKpiCardsVisibleAsync()
    {
        return await IsVisibleAsync(KpiCards, timeout: 10000);
    }

    public async Task<bool> IsLoadingVisibleAsync()
    {
        return await IsVisibleAsync(LoadingState, timeout: 3000);
    }

    public async Task<bool> IsTabsVisibleAsync()
    {
        return await IsVisibleAsync(TabsContainer, timeout: 10000);
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }

    public async Task<bool> IsRefreshButtonVisibleAsync()
    {
        return await IsVisibleAsync(RefreshButton, timeout: 5000);
    }
}
