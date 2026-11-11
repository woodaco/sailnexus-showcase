using Microsoft.Playwright;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Base;
using SailNexus.Tests.E2E.PageObjects.Components;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the boat listings/search page at /app/boat-listings.
/// This page displays BoatCard components with comparison and favorites functionality.
/// </summary>
public class BoatListingsPage : BasePage
{
    public override string Path => "/app/boat-listings";

    public BoatListingsPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
        FilterPanel = new FilterPanelComponent(page);
        ComparisonBar = new ComparisonBarComponent(page);
    }

    // Component references
    public FilterPanelComponent FilterPanel { get; }
    public ComparisonBarComponent ComparisonBar { get; }

    /// <summary>
    /// Navigates to the boat listings page and waits for initial search results to load.
    /// The page automatically performs a search on mount.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await base.NavigateAsync();
        await WaitForSearchResultsAsync();
    }

    /// <summary>
    /// Forces a full page reload and waits for search results.
    /// Use this after seeding additional test data to ensure the page
    /// picks up the new data from the API.
    /// </summary>
    public async Task ReloadAndWaitForResultsAsync()
    {
        // Navigate to the page with a fresh URL to reset any cached frontend state.
        // A simple page.reload() may reuse cached Svelte store data from the previous
        // load, causing stale results. A full navigation ensures onMount fires fresh.
        await Page.GotoAsync($"{BaseUrl}{Path}", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });

        await WaitForSearchResultsAsync();

        // After search completes, give extra time for Svelte to process the response
        // and conditionally render pagination ({#if totalPages > 1}).
        await WaitForSvelteAsync();
    }

    // Element locators - matched to actual frontend in app/boat-listings/+page.svelte
    // Search input has data-testid="search-input"
    private ILocator SearchInput => Page.Locator("[data-testid='search-input']");

    // Boat cards use BoatCard.svelte with data-testid="boat-card"
    private ILocator BoatCards => Page.Locator("[data-testid='boat-card']");
    private ILocator LoadingIndicator => Page.Locator("[data-testid='loading']");

    // No-results section has data-testid="no-results" on the empty state container with "No Boats Found"
    private ILocator NoResultsMessage => Page.Locator("[data-testid='no-results']");

    // Results count has data-testid="results-count" and shows "{count} Listings Found"
    private ILocator ResultsCount => Page.Locator("[data-testid='results-count']");

    // Sort dropdown uses Select.Root with data-testid="sort-dropdown" on the trigger
    private ILocator SortDropdown => Page.Locator("[data-testid='sort-dropdown']");

    // View mode buttons with data-testid attributes
    private ILocator GridViewButton => Page.Locator("[data-testid='grid-view']");
    private ILocator ListViewButton => Page.Locator("[data-testid='list-view']");
    private ILocator MapViewButton => Page.Locator("[data-testid='map-view']");

    // Pagination uses <nav data-testid="pagination"> with Previous/Next buttons
    private ILocator PaginationContainer => Page.Locator("[data-testid='pagination']");
    private ILocator NextPageButton => Page.Locator("[data-testid='next-page']");
    private ILocator PreviousPageButton => Page.Locator("[data-testid='prev-page']");

    // Search button next to the input
    private ILocator SearchButton => Page.Locator("[data-testid='search-button']");

    /// <summary>
    /// Searches for boats using the search input and clicking the Search button
    /// </summary>
    public async Task SearchAsync(string query)
    {
        await SearchInput.FillAsync(query);
        await SearchButton.ClickAsync();
        await WaitForSearchResultsAsync();

        // Wait for the URL to be updated with the search query (debounced at 300ms).
        // This ensures that a subsequent page refresh will preserve the search state.
        // Uses WaitForSvelteNavigationAsync which polls Page.Url without a browser
        // WaitForURL call — safe for SvelteKit history.pushState navigation.
        if (!string.IsNullOrEmpty(query))
        {
            try
            {
                var escapedQuery = Uri.EscapeDataString(query);
                await WaitForSvelteNavigationAsync(3000, "q=", escapedQuery);
            }
            catch (TimeoutException)
            {
                // URL update may not happen if query is empty or URL params are disabled
            }
        }
    }

    /// <summary>
    /// Searches by pressing Enter in the search input
    /// </summary>
    public async Task SearchByEnterAsync(string query)
    {
        await SearchInput.FillAsync(query);
        await SearchInput.PressAsync("Enter");
        await WaitForSearchResultsAsync();
    }

    /// <summary>
    /// Waits for search results to load. Handles the race condition where the page
    /// briefly shows an empty state before the initial search request fires.
    /// </summary>
    public async Task WaitForSearchResultsAsync()
    {
        // Each Phase wrapped with WaitHelper.RunWithHardTimeoutAsync —
        // Playwright .NET's Timeout option is unreliable on Firefox
        // under E2E load (calls have wedged 10+ minutes despite 30s
        // Timeout). The wall-clock cap GUARANTEES control returns even
        // if Playwright never fires the timeout exception itself. Per-
        // step assertions following this call catch real UI breakage.

        // Phase 1: 20s — wait for the search to START (loading or first boat-card visible).
        await WaitHelper.RunWithHardTimeoutAsync(
            () => Page.WaitForSelectorAsync(
                "[data-testid='loading'], [data-testid='boat-card']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 20000
                }),
            22000,
            "WaitForSearchResults phase1");

        // Phase 2: 30s — wait for loading to FINISH if it's showing.
        await WaitHelper.RunWithHardTimeoutAsync(
            () => Page.WaitForSelectorAsync(
                "[data-testid='loading']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 30000
                }),
            32000,
            "WaitForSearchResults phase2");

        await WaitForSvelteAsync();

        // Phase 3: 15s — wait for final state (results or no-results).
        await WaitHelper.RunWithHardTimeoutAsync(
            () => Page.WaitForSelectorAsync(
                "[data-testid='boat-card'], [data-testid='no-results']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                }),
            17000,
            "WaitForSearchResults phase3");
    }

    /// <summary>
    /// Gets the count of boat cards displayed
    /// </summary>
    public async Task<int> GetBoatCountAsync()
    {
        return await BoatCards.CountAsync();
    }

    /// <summary>
    /// Checks if there are any results
    /// </summary>
    public async Task<bool> HasResultsAsync()
    {
        return await GetBoatCountAsync() > 0;
    }

    /// <summary>
    /// Gets the displayed results count text
    /// </summary>
    public async Task<string?> GetResultsCountTextAsync()
    {
        if (await IsVisibleAsync(ResultsCount, timeout: 5000))
        {
            return await ResultsCount.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets a specific boat card by index
    /// </summary>
    public BoatCardComponent GetBoatCard(int index)
    {
        return new BoatCardComponent(BoatCards.Nth(index));
    }

    /// <summary>
    /// Gets all boat cards
    /// </summary>
    public async Task<List<BoatCardComponent>> GetAllBoatCardsAsync()
    {
        var count = await GetBoatCountAsync();
        var cards = new List<BoatCardComponent>();

        for (var i = 0; i < count; i++)
        {
            cards.Add(new BoatCardComponent(BoatCards.Nth(i)));
        }

        return cards;
    }

    /// <summary>
    /// Finds a boat card by title/name
    /// </summary>
    public async Task<BoatCardComponent?> FindBoatByTitleAsync(string title)
    {
        var cards = await GetAllBoatCardsAsync();
        foreach (var card in cards)
        {
            var cardTitle = await card.GetTitleAsync();
            if (cardTitle?.Contains(title, StringComparison.OrdinalIgnoreCase) == true)
            {
                return card;
            }
        }
        return null;
    }

    /// <summary>
    /// Changes the sort order using the sort dropdown.
    /// The frontend sort dropdown now has direction-aware options that match test step names:
    /// "Price: Low to High" -> price-asc, "Price: High to Low" -> price-desc,
    /// "Year: Newest First" -> year-desc, "Year: Oldest First" -> year-asc,
    /// "Length: Longest First" -> length-desc, "Length: Shortest First" -> length-asc,
    /// "Recently Updated" -> updated-desc, "Newest Listed" -> newest-desc,
    /// "Deal Score" -> dealScore-desc, "BlueWater Rating" -> rating-desc,
    /// "Price per Foot" -> pricePerFoot-asc
    /// </summary>
    public async Task SortByAsync(string sortOption)
    {
        // The dropdown options now directly match the sort step names.
        // No mapping needed - the sort option text IS the dropdown label.
        var targetOption = sortOption;

        // The custom Select.svelte component renders a combobox div (data-testid="sort-dropdown")
        // that opens a dropdown on click/keyboard. The dropdown contains a listbox with option buttons.
        //
        // Strategy overview:
        //   Attempt 0-1: DispatchEvent("click") — programmatic DOM click (bypasses overlay/position issues)
        //   Attempt 2-3: Playwright ClickAsync — real mouse click
        //   Attempt 4-5: Focus + keyboard (Space then ArrowDown)
        //   Attempt 6: Force click as last resort
        //
        // Each attempt closes any previously-opened dropdown before trying, and waits for
        // the listbox to become visible before looking for the target option.

        // Determine the effective locator for the sort dropdown.
        // Primary: data-testid="sort-dropdown" (set via {...restProps} spread in Select.svelte).
        // Fallback: [role='combobox'] (always rendered by Select.svelte on the trigger div).
        // This fallback handles the case where Svelte 5's $props() destructuring or
        // restProps spread doesn't correctly pass through the data-testid attribute.
        var dropdownLocator = SortDropdown;
        if (await SortDropdown.CountAsync() == 0)
        {
            // data-testid not found — use the role-based locator
            dropdownLocator = Page.Locator("[role='combobox']");
            // Wait briefly for the element to appear
            try
            {
                await dropdownLocator.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Attached,
                    Timeout = 5000
                });
            }
            catch (TimeoutException)
            {
                throw new TimeoutException(
                    $"Sort dropdown combobox not found in DOM. " +
                    $"Neither [data-testid='sort-dropdown'] nor [role='combobox'] matched any element.");
            }
        }

        var selected = false;
        for (var attempt = 0; attempt < 7 && !selected; attempt++)
        {
            // Ensure any previous dropdown is closed before re-trying
            if (attempt > 0)
            {
                await Page.Keyboard.PressAsync("Escape");
                await WaitForSvelteAsync();
            }

            // Scroll the sort dropdown into view so it's clickable
            try
            {
                await dropdownLocator.ScrollIntoViewIfNeededAsync();
            }
            catch
            {
                continue;
            }

            // Check if dropdown is already open (from a previous partial attempt)
            var alreadyOpen = false;
            try
            {
                var expandedAttr = await dropdownLocator.GetAttributeAsync("aria-expanded");
                alreadyOpen = expandedAttr == "true";
            }
            catch
            {
                // Element may be detached; ignore
            }

            if (!alreadyOpen)
            {
                // Open the dropdown using the strategy for this attempt
                if (attempt < 2)
                {
                    // Strategy A: DispatchEvent("click") — triggers the onclick handler directly
                    // on the DOM element. This bypasses Playwright's actionability checks
                    // (visibility, enabled, stable position) which can be overly strict for
                    // custom dropdowns. The Svelte onclick={toggleDropdown} handler fires.
                    try
                    {
                        await dropdownLocator.DispatchEventAsync("click");
                    }
                    catch
                    {
                        continue;
                    }
                }
                else if (attempt < 4)
                {
                    // Strategy B: Playwright ClickAsync with real mouse
                    try
                    {
                        await dropdownLocator.ClickAsync(new LocatorClickOptions { Timeout = 3000 });
                    }
                    catch
                    {
                        continue;
                    }
                }
                else if (attempt < 6)
                {
                    // Strategy C: Focus + keyboard to open
                    try
                    {
                        await dropdownLocator.FocusAsync();
                        await Task.Delay(100); // brief focus-settle before keypress
                        // Alternate between Space (attempt 4) and ArrowDown (attempt 5)
                        await Page.Keyboard.PressAsync(attempt == 4 ? "Space" : "ArrowDown");
                    }
                    catch
                    {
                        continue;
                    }
                }
                else
                {
                    // Strategy D: Force click as last resort
                    try
                    {
                        await dropdownLocator.ClickAsync(new LocatorClickOptions { Timeout = 3000 });
                    }
                    catch
                    {
                        continue;
                    }
                }
            }

            // Wait for the dropdown listbox to appear.
            // The Select.svelte component renders [role='listbox'] inside the dropdown.
            // Also look for the data-testid variant for precise targeting.
            var listboxSelector = "[data-testid='sort-dropdown-listbox']";
            var listboxFallbackSelector = "[role='listbox']";
            var listboxVisible = false;

            try
            {
                await Page.WaitForSelectorAsync(
                    $"{listboxSelector}, {listboxFallbackSelector}",
                    new PageWaitForSelectorOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 3000
                    });

                // Wait for at least one option to be rendered inside the listbox.
                // This replaces a fixed 350ms sleep and handles the fly transition
                // (200ms in Select.svelte) via Playwright's auto-retry.
                await Page.WaitForSelectorAsync(
                    $"{listboxSelector} [role='option'], {listboxFallbackSelector} [role='option']",
                    new PageWaitForSelectorOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 2000
                    });
                listboxVisible = true;
            }
            catch (TimeoutException)
            {
                // Dropdown didn't open — retry with next strategy
                continue;
            }

            if (!listboxVisible) continue;

            // Determine the correct listbox locator: prefer specific data-testid, fall back to role
            var listbox = Page.Locator(listboxSelector);
            if (await listbox.CountAsync() == 0)
            {
                listbox = Page.Locator(listboxFallbackSelector);
            }

            // Find all options within the targeted listbox
            var allOptions = listbox.Locator("[role='option']");
            var totalOptions = await allOptions.CountAsync();

            if (totalOptions == 0)
            {
                continue;
            }

            // Find the matching option by iterating and comparing text content.
            for (var optIdx = 0; optIdx < totalOptions; optIdx++)
            {
                var optText = (await allOptions.Nth(optIdx).TextContentAsync() ?? "").Trim();
                if (optText.Equals(targetOption, StringComparison.OrdinalIgnoreCase) ||
                    optText.Contains(targetOption, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        // Use DispatchEvent first (consistent with how we opened the dropdown)
                        await allOptions.Nth(optIdx).DispatchEventAsync("click");
                        selected = true;
                    }
                    catch
                    {
                        // Fall back to Playwright click
                        try
                        {
                            await allOptions.Nth(optIdx).ClickAsync(new LocatorClickOptions { Timeout = 3000 });
                            selected = true;
                        }
                        catch
                        {
                            // Will retry on next iteration
                        }
                    }
                    break;
                }
            }
        }

        if (!selected)
        {
            // Build diagnostic info
            var diagInfo = "";
            try
            {
                var comboboxExists = await dropdownLocator.CountAsync() > 0;
                var comboboxVisible = comboboxExists && await dropdownLocator.IsVisibleAsync();
                var expandedAttr = comboboxExists ? await dropdownLocator.GetAttributeAsync("aria-expanded") : "N/A";
                diagInfo = $" [Diagnostics: combobox exists={comboboxExists}, visible={comboboxVisible}, aria-expanded={expandedAttr}]";
            }
            catch { /* ignore diagnostic errors */ }

            throw new TimeoutException(
                $"Failed to select sort option '{sortOption}' after 7 attempts. " +
                $"The dropdown may not have opened or the option was not found.{diagInfo}");
        }

        // If we accidentally navigated away from the listings page (e.g., a stray click
        // hit a boat card), navigate back before waiting for search results.
        if (!Page.Url.Contains("/boat-listings") || Page.Url.Contains("/boat-listings/"))
        {
            await Page.GotoAsync($"{BaseUrl}{Path}", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 15000
            });
        }

        await WaitForSearchResultsAsync();
    }

    /// <summary>
    /// Switches to grid view
    /// </summary>
    public async Task SwitchToGridViewAsync()
    {
        await GridViewButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Switches to list view
    /// </summary>
    public async Task SwitchToListViewAsync()
    {
        await ListViewButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Switches to map view
    /// </summary>
    public async Task SwitchToMapViewAsync()
    {
        if (await IsVisibleAsync(MapViewButton, timeout: 2000))
        {
            await MapViewButton.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Goes to the next page of results.
    /// Waits for the next-page button to be visible and enabled before clicking,
    /// because pagination is conditionally rendered and may take time to appear
    /// after data seeding or page reload.
    /// </summary>
    public async Task GoToNextPageAsync()
    {
        // Wait for pagination and the next-page button to be visible and enabled.
        // After seeding additional data + reload, pagination may take extra time to appear.
        // Playwright auto-retry handles Svelte re-renders where the element is briefly detached.
        await Assertions.Expect(NextPageButton).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 20000 });
        await Assertions.Expect(NextPageButton).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 20000 });

        await NextPageButton.ClickAsync();

        // Wait for the page change to actually start: either the loading indicator appears
        // (search started) or the "Showing page X" text changed (search completed instantly).
        // A short WaitForSelector with Visible catches the loading flash; if it doesn't appear
        // the search completed so fast there was nothing to wait for — that's fine.
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='loading']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 1500
                });
        }
        catch (TimeoutException)
        {
            // Loading indicator didn't appear — search completed before we could observe it.
            // WaitForSearchResultsAsync below will confirm final state.
        }

        await WaitForSearchResultsAsync();

        // After navigation completes, wait for Svelte to fully re-render the pagination
        // component with the updated page state. The pagination is conditionally rendered
        // ({#if totalPages > 1}) so it may be briefly destroyed and recreated during the
        // search cycle. We must wait for the new pagination to stabilize before returning,
        // otherwise a subsequent GoToPreviousPageAsync call may see stale disabled state.
        await WaitForPaginationStableAsync();
    }

    /// <summary>
    /// Goes to the previous page of results.
    /// After navigating to page 2+, the Previous button should be enabled once Svelte
    /// re-renders with the updated currentPage from the search result.
    /// Uses multiple detection strategies to handle the case where Svelte briefly
    /// renders the pagination with stale disabled state before the reactive update fires.
    /// </summary>
    public async Task GoToPreviousPageAsync()
    {
        // Confirm GoToNextPageAsync actually advanced the page by asserting the
        // "Showing page X of Y" text contains a page number > 1.
        // Playwright auto-retry waits up to 15s for Svelte to update the store.
        // Use .First on the union locator: both elements are present in the
        // DOM, and Playwright's strict mode treats two-match unions as an error.
        await Assertions.Expect(Page.Locator("[data-testid='results-count'], [data-testid='pagination']").First)
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        // Wait for the previous page button to be visible AND enabled.
        // Playwright auto-retry handles the brief period where Svelte renders the
        // pagination with stale disabled state before the reactive update fires.
        await Assertions.Expect(PreviousPageButton).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 20000 });
        await Assertions.Expect(PreviousPageButton).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 20000 });

        await PreviousPageButton.ClickAsync();

        // Same pattern as GoToNextPageAsync: wait for the loading indicator to appear,
        // then hand off to WaitForSearchResultsAsync.
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='loading']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 1500
                });
        }
        catch (TimeoutException)
        {
            // Loading indicator didn't appear — search completed before we could observe it.
        }

        await WaitForSearchResultsAsync();
    }

    /// <summary>
    /// Checks if pagination is available. Uses a generous timeout because pagination
    /// is conditionally rendered only when totalPages > 1, which requires the search
    /// API response to complete and Svelte to re-render.
    /// </summary>
    public async Task<bool> HasPaginationAsync()
    {
        return await IsVisibleAsync(PaginationContainer, timeout: 10000);
    }

    /// <summary>
    /// Waits for the pagination component to be fully rendered and stable after a page change.
    /// The frontend conditionally renders pagination ({#if totalPages > 1}), so during a search
    /// cycle the entire nav element can be destroyed and recreated. This method polls until
    /// the pagination nav is visible and contains enabled navigation buttons.
    /// Also waits for the "Showing X to Y of Z listings" text to confirm the page number
    /// has been updated in the store, which ensures the disabled state of pagination buttons
    /// is correct.
    /// </summary>
    private async Task WaitForPaginationStableAsync()
    {
        // Wait for the pagination nav to be visible (it is conditionally rendered when totalPages > 1).
        // Playwright auto-retry handles the brief destroy-and-recreate cycle during the search tick.
        await Assertions.Expect(PaginationContainer).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        // Wait for at least one nav button to be present inside the now-visible pagination container.
        // This ensures the disabled-state reactive update has been applied by Svelte.
        // Both buttons render together, so use .First on the union locator to
        // avoid Playwright's strict-mode bail when two elements match.
        await Assertions.Expect(
            Page.Locator("[data-testid='next-page'], [data-testid='prev-page']").First)
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });

        // Let Svelte flush any final reactivity so callers read correct disabled state.
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if next page is available
    /// </summary>
    public async Task<bool> CanGoToNextPageAsync()
    {
        return await NextPageButton.IsEnabledAsync();
    }

    /// <summary>
    /// Checks if no results message is displayed
    /// </summary>
    public async Task<bool> IsNoResultsDisplayedAsync()
    {
        return await IsVisibleAsync(NoResultsMessage, timeout: 2000);
    }

    /// <summary>
    /// Verifies boats match the search query
    /// </summary>
    public async Task<bool> VerifyBoatsMatchQueryAsync(string query)
    {
        var cards = await GetAllBoatCardsAsync();
        if (cards.Count == 0) return false;

        foreach (var card in cards)
        {
            var title = await card.GetTitleAsync();
            if (!title?.Contains(query, StringComparison.OrdinalIgnoreCase) == true)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Gets the current URL query parameters
    /// </summary>
    public Dictionary<string, string> GetQueryParameters()
    {
        var uri = new Uri(Page.Url);
        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);

        var result = new Dictionary<string, string>();
        foreach (string? key in query.AllKeys)
        {
            if (key != null)
            {
                result[key] = query[key] ?? string.Empty;
            }
        }

        return result;
    }

    /// <summary>
    /// Clicks on a specific boat to view details
    /// </summary>
    public async Task ViewBoatDetailsAsync(int index)
    {
        var card = GetBoatCard(index);
        await card.ClickAsync();
    }

    /// <summary>
    /// Adds a boat to favorites
    /// </summary>
    public async Task AddToFavoritesAsync(int index)
    {
        var card = GetBoatCard(index);
        await card.AddToFavoritesAsync();
    }

    /// <summary>
    /// Adds a boat to comparison
    /// </summary>
    public async Task AddToComparisonAsync(int index)
    {
        var card = GetBoatCard(index);
        await card.AddToCompareAsync();
    }

    /// <summary>
    /// Dismisses any open modal dialog overlays and notification toasts that might block clicks.
    /// Uses only Playwright locator-based actions to avoid CSP unsafe-eval violations.
    /// Targets only actual modal dialogs (bits-ui Dialog components), not inline overlays
    /// like the BoatCard location intelligence overlay which also use role="dialog".
    /// </summary>
    private async Task DismissBlockingOverlaysAsync()
    {
        // Retry loop: the UpgradePrompt dialog can reappear if another API 403 response
        // triggers subscriptionStore.handleLimitError() after our first Escape press.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var dialogOverlay = Page.Locator("[data-dialog-overlay], [data-slot='dialog-overlay'], [data-slot='dialog-content']");
            var hasVisibleOverlay = false;

            if (await dialogOverlay.CountAsync() > 0)
            {
                try
                {
                    var isVisible = await dialogOverlay.First.IsVisibleAsync();
                    if (isVisible)
                    {
                        hasVisibleOverlay = true;
                        await Page.Keyboard.PressAsync("Escape");
                        await WaitForSvelteAsync();

                        // Also try clicking the "Maybe Later" button (UpgradePrompt specific)
                        var maybeLaterBtn = Page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            await WaitForSvelteAsync();
                        }
                    }
                }
                catch
                {
                    // Dialog may have already closed
                }
            }

            if (!hasVisibleOverlay) break;
        }

        // Dismiss toast notifications by clicking their dismiss buttons.
        var dismissButtons = Page.Locator("[data-testid='notification-toast'] button[aria-label='Dismiss notification']");
        var dismissCount = await dismissButtons.CountAsync();
        for (var i = dismissCount - 1; i >= 0; i--)
        {
            try
            {
                if (await dismissButtons.Nth(i).IsVisibleAsync())
                {
                    await dismissButtons.Nth(i).ClickAsync();
                }
            }
            catch
            {
                // Toast may have already been dismissed
            }
        }

        if (dismissCount > 0)
        {
            await WaitForSvelteAsync();
        }

        // Dismiss BoatCard Location Intelligence Overlay (role="dialog" with aria-label).
        // This overlay covers the entire card (absolute inset-0 z-30) and intercepts pointer events.
        // Clicking the overlay triggers its onclick handler which sets showLocationDetails = false.
        var locationOverlay = Page.Locator("div[role='dialog'][aria-label='Location intelligence details']");
        if (await locationOverlay.CountAsync() > 0)
        {
            try
            {
                for (var i = await locationOverlay.CountAsync() - 1; i >= 0; i--)
                {
                    if (await locationOverlay.Nth(i).IsVisibleAsync())
                    {
                        await locationOverlay.Nth(i).ClickAsync();
                        await WaitForSvelteAsync();
                    }
                }
            }
            catch
            {
                // Overlay may have already closed
            }
        }
    }
}
