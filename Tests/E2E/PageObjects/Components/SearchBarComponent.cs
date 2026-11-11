using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for a search bar with autocomplete functionality
/// </summary>
public class SearchBarComponent
{
    private readonly IPage _page;
    private readonly ILocator? _rootLocator;

    public SearchBarComponent(IPage page, ILocator? rootLocator = null)
    {
        _page = page;
        _rootLocator = rootLocator;
    }

    // Root element
    private ILocator Root => _rootLocator ?? _page.Locator("[data-testid='search-bar'], [role='search'], .search-bar, [class*='search-container'], form:has(input[type='search'])").First;

    // Search input
    private ILocator SearchInput => Root.Locator("[data-testid='search-input'], input[type='search'], input[role='searchbox'], input[placeholder*='Search'], input[aria-label*='Search'], .search-input");

    // Search button
    private ILocator SearchButton => Root.Locator("[data-testid='search-button'], button[type='submit'], button[aria-label*='Search'], button:has([class*='search']), button:has([class*='magnif'])");

    // Clear button
    private ILocator ClearButton => Root.Locator("[data-testid='search-clear'], button[aria-label*='Clear'], button:has([class*='clear']), button:has([class*='close']), .clear-button, button:has([class*='x-mark'])");

    // Autocomplete dropdown
    private ILocator AutocompleteDropdown => _page.Locator("[data-testid='autocomplete'], [role='listbox'], .autocomplete, .search-suggestions, [class*='suggestions'], [class*='dropdown']").First;
    private ILocator AutocompleteSuggestions => AutocompleteDropdown.Locator("[data-testid='suggestion'], [role='option'], li, .suggestion, .autocomplete-item, [class*='suggestion']");
    private ILocator HighlightedSuggestion => AutocompleteDropdown.Locator("[data-testid='highlighted'], [aria-selected='true'], .highlighted, .active, [class*='highlighted'], [class*='selected']");

    // Recent searches
    private ILocator RecentSearchesSection => _page.Locator("[data-testid='recent-searches'], .recent-searches, [class*='recent'], [class*='history']").First;
    private ILocator RecentSearchItems => RecentSearchesSection.Locator("[data-testid='recent-item'], li, .recent-item, [class*='recent-item'], button, a");
    private ILocator ClearRecentButton => RecentSearchesSection.Locator("[data-testid='clear-recent'], button:has-text('Clear'), button[aria-label*='Clear']");

    // Search filters/tags (inline search refinement)
    private ILocator SearchFilters => Root.Locator("[data-testid='search-filter'], .search-filter, [class*='filter-tag']");

    // Loading indicator
    private ILocator LoadingIndicator => Root.Locator("[data-testid='search-loading'], .loading, [class*='loading'], [class*='spinner']");

    // No results message
    private ILocator NoResultsMessage => AutocompleteDropdown.Locator("[data-testid='no-results'], .no-results, [class*='no-results'], [class*='empty']");

    /// <summary>
    /// Checks if the search bar is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Types a search query into the search input
    /// </summary>
    public async Task TypeQueryAsync(string query)
    {
        await SearchInput.First.FillAsync(query);
        await WaitForAutocompleteAsync();
    }

    /// <summary>
    /// Types a search query with a delay between keystrokes (for autocomplete testing)
    /// </summary>
    public async Task TypeQuerySlowlyAsync(string query, int delayMs = 100)
    {
        await SearchInput.First.ClickAsync();
        await SearchInput.First.PressSequentiallyAsync(query, new LocatorPressSequentiallyOptions
        {
            Delay = delayMs
        });
        await WaitForAutocompleteAsync();
    }

    /// <summary>
    /// Submits the search query
    /// </summary>
    public async Task SubmitSearchAsync()
    {
        if (await SearchButton.CountAsync() > 0)
        {
            await SearchButton.First.ClickAsync();
        }
        else
        {
            await SearchInput.First.PressAsync("Enter");
        }

        await WaitForResultsAsync();
    }

    /// <summary>
    /// Types a query and submits the search
    /// </summary>
    public async Task SearchAsync(string query)
    {
        await TypeQueryAsync(query);
        await SubmitSearchAsync();
    }

