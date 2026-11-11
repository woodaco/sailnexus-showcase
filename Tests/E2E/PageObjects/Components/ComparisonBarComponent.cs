using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for the sticky comparison bar
/// </summary>
public class ComparisonBarComponent
{
    private readonly IPage _page;

    public ComparisonBarComponent(IPage page)
    {
        _page = page;
    }

    // Root element - uses data-testid for reliable selection
    private ILocator Root => _page.Locator("[data-testid='comparison-bar']");

    // Elements - based on actual frontend data-testid attributes
    private ILocator CompareItems => Root.Locator("[data-testid='comparison-item']");
    private ILocator CompareButton => Root.Locator("[data-testid='comparison-compare-btn']");
    private ILocator ClearAllButton => Root.Locator("[data-testid='comparison-clear-all']");
    private ILocator ItemCount => Root.Locator("[data-testid='comparison-count']");

    /// <summary>
    /// Checks if the comparison bar is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the number of items in comparison
    /// </summary>
    public async Task<int> GetItemCountAsync()
    {
        return await CompareItems.CountAsync();
    }

    /// <summary>
    /// Gets the comparison count text displayed
    /// </summary>
    public async Task<string?> GetCountTextAsync()
    {
        if (await ItemCount.CountAsync() > 0)
        {
            return await ItemCount.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets titles of boats in comparison
    /// </summary>
    public async Task<List<string>> GetComparedBoatTitlesAsync()
    {
        var titles = new List<string>();
        var count = await CompareItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var titleElement = CompareItems.Nth(i).Locator("span.font-medium");
            if (await titleElement.CountAsync() > 0)
            {
                var title = await titleElement.TextContentAsync();
                if (!string.IsNullOrEmpty(title))
                {
                    titles.Add(title.Trim());
                }
            }
        }

        return titles;
    }

    /// <summary>
    /// Removes a boat from comparison by index
    /// </summary>
    public async Task RemoveItemAsync(int index)
    {
        var removeButton = CompareItems.Nth(index).Locator("[data-testid='comparison-item-remove']");
        await removeButton.ClickAsync();
        await WaitForUpdateAsync();
    }

    /// <summary>
    /// Removes a boat from comparison by title
    /// </summary>
    public async Task RemoveItemByTitleAsync(string title)
    {
        var item = CompareItems.Filter(new LocatorFilterOptions { HasText = title });
        var removeButton = item.Locator("[data-testid='comparison-item-remove']");
        await removeButton.ClickAsync();
        await WaitForUpdateAsync();
    }

    /// <summary>
    /// Clicks the Compare Now button
    /// </summary>
    public async Task ClickCompareAsync()
    {
        await CompareButton.ClickAsync(new LocatorClickOptions
        {
            // Prevent Playwright from auto-waiting for a navigation Load event
            // after clicking an anchor tag. SvelteKit uses history.pushState
            // which never fires load events.
            NoWaitAfter = true
        });

        // Use polling instead of WaitForURLAsync because SvelteKit navigates via
        // history.pushState()/goto() which never fires the browser "Load" event.
        var deadline = DateTime.UtcNow.AddMilliseconds(15000);
        while (DateTime.UtcNow < deadline)
        {
            if (_page.Url.Contains("/comparison"))
            {
                await Task.Delay(150);
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException(
            $"Timeout 15000ms exceeded waiting for URL to contain '/comparison'. Current URL: {_page.Url}");
    }

    /// <summary>
    /// Checks if Compare button is enabled
    /// </summary>
    public async Task<bool> IsCompareEnabledAsync()
    {
        return await CompareButton.IsEnabledAsync();
    }

    /// <summary>
    /// Clears all items from comparison
    /// </summary>
    public async Task ClearAllAsync()
    {
        await ClearAllButton.ClickAsync();
        await WaitForUpdateAsync();
    }

    /// <summary>
    /// Waits for the bar to appear (after adding first item)
    /// </summary>
    public async Task WaitForVisibleAsync(int timeout = 10000)
    {
        await Root.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });
    }

    /// <summary>
    /// Waits for the bar to disappear (after clearing all items)
    /// </summary>
    public async Task WaitForHiddenAsync(int timeout = 5000)
    {
        await Root.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = timeout
        });
    }

    /// <summary>
    /// Gets the thumbnail image URLs of compared boats
    /// </summary>
    public async Task<List<string?>> GetComparedBoatImagesAsync()
    {
        var images = new List<string?>();
        var count = await CompareItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var img = CompareItems.Nth(i).Locator("img");
            if (await img.CountAsync() > 0)
            {
                images.Add(await img.GetAttributeAsync("src"));
            }
            else
            {
                images.Add(null);
            }
        }

        return images;
    }

    /// <summary>
    /// Checks if the comparison bar has minimum items for comparison
    /// </summary>
    public async Task<bool> HasMinimumItemsAsync()
    {
        return await GetItemCountAsync() >= 2;
    }

    /// <summary>
    /// Checks if comparison bar is at maximum capacity (3 boats max in the frontend)
    /// </summary>
    public async Task<bool> IsAtMaxCapacityAsync(int maxItems = 3)
    {
        return await GetItemCountAsync() >= maxItems;
    }

    private async Task WaitForUpdateAsync()
    {
        // Wait for the DOM to reflect the update rather than sleeping a fixed interval
        await _page.WaitForFunctionAsync("() => document.readyState === 'complete'");
    }
}
