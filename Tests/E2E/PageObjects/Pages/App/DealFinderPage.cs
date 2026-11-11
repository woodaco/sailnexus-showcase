using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the deal finder page (/app/deals).
/// Displays deals with scoring, filters, and AI insights.
/// </summary>
public class DealFinderPage : BasePage
{
    public override string Path => "/app/deals";

    public DealFinderPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='deals-page']");

    // Controls
    private ILocator FiltersToggle => Page.Locator("[data-testid='deals-filters-toggle']");
    private ILocator FiltersPanel => Page.Locator("[data-testid='deals-filters-panel']");
    private ILocator ApplyFiltersButton => Page.Locator("[data-testid='deals-apply-filters']");
    private ILocator RefreshButton => Page.Locator("[data-testid='deals-refresh']");

    // Deals grid and cards
    private ILocator DealsGrid => Page.Locator("[data-testid='deals-grid']");
    private ILocator DealCards => Page.Locator("[data-testid='deal-card']");
    private ILocator DealScoreBadge => Page.Locator("[data-testid='deal-score-badge']");
    private ILocator DealTitle => Page.Locator("[data-testid='deal-title']");
    private ILocator DealPrice => Page.Locator("[data-testid='deal-price']");
    private ILocator ViewDetailsButtons => Page.Locator("[data-testid='deal-view-details']");
    private ILocator AddFavoriteButtons => Page.Locator("[data-testid='deal-add-favorite']");
    private ILocator AiInsight => Page.Locator("[data-testid='deal-ai-insight']");

    // Stats bar
    private ILocator StatTotal => Page.Locator("[data-testid='deals-stat-total']");
    private ILocator StatAmazing => Page.Locator("[data-testid='deals-stat-amazing']");
    private ILocator StatDrops => Page.Locator("[data-testid='deals-stat-drops']");
    private ILocator StatAvgScore => Page.Locator("[data-testid='deals-stat-avg-score']");

    // Empty state
    private ILocator EmptyState => Page.Locator("[data-testid='deals-empty-state']");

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

    public async Task<int> GetDealCardCountAsync()
    {
        return await DealCards.CountAsync();
    }

    public async Task<string?> GetFirstDealScoreAsync()
    {
        if (await DealScoreBadge.CountAsync() == 0) return null;
        return await GetTextContentAsync(DealScoreBadge.First);
    }

    public async Task ClickFiltersToggleAsync()
    {
        await FiltersToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsFiltersPanelVisibleAsync()
    {
        return await IsVisibleAsync(FiltersPanel, timeout: 30000);
    }

    public async Task ClickApplyFiltersAsync()
    {
        await ApplyFiltersButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickViewDetailsAsync(int index = 0)
    {
        await ViewDetailsButtons.Nth(index).ClickAsync();
        await WaitForPageLoadAsync();
    }

    public async Task ClickAddToFavoritesAsync(int index = 0)
    {
        await AddFavoriteButtons.Nth(index).ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickRefreshAsync()
    {
        await RefreshButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsEmptyStateVisibleAsync()
    {
        return await IsVisibleAsync(EmptyState, timeout: 5000);
    }

    public async Task<bool> IsDealsGridVisibleAsync()
    {
        return await IsVisibleAsync(DealsGrid, timeout: 10000);
    }

    public async Task<bool> IsStatsBarVisibleAsync()
    {
        return await IsVisibleAsync(StatTotal, timeout: 10000);
    }

    public async Task<bool> IsAiInsightVisibleAsync()
    {
        return await IsVisibleAsync(AiInsight.First, timeout: 5000);
    }
}