    /// <summary>
    /// Clears the search input
    /// </summary>
    public async Task ClearAsync()
    {
        if (await ClearButton.CountAsync() > 0 && await ClearButton.First.IsVisibleAsync())
        {
            await ClearButton.First.ClickAsync();
        }
        else
        {
            await SearchInput.First.ClearAsync();
        }
    }

    /// <summary>
    /// Gets the current search query
    /// </summary>
    public async Task<string?> GetQueryAsync()
    {
        return await SearchInput.First.InputValueAsync();
    }

    /// <summary>
    /// Focuses the search input
    /// </summary>
    public async Task FocusAsync()
    {
        await SearchInput.First.FocusAsync();
    }

    /// <summary>
    /// Blurs (unfocuses) the search input
    /// </summary>
    public async Task BlurAsync()
    {
        await SearchInput.First.BlurAsync();
    }

    /// <summary>
    /// Checks if the autocomplete dropdown is visible
    /// </summary>
    public async Task<bool> IsAutocompleteVisibleAsync()
    {
        return await AutocompleteDropdown.IsVisibleAsync();
    }

    /// <summary>
    /// Waits for the autocomplete dropdown to appear
    /// </summary>
    public async Task WaitForAutocompleteAsync(int timeout = 3000)
    {
        try
        {
            await AutocompleteDropdown.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = timeout
            });
        }
        catch (TimeoutException)
        {
            // Autocomplete might not appear for all queries
        }
    }

    /// <summary>
    /// Gets all autocomplete suggestions
    /// </summary>
    public async Task<List<string>> GetSuggestionsAsync()
    {
        var suggestions = new List<string>();

        if (!await IsAutocompleteVisibleAsync())
        {
            return suggestions;
        }

        var count = await AutocompleteSuggestions.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await AutocompleteSuggestions.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                suggestions.Add(text.Trim());
            }
        }

        return suggestions;
    }

    /// <summary>
    /// Gets the count of autocomplete suggestions
    /// </summary>
    public async Task<int> GetSuggestionCountAsync()
    {
        if (!await IsAutocompleteVisibleAsync())
        {
            return 0;
        }

        return await AutocompleteSuggestions.CountAsync();
    }

    /// <summary>
    /// Selects an autocomplete suggestion by index (0-based)
    /// </summary>
    public async Task SelectSuggestionByIndexAsync(int index)
    {
        await AutocompleteSuggestions.Nth(index).ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Selects an autocomplete suggestion by text
    /// </summary>
    public async Task SelectSuggestionAsync(string suggestionText)
    {
        var suggestion = AutocompleteSuggestions.Filter(new LocatorFilterOptions { HasText = suggestionText }).First;
        await suggestion.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Navigates through suggestions using arrow keys and selects the highlighted one
    /// </summary>
    public async Task NavigateAndSelectSuggestionAsync(int downPresses)
    {
        for (var i = 0; i < downPresses; i++)
        {
            await SearchInput.First.PressAsync("ArrowDown");
            await Task.Delay(100);
        }

        await SearchInput.First.PressAsync("Enter");
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Gets the currently highlighted suggestion
    /// </summary>
    public async Task<string?> GetHighlightedSuggestionAsync()
    {
        if (await HighlightedSuggestion.CountAsync() == 0)
        {
            return null;
        }

        return await HighlightedSuggestion.TextContentAsync();
    }

    /// <summary>
    /// Checks if recent searches section is visible
    /// </summary>
    public async Task<bool> HasRecentSearchesAsync()
    {
        return await RecentSearchesSection.IsVisibleAsync();
    }

    /// <summary>
    /// Gets all recent search items
    /// </summary>
    public async Task<List<string>> GetRecentSearchesAsync()
    {
        var searches = new List<string>();

        if (!await HasRecentSearchesAsync())
        {
            return searches;
        }

        var count = await RecentSearchItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await RecentSearchItems.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                searches.Add(text.Trim());
            }
        }

        return searches;
    }

    /// <summary>
    /// Clicks a recent search item
    /// </summary>
    public async Task ClickRecentSearchAsync(string searchText)
    {
        var item = RecentSearchItems.Filter(new LocatorFilterOptions { HasText = searchText }).First;
        await item.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Clicks a recent search item by index
    /// </summary>
    public async Task ClickRecentSearchByIndexAsync(int index)
    {
        await RecentSearchItems.Nth(index).ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Clears all recent searches
    /// </summary>
    public async Task ClearRecentSearchesAsync()
    {
        if (await ClearRecentButton.CountAsync() > 0)
        {
            await ClearRecentButton.ClickAsync();
            // Wait for the recent-searches section to disappear after clearing
            try
            {
                await RecentSearchesSection.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 3000
                });
            }
            catch (TimeoutException)
            {
                // Section may stay visible (e.g. populated from a different source)
            }
        }
    }

    /// <summary>
    /// Checks if the search is loading
    /// </summary>
    public async Task<bool> IsLoadingAsync()
    {
        return await LoadingIndicator.IsVisibleAsync();
    }

    /// <summary>
    /// Waits for loading to complete
    /// </summary>
    public async Task WaitForLoadingToCompleteAsync(int timeout = 5000)
    {
        try
        {
            await LoadingIndicator.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = timeout
            });
        }
        catch (TimeoutException)
        {
            // Loading indicator might not have appeared
        }
    }

    /// <summary>
    /// Checks if no results message is shown
    /// </summary>
    public async Task<bool> HasNoResultsAsync()
    {
        return await NoResultsMessage.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the no results message text
    /// </summary>
    public async Task<string?> GetNoResultsMessageAsync()
    {
        if (!await HasNoResultsAsync())
        {
            return null;
        }

        return await NoResultsMessage.TextContentAsync();
    }

    /// <summary>
    /// Closes the autocomplete dropdown
    /// </summary>
    public async Task CloseAutocompleteAsync()
    {
        if (await IsAutocompleteVisibleAsync())
        {
            await _page.Keyboard.PressAsync("Escape");
            try
            {
                await AutocompleteDropdown.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 3000
                });
            }
            catch (TimeoutException)
            {
                // Dropdown may already be gone
            }
        }
    }

    /// <summary>
    /// Gets search filters/tags if present
    /// </summary>
    public async Task<List<string>> GetSearchFiltersAsync()
    {
        var filters = new List<string>();
        var count = await SearchFilters.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await SearchFilters.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                filters.Add(text.Trim());
            }
        }

        return filters;
    }

    /// <summary>
    /// Removes a search filter by text
    /// </summary>
    public async Task RemoveSearchFilterAsync(string filterText)
    {
        var filter = SearchFilters.Filter(new LocatorFilterOptions { HasText = filterText }).First;
        var closeButton = filter.Locator("button, [role='button'], .close, .remove");

        if (await closeButton.CountAsync() > 0)
        {
            await closeButton.ClickAsync();
        }
        else
        {
            await filter.ClickAsync();
        }

        // Wait for the filter chip to be removed from the DOM
        await filter.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Detached,
            Timeout = 3000
        });
    }

    /// <summary>
    /// Gets the placeholder text of the search input
    /// </summary>
    public async Task<string?> GetPlaceholderAsync()
    {
        return await SearchInput.First.GetAttributeAsync("placeholder");
    }

    /// <summary>
    /// Checks if the search input is focused
    /// </summary>
    public async Task<bool> IsFocusedAsync()
    {
        var activeElement = _page.Locator(":focus");
        var searchInputHandle = await SearchInput.First.ElementHandleAsync();
        var activeHandle = await activeElement.ElementHandleAsync();

        if (searchInputHandle != null && activeHandle != null)
        {
            return await searchInputHandle.EvaluateAsync<bool>("(el1, el2) => el1 === el2", activeHandle);
        }

        return false;
    }

    /// <summary>
    /// Checks if the search input is disabled
    /// </summary>
    public async Task<bool> IsDisabledAsync()
    {
        return await SearchInput.First.IsDisabledAsync();
    }

    private async Task WaitForResultsAsync()
    {
        await _page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
