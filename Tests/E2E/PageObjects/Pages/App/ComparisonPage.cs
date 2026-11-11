using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the boat comparison page.
/// Allows users to compare multiple boats side-by-side with their specifications.
/// </summary>
public class ComparisonPage : BasePage
{
    public override string Path => "/app/comparison";

    public ComparisonPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Main comparison elements - based on actual frontend structure
    private ILocator ComparisonTable => Page.Locator("[data-testid='comparison-table']");
    private ILocator BoatColumns => Page.Locator("[data-testid='comparison-boat']");
    private ILocator SpecRows => Page.Locator("[data-testid='comparison-spec-row']");
    private ILocator EmptyState => Page.Locator("[data-testid='comparison-empty-state']");

    // Action buttons - based on actual frontend
    private ILocator ClearAllButton => Page.Locator("[data-testid='clear-all-btn']");
    private ILocator ExportButton => Page.Locator("button:has-text('Export')");
    private ILocator AddBoatButton => Page.Locator("[data-testid='add-comparison-btn'], a[href='/app/boat-listings']");
    private ILocator PrintButton => Page.Locator("button:has-text('Print')");
    private ILocator ShareButton => Page.Locator("button:has-text('Share')");

    // Header elements
    private ILocator PageTitle => Page.Locator("[data-testid='page-title'], h1, .page-title");
    private ILocator BoatCount => Page.Locator("[data-testid='boat-count'], .boat-count, [class*='count']");

    // Specification category toggles
    private ILocator CategoryHeaders => Page.Locator("[data-testid='category-header'], .category-header, [class*='category-toggle'], th.category");

    /// <summary>
    /// Gets the number of boats being compared
    /// </summary>
    public async Task<int> GetBoatCountAsync()
    {
        return await BoatColumns.CountAsync();
    }

    /// <summary>
    /// Gets the number of specification rows
    /// </summary>
    public async Task<int> GetSpecRowCountAsync()
    {
        return await SpecRows.CountAsync();
    }

    /// <summary>
    /// Checks if the comparison table is visible
    /// </summary>
    public async Task<bool> IsComparisonTableVisibleAsync()
    {
        return await IsVisibleAsync(ComparisonTable);
    }

    /// <summary>
    /// Checks if the empty state is displayed
    /// </summary>
    public async Task<bool> IsEmptyStateVisibleAsync()
    {
        return await IsVisibleAsync(EmptyState, timeout: 2000);
    }

    /// <summary>
    /// Gets all boat titles/names in the comparison
    /// </summary>
    public async Task<List<string>> GetBoatTitlesAsync()
    {
        var titles = new List<string>();
        var count = await BoatColumns.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var titleLocator = BoatColumns.Nth(i).Locator("[data-testid='boat-title'], .boat-title, h3, h4, .title");
            if (await titleLocator.CountAsync() > 0)
            {
                var title = await titleLocator.TextContentAsync();
                if (!string.IsNullOrEmpty(title))
                {
                    titles.Add(title.Trim());
                }
            }
        }

