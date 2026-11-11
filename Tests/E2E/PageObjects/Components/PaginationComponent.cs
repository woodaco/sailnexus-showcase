using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for pagination controls
/// </summary>
public class PaginationComponent
{
    private readonly IPage _page;
    private readonly ILocator? _rootLocator;

    public PaginationComponent(IPage page, ILocator? rootLocator = null)
    {
        _page = page;
        _rootLocator = rootLocator;
    }

    // Root element
    private ILocator Root => _rootLocator ?? _page.Locator("[data-testid='pagination'], nav[aria-label*='pagination'], .pagination, [class*='pagination'], [role='navigation'][aria-label*='page']").First;

    // Navigation buttons
    private ILocator PreviousButton => Root.Locator("[data-testid='prev-page'], button[aria-label*='Previous'], button:has-text('Previous'), button:has-text('Prev'), a[aria-label*='Previous']");
    private ILocator NextButton => Root.Locator("[data-testid='next-page'], button[aria-label*='Next'], button:has-text('Next'), a[aria-label*='Next']");
    private ILocator FirstButton => Root.Locator("[data-testid='first-page'], button[aria-label*='First'], button:has-text('First'), a[aria-label*='First']");
    private ILocator LastButton => Root.Locator("[data-testid='last-page'], button[aria-label*='Last'], button:has-text('Last'), a[aria-label*='Last']");

    // Page numbers
    private ILocator PageNumbers => Root.Locator("[data-testid='page-number'], [aria-label*='Page'], button[class*='page'], a[class*='page'], .page-link, li > a, li > button");
    private ILocator CurrentPage => Root.Locator("[data-testid='current-page'], [aria-current='page'], button[aria-pressed='true'], .active, [class*='active'], [data-active='true']");
    private ILocator Ellipsis => Root.Locator("[data-testid='ellipsis'], span:has-text('...'), .ellipsis, [class*='ellipsis']");

    // Page size selector
    private ILocator PageSizeSelector => Root.Locator("[data-testid='page-size'], select[name*='size'], select[aria-label*='size'], .page-size-select, [class*='page-size']");

    // Go to page input
    private ILocator GoToPageInput => Root.Locator("[data-testid='goto-page'], input[aria-label*='Go to page'], input[placeholder*='Page'], input[type='number'][class*='page']");
    private ILocator GoToPageButton => Root.Locator("[data-testid='goto-button'], button:has-text('Go'), button[aria-label*='Go to page']");

    // Total count display
    private ILocator TotalCount => Root.Locator("[data-testid='total-count'], .total-count, [class*='total'], span:has-text('of')");
    private ILocator ShowingInfo => Root.Locator("[data-testid='showing-info'], .showing-info, [class*='showing'], span:has-text('Showing')");

    /// <summary>
    /// Checks if the pagination component is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Goes to the previous page
    /// </summary>
    public async Task GoToPreviousPageAsync()
    {
        await PreviousButton.First.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Goes to the next page
    /// </summary>
    public async Task GoToNextPageAsync()
    {
        await NextButton.First.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Goes to the first page
    /// </summary>
    public async Task GoToFirstPageAsync()
    {
        if (await FirstButton.CountAsync() > 0)
        {
            await FirstButton.First.ClickAsync();
        }
        else
        {
            // Click page 1 directly if no first button
            await GoToPageByNumberAsync(1);
        }
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Goes to the last page
    /// </summary>
    public async Task GoToLastPageAsync()
    {
        if (await LastButton.CountAsync() > 0)
        {
            await LastButton.First.ClickAsync();
            await WaitForResultsAsync();
        }
        else
        {
            // Try to determine last page from total pages
            var totalPages = await GetTotalPagesAsync();
            if (totalPages.HasValue)
            {
                await GoToPageByNumberAsync(totalPages.Value);
            }
        }
    }

    /// <summary>
    /// Goes to a specific page by clicking the page number
    /// </summary>
    public async Task GoToPageByNumberAsync(int pageNumber)
    {
        var pageButton = PageNumbers.Filter(new LocatorFilterOptions { HasText = pageNumber.ToString() }).First;
        await pageButton.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Goes to a specific page using the go-to-page input
    /// </summary>
    public async Task GoToPageAsync(int pageNumber)
    {
        if (await GoToPageInput.CountAsync() > 0)
        {
            await GoToPageInput.FillAsync(pageNumber.ToString());

            if (await GoToPageButton.CountAsync() > 0)
            {
                await GoToPageButton.ClickAsync();
            }
            else
            {
                await GoToPageInput.PressAsync("Enter");
            }

            await WaitForResultsAsync();
        }
        else
        {
            // Fall back to clicking the page number
            await GoToPageByNumberAsync(pageNumber);
        }
    }

    /// <summary>
    /// Gets the current page number
    /// </summary>
    public async Task<int?> GetCurrentPageAsync()
    {
        // Try to get from current page element
        if (await CurrentPage.CountAsync() > 0)
        {
            var text = await CurrentPage.TextContentAsync();
            if (!string.IsNullOrEmpty(text) && int.TryParse(text.Trim(), out var page))
            {
                return page;
            }

            // Try aria-label
            var ariaLabel = await CurrentPage.GetAttributeAsync("aria-label");
            if (!string.IsNullOrEmpty(ariaLabel))
            {
                var match = System.Text.RegularExpressions.Regex.Match(ariaLabel, @"\d+");
                if (match.Success && int.TryParse(match.Value, out var labelPage))
                {
                    return labelPage;
                }
            }
        }

        // Try to extract from showing info
        var showingText = await GetShowingInfoAsync();
        if (!string.IsNullOrEmpty(showingText))
        {
            var match = System.Text.RegularExpressions.Regex.Match(showingText, @"Page\s+(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, out var infoPage))
            {
                return infoPage;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the total number of pages
    /// </summary>
    public async Task<int?> GetTotalPagesAsync()
    {
        // Try to get from total count display
        var totalText = await TotalCount.TextContentAsync();
        if (!string.IsNullOrEmpty(totalText))
        {
            var match = System.Text.RegularExpressions.Regex.Match(totalText, @"of\s+(\d+)");
            if (match.Success && int.TryParse(match.Groups[1].Value, out var total))
            {
                return total;
            }
        }

        // Try to get from last visible page number
        var pageCount = await PageNumbers.CountAsync();
        if (pageCount > 0)
        {
            // Get the last non-ellipsis page number
            for (int i = pageCount - 1; i >= 0; i--)
            {
                var text = await PageNumbers.Nth(i).TextContentAsync();
                if (!string.IsNullOrEmpty(text) && text.Trim() != "..." && int.TryParse(text.Trim(), out var lastPage))
                {
                    return lastPage;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the total count of items
    /// </summary>
    public async Task<int?> GetTotalCountAsync()
    {
        var showingText = await GetShowingInfoAsync();
        if (!string.IsNullOrEmpty(showingText))
        {
            // Match patterns like "Showing 1-10 of 100" or "100 results"
            var match = System.Text.RegularExpressions.Regex.Match(showingText, @"of\s+(\d+)|(\d+)\s+results?|(\d+)\s+items?|(\d+)\s+total");
            if (match.Success)
            {
                for (int i = 1; i <= match.Groups.Count - 1; i++)
                {
                    if (match.Groups[i].Success && int.TryParse(match.Groups[i].Value, out var total))
                    {
                        return total;
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the showing info text (e.g., "Showing 1-10 of 100")
    /// </summary>
    public async Task<string?> GetShowingInfoAsync()
    {
        if (await ShowingInfo.CountAsync() > 0)
        {
            return await ShowingInfo.TextContentAsync();
        }

        if (await TotalCount.CountAsync() > 0)
        {
            return await TotalCount.TextContentAsync();
        }

        return null;
    }

    /// <summary>
    /// Gets the current page size
    /// </summary>
    public async Task<int?> GetPageSizeAsync()
    {
        if (await PageSizeSelector.CountAsync() == 0)
        {
            return null;
        }

        var value = await PageSizeSelector.InputValueAsync();
        if (int.TryParse(value, out var size))
        {
            return size;
        }

        return null;
    }

    /// <summary>
    /// Sets the page size
    /// </summary>
    public async Task SetPageSizeAsync(int size)
    {
        var selector = PageSizeSelector.First;

        var tagName = await selector.EvaluateAsync<string>("el => el.tagName");

        if (tagName?.ToUpperInvariant() == "SELECT")
        {
            await selector.SelectOptionAsync(size.ToString());
        }
        else
        {
            // Handle custom dropdown
            await selector.ClickAsync();
            var option = _page.Locator($"[role='option']:has-text('{size}'), [data-value='{size}']").First;
            await option.ClickAsync();
        }

        await WaitForResultsAsync();
    }

    /// <summary>
    /// Gets available page sizes from the selector
    /// </summary>
    public async Task<List<int>> GetAvailablePageSizesAsync()
    {
        var sizes = new List<int>();

        if (await PageSizeSelector.CountAsync() == 0)
        {
            return sizes;
        }

        var selector = PageSizeSelector.First;
        var tagName = await selector.EvaluateAsync<string>("el => el.tagName");

        if (tagName?.ToUpperInvariant() == "SELECT")
        {
            var options = selector.Locator("option");
            var count = await options.CountAsync();

            for (var i = 0; i < count; i++)
            {
                var value = await options.Nth(i).GetAttributeAsync("value");
                if (!string.IsNullOrEmpty(value) && int.TryParse(value, out var size))
                {
                    sizes.Add(size);
                }
            }
        }

        return sizes;
    }

    /// <summary>
    /// Gets all visible page numbers
    /// </summary>
    public async Task<List<int>> GetVisiblePageNumbersAsync()
    {
        var numbers = new List<int>();
        var count = await PageNumbers.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await PageNumbers.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text) && int.TryParse(text.Trim(), out var number))
            {
                numbers.Add(number);
            }
        }

        return numbers;
    }

    /// <summary>
    /// Checks if the previous button is enabled
    /// </summary>
    public async Task<bool> IsPreviousEnabledAsync()
    {
        if (await PreviousButton.CountAsync() == 0)
        {
            return false;
        }

        var isDisabled = await PreviousButton.First.IsDisabledAsync();
        var ariaDisabled = await PreviousButton.First.GetAttributeAsync("aria-disabled");

        return !isDisabled && ariaDisabled != "true";
    }

    /// <summary>
    /// Checks if the next button is enabled
    /// </summary>
    public async Task<bool> IsNextEnabledAsync()
    {
        if (await NextButton.CountAsync() == 0)
        {
            return false;
        }

        var isDisabled = await NextButton.First.IsDisabledAsync();
        var ariaDisabled = await NextButton.First.GetAttributeAsync("aria-disabled");

        return !isDisabled && ariaDisabled != "true";
    }

    /// <summary>
    /// Checks if on the first page
    /// </summary>
    public async Task<bool> IsFirstPageAsync()
    {
        var currentPage = await GetCurrentPageAsync();
        return currentPage == 1 || !await IsPreviousEnabledAsync();
    }

    /// <summary>
    /// Checks if on the last page
    /// </summary>
    public async Task<bool> IsLastPageAsync()
    {
        var currentPage = await GetCurrentPageAsync();
        var totalPages = await GetTotalPagesAsync();

        if (currentPage.HasValue && totalPages.HasValue)
        {
            return currentPage.Value >= totalPages.Value;
        }

        return !await IsNextEnabledAsync();
    }

    /// <summary>
    /// Checks if ellipsis is shown (indicating hidden pages)
    /// </summary>
    public async Task<bool> HasEllipsisAsync()
    {
        return await Ellipsis.CountAsync() > 0;
    }

    /// <summary>
    /// Navigates through all pages and returns the count
    /// </summary>
    public async Task<int> CountAllPagesAsync(int maxPages = 100)
    {
        int pageCount = 0;

        // Start from first page
        await GoToFirstPageAsync();
        pageCount++;

        while (await IsNextEnabledAsync() && pageCount < maxPages)
        {
            await GoToNextPageAsync();
            pageCount++;
        }

        return pageCount;
    }

    private async Task WaitForResultsAsync()
    {
        await _page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await Task.Delay(200);
    }
}