        return titles;
    }

    /// <summary>
    /// Gets a boat column by index
    /// </summary>
    public BoatComparisonColumn GetBoatColumn(int index)
    {
        return new BoatComparisonColumn(BoatColumns.Nth(index), Page);
    }

    /// <summary>
    /// Finds a boat column by title
    /// </summary>
    public async Task<BoatComparisonColumn?> FindBoatColumnByTitleAsync(string title)
    {
        var count = await BoatColumns.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var column = GetBoatColumn(i);
            var columnTitle = await column.GetTitleAsync();
            if (columnTitle?.Contains(title, StringComparison.OrdinalIgnoreCase) == true)
            {
                return column;
            }
        }

        return null;
    }

    /// <summary>
    /// Removes a boat from comparison by index
    /// </summary>
    public async Task RemoveBoatAsync(int index)
    {
        var column = GetBoatColumn(index);
        await column.RemoveAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Removes a boat from comparison by title
    /// </summary>
    public async Task RemoveBoatByTitleAsync(string title)
    {
        var column = await FindBoatColumnByTitleAsync(title);
        if (column != null)
        {
            await column.RemoveAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clears all boats from comparison
    /// </summary>
    public async Task ClearAllAsync()
    {
        await ClearAllButton.ClickAsync();

        // Handle confirmation dialog if present
        var confirmButton = Page.Locator("[data-testid='confirm-clear'], button:has-text('Confirm'), button:has-text('Yes')");
        if (await IsVisibleAsync(confirmButton, timeout: 2000))
        {
            await confirmButton.ClickAsync();
        }

        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Exports the comparison (triggers download or opens export options)
    /// </summary>
    public async Task ExportComparisonAsync()
    {
        await ExportButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Exports as specific format if format selector is available
    /// </summary>
    public async Task ExportAsAsync(string format)
    {
        await ExportButton.ClickAsync();

        var formatOption = Page.Locator($"[data-testid='export-{format.ToLower()}'], button:has-text('{format}'), [role='menuitem']:has-text('{format}')");
        await formatOption.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the Add Boat button to navigate to boat selection
    /// </summary>
    public async Task ClickAddBoatAsync()
    {
        await AddBoatButton.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Prints the comparison
    /// </summary>
    public async Task PrintComparisonAsync()
    {
        if (await IsVisibleAsync(PrintButton, timeout: 2000))
        {
            await PrintButton.ClickAsync();
        }
    }

    /// <summary>
    /// Shares the comparison
    /// </summary>
    public async Task ShareComparisonAsync()
    {
        if (await IsVisibleAsync(ShareButton, timeout: 2000))
        {
            await ShareButton.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets a specification value for a specific boat
    /// </summary>
    public async Task<string?> GetSpecValueAsync(string specName, int boatIndex)
    {
        var specRow = SpecRows.Filter(new LocatorFilterOptions
        {
            Has = Page.Locator($"th:has-text('{specName}'), td.spec-name:has-text('{specName}'), [data-spec='{specName}']")
        });

        if (await specRow.CountAsync() > 0)
        {
            var cells = specRow.Locator("td[data-boat-id], td.value, td:not(.spec-name)");
            if (await cells.CountAsync() > boatIndex)
            {
                return await cells.Nth(boatIndex).TextContentAsync();
            }
        }

        return null;
    }

    /// <summary>
    /// Gets all specification values for a boat by index
    /// </summary>
    public async Task<Dictionary<string, string?>> GetAllSpecsForBoatAsync(int boatIndex)
    {
        var specs = new Dictionary<string, string?>();
        var rowCount = await SpecRows.CountAsync();

        for (var i = 0; i < rowCount; i++)
        {
            var row = SpecRows.Nth(i);
            var specNameLocator = row.Locator("th, td.spec-name, td:first-child");
            var specName = await specNameLocator.TextContentAsync();

            if (!string.IsNullOrEmpty(specName))
            {
                var cells = row.Locator("td[data-boat-id], td.value, td:not(.spec-name):not(:first-child)");
                if (await cells.CountAsync() > boatIndex)
                {
                    var value = await cells.Nth(boatIndex).TextContentAsync();
                    specs[specName.Trim()] = value?.Trim();
                }
            }
        }

        return specs;
    }

    /// <summary>
    /// Toggles a specification category (expands/collapses)
    /// </summary>
    public async Task ToggleCategoryAsync(string categoryName)
    {
        var categoryHeader = CategoryHeaders.Filter(new LocatorFilterOptions { HasText = categoryName });
        if (await categoryHeader.CountAsync() > 0)
        {
            await categoryHeader.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets all category names
    /// </summary>
    public async Task<List<string>> GetCategoryNamesAsync()
    {
        var names = new List<string>();
        var count = await CategoryHeaders.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var name = await CategoryHeaders.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(name))
            {
                names.Add(name.Trim());
            }
        }

        return names;
    }

    /// <summary>
    /// Checks if the clear all button is enabled
    /// </summary>
    public async Task<bool> CanClearAllAsync()
    {
        return await ClearAllButton.IsEnabledAsync();
    }

    /// <summary>
    /// Checks if the export button is enabled
    /// </summary>
    public async Task<bool> CanExportAsync()
    {
        return await ExportButton.IsEnabledAsync();
    }

    /// <summary>
    /// Gets the page title text
    /// </summary>
    public async Task<string?> GetPageTitleAsync()
    {
        return await GetTextContentAsync(PageTitle);
    }

    /// <summary>
    /// Navigates to boat details from comparison
    /// </summary>
    public async Task ViewBoatDetailsAsync(int index)
    {
        var column = GetBoatColumn(index);
        await column.ClickTitleAsync();
        await WaitForPageLoadAsync();
        // Wait for navigation to boat detail page
        // Use polling instead of WaitForURLAsync for SvelteKit client-side navigation.
        await WaitForSvelteNavigationAsync(10000, "/boat-listings/");
    }

    /// <summary>
    /// Waits for the comparison table to load
    /// </summary>
    public async Task WaitForComparisonLoadAsync()
    {
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();

        // Wait for either table or empty state
        await Page.WaitForSelectorAsync(
            "[data-testid='comparison-table'], .comparison-table, [data-testid='comparison-empty-state'], .empty-state",
            new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 15000 }
        );
    }
}

/// <summary>
/// Represents a single boat column in the comparison table
/// </summary>
public class BoatComparisonColumn
{
    private readonly ILocator _root;
    private readonly IPage _page;

    public BoatComparisonColumn(ILocator root, IPage page)
    {
        _root = root;
        _page = page;
    }

    // Element locators - based on actual frontend
    private ILocator Title => _root.Locator("[data-testid='boat-title'], h3");
    private ILocator Image => _root.Locator("img");
    private ILocator Price => _root.Locator("[data-testid='boat-price']");
    private ILocator RemoveButton => _root.Locator("[data-testid='remove-comparison-btn']");
    private ILocator ViewDetailsLink => _root.Locator("[data-testid='view-details'], a[href*='/boat-listings/']");
    private ILocator FavoriteButton => _root.Locator("[data-testid='favorite-button']");

    /// <summary>
    /// Gets the boat title
    /// </summary>
    public async Task<string?> GetTitleAsync()
    {
        return await Title.TextContentAsync();
    }

    /// <summary>
    /// Gets the boat price
    /// </summary>
    public async Task<string?> GetPriceAsync()
    {
        return await Price.TextContentAsync();
    }

    /// <summary>
    /// Gets the boat image source
    /// </summary>
    public async Task<string?> GetImageSourceAsync()
    {
        return await Image.GetAttributeAsync("src");
    }

    /// <summary>
    /// Removes this boat from comparison
    /// </summary>
    public async Task RemoveAsync()
    {
        await RemoveButton.ClickAsync();
    }

    /// <summary>
    /// Clicks the title/view-details link to navigate to boat details.
    /// Uses NoWaitAfter because SvelteKit handles navigation via history.pushState()
    /// which does not fire the browser Load event that Playwright waits for by default.
    /// </summary>
    public async Task ClickTitleAsync()
    {
        if (await ViewDetailsLink.CountAsync() > 0)
        {
            await ViewDetailsLink.ClickAsync(new LocatorClickOptions { NoWaitAfter = true });
        }
        else
        {
            await Title.ClickAsync(new LocatorClickOptions { NoWaitAfter = true });
        }
    }

    /// <summary>
    /// Toggles favorite status
    /// </summary>
    public async Task ToggleFavoriteAsync()
    {
        if (await FavoriteButton.CountAsync() > 0)
        {
            await FavoriteButton.ClickAsync();
        }
    }

    /// <summary>
    /// Checks if the boat is favorited
    /// </summary>
    public async Task<bool> IsFavoritedAsync()
    {
        if (await FavoriteButton.CountAsync() == 0) return false;

        var ariaPressed = await FavoriteButton.GetAttributeAsync("aria-pressed");
        var dataActive = await FavoriteButton.GetAttributeAsync("data-active");
        var className = await FavoriteButton.GetAttributeAsync("class") ?? "";

        return ariaPressed == "true" ||
               dataActive == "true" ||
               className.Contains("active") ||
               className.Contains("favorited");
    }

    /// <summary>
    /// Gets the boat ID if available
    /// </summary>
    public async Task<int?> GetBoatIdAsync()
    {
        var dataId = await _root.GetAttributeAsync("data-boat-id");
        if (!string.IsNullOrEmpty(dataId) && int.TryParse(dataId, out var id))
        {
            return id;
        }

        return null;
    }
}
