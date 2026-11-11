using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for the filter panel on listings page.
/// The FilterPanel uses accordion sections with checkbox groups for make, hull material, and rig type,
/// and number inputs for price, year, and length ranges.
/// </summary>
public class FilterPanelComponent
{
    private readonly IPage _page;

    public FilterPanelComponent(IPage page)
    {
        _page = page;
    }

    // Root element - FilterPanel.svelte has data-testid="filter-panel"
    private ILocator Root => _page.Locator("[data-testid='filter-panel']");

    // Accordion section triggers - sections use data-testid in accordion items
    private ILocator BasicSearchSection => _page.Locator("[data-testid='filter-section-make']");
    private ILocator PriceSection => _page.Locator("[data-testid='filter-section-price']");
    // SpecsFilters.svelte wraps its accordion item with value="specs" and data-testid="filter-section-specs".
    // Fallback selectors target the accordion item by text content in case data-testid is missing.
    private ILocator SpecsSection => _page.Locator("[data-testid='filter-section-specs'], [data-accordion-item]:has-text('Specifications'), [data-slot='accordion-item']:has-text('Specifications')");

    // Filter inputs - using data-testid from actual Svelte components
    // Make is a checkbox group inside BasicSearchFilters with id="boat-make-group" and data-testid="filter-make"
    private ILocator MakeCheckboxGroup => _page.Locator("[data-testid='filter-make'], #boat-make-group");
    private ILocator ModelInput => _page.Locator("[data-testid='model-filter'], input[placeholder*='model' i]");
    // Price inputs have data-testid attributes
    private ILocator MinPriceInput => _page.Locator("[data-testid='filter-price-min']");
    private ILocator MaxPriceInput => _page.Locator("[data-testid='filter-price-max']");
    // Year inputs have data-testid attributes
    private ILocator MinYearInput => _page.Locator("[data-testid='filter-year-min']");
    private ILocator MaxYearInput => _page.Locator("[data-testid='filter-year-max']");
    // Length inputs have data-testid attributes
    private ILocator MinLengthInput => _page.Locator("[data-testid='filter-length-min']");
    private ILocator MaxLengthInput => _page.Locator("[data-testid='filter-length-max']");
    // Hull material and rig type are checkbox groups in SpecsFilters
    // In listings mode: id="hull-material-listings" with data-testid="filter-hull-material"
    // In specifications mode: id="hull-material-specs"
    private ILocator HullMaterialCheckboxGroup => _page.Locator("[data-testid='filter-hull-material'], #hull-material-listings, #hull-material-specs");
    // In listings mode: id="rig-type-listings" with data-testid="filter-rig-type"
    // In specifications mode: id="rig-type-group"
    private ILocator RigTypeCheckboxGroup => _page.Locator("[data-testid='filter-rig-type'], #rig-type-listings, #rig-type-group");
    private ILocator LocationInput => _page.Locator("input[placeholder*='location' i]");

    // Action buttons - Apply Filters has data-testid, Reset is visible only when filters active
    private ILocator ApplyFiltersButton => _page.Locator("[data-testid='apply-filters']");
    private ILocator ResetFiltersButton => _page.Locator("[data-testid='reset-filters']");
    private ILocator ToggleFiltersButton => _page.Locator("button:has-text('Smart Filters')");

    // Active filter count badge - shown in the filter panel header with text "N active"
    private ILocator ActiveFilterBadge => Root.Locator("text=/\\d+ active/");

    /// <summary>
    /// Checks if the filter panel is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Toggles the filter panel visibility (mobile only)
    /// </summary>
    public async Task ToggleAsync()
    {
        if (await ToggleFiltersButton.CountAsync() > 0)
        {
            await ToggleFiltersButton.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Ensures an accordion section is expanded by clicking its trigger if closed.
    /// bits-ui Accordion renders triggers as button elements with data-state="open"|"closed"
    /// and data-slot="accordion-trigger".
    /// </summary>
    private async Task EnsureAccordionExpandedAsync(ILocator section)
    {
        // First, scroll the section into view so we can interact with it
        try
        {
            await section.ScrollIntoViewIfNeededAsync();
        }
        catch
        {
            // Section may not be attached yet
        }

        // bits-ui Accordion.Trigger renders as a <button> with data-accordion-trigger
        // and data-state="open"|"closed" attributes. Try the specific bits-ui attribute
        // first (most reliable), then fall back to any element with data-state.
        var trigger = section.Locator("[data-accordion-trigger]").First;
        if (await trigger.CountAsync() == 0)
        {
            // Fallback: try the generic data-slot selector used in some bits-ui versions
            trigger = section.Locator("[data-slot='accordion-trigger']").First;
        }
        if (await trigger.CountAsync() == 0)
        {
            // Final fallback: any element with data-state inside the section
            trigger = section.Locator("[data-state]").First;
        }

        if (await trigger.CountAsync() > 0)
        {
            var state = await trigger.GetAttributeAsync("data-state");
            if (state == "closed")
            {
                // Click the trigger to expand the section
                await trigger.ClickAsync();
                await WaitForAnimationAsync();

                // Verify the section actually expanded (retry once if needed)
                state = await trigger.GetAttributeAsync("data-state");
                if (state == "closed")
                {
                    // Try clicking again - the first click may have been intercepted
                    await trigger.ClickAsync();
                    await WaitForAnimationAsync();
                }
            }
        }
    }

    /// <summary>
    /// Selects a make by clicking the matching checkbox in the make checkbox group.
    /// The make filter uses checkboxes, not a select dropdown.
    /// </summary>
    public async Task SelectMakeAsync(string make)
    {
        // Ensure the basic search accordion section is expanded
        await EnsureAccordionExpandedAsync(BasicSearchSection);

        // Find and click the checkbox label for the specified make
        var makeLabel = MakeCheckboxGroup.Locator($"label:has-text('{make}')");
        if (await makeLabel.CountAsync() > 0)
        {
            await makeLabel.ClickAsync();
        }
        else
        {
            // Fallback: look for a label that contains the make text
            var fallbackLabel = _page.Locator($"[data-testid='filter-make'] label >> text='{make}'");
            await fallbackLabel.ClickAsync();
        }
        await WaitForAnimationAsync();
    }

    /// <summary>
    /// Sets the model filter
    /// </summary>
    public async Task SetModelAsync(string model)
    {
        await EnsureAccordionExpandedAsync(BasicSearchSection);
        await ModelInput.FillAsync(model);
    }

    /// <summary>
    /// Sets the price range. Ensures the price accordion section is expanded first.
    /// Playwright's FillAsync dispatches 'input' event which updates localPriceRange
    /// in PriceFilters.svelte. We then dispatch 'change' only after BOTH inputs are
    /// filled to avoid triggering intermediate searches with partial filter values.
    /// The 'change' event fires handleCommit which commits to filterStore and triggers
    /// onFilterChange -> performSearch. By batching, only one search fires with both
    /// min and max price set.
    /// </summary>
    public async Task SetPriceRangeAsync(decimal? minPrice, decimal? maxPrice)
    {
        await EnsureAccordionExpandedAsync(PriceSection);

        // Phase 1: Fill both inputs (triggers oninput -> updates localPriceRange only).
        // Do NOT dispatch 'change' yet to avoid triggering an intermediate search
        // with only the min price set.
        if (minPrice.HasValue)
        {
            await MinPriceInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MinPriceInput.FillAsync(minPrice.Value.ToString("0"));
        }

        if (maxPrice.HasValue)
        {
            await MaxPriceInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MaxPriceInput.FillAsync(maxPrice.Value.ToString("0"));
        }

        // Phase 2: Now dispatch 'change' to commit the values to filterStore.
        // This triggers handleCommit -> filterStore.setFilter('priceRange', [...])
        // -> onFilterChange -> performSearch with both min and max set.
        if (maxPrice.HasValue)
        {
            await MaxPriceInput.DispatchEventAsync("change");
        }
        else if (minPrice.HasValue)
        {
            await MinPriceInput.DispatchEventAsync("change");
        }
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Sets the minimum price
    /// </summary>
    public async Task SetMinPriceAsync(decimal price)
    {
        await EnsureAccordionExpandedAsync(PriceSection);
        await MinPriceInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await MinPriceInput.FillAsync(price.ToString("0"));
        await MinPriceInput.DispatchEventAsync("change");
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Sets the maximum price
    /// </summary>
    public async Task SetMaxPriceAsync(decimal price)
    {
        await EnsureAccordionExpandedAsync(PriceSection);
        await MaxPriceInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await MaxPriceInput.FillAsync(price.ToString("0"));
        await MaxPriceInput.DispatchEventAsync("change");
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Sets the year range. Ensures the specs accordion section is expanded first.
    /// Year inputs are number fields (not selects).
    /// Playwright's FillAsync dispatches 'input' event which updates localYearRange
    /// in SpecsFilters.svelte. We then dispatch 'change' only after BOTH inputs are
    /// filled to avoid triggering intermediate searches with partial filter values.
    /// The 'change' event fires handleYearCommit which commits to filterStore and
    /// triggers onFilterChange -> performSearch. By batching, only one search fires
    /// with both min and max year set.
    /// </summary>
    public async Task SetYearRangeAsync(int? minYear, int? maxYear)
    {
        await EnsureAccordionExpandedAsync(SpecsSection);

        // Phase 1: Fill both inputs (triggers oninput -> updates localYearRange only).
        // Do NOT dispatch 'change' yet to avoid triggering an intermediate search
        // with only the min year set.
        if (minYear.HasValue)
        {
            await MinYearInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MinYearInput.FillAsync(minYear.Value.ToString());
        }

        if (maxYear.HasValue)
        {
            await MaxYearInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MaxYearInput.FillAsync(maxYear.Value.ToString());
        }

        // Phase 2: Now dispatch 'change' to commit the values to filterStore.
        // This triggers handleYearCommit -> filterStore.setFilter('yearRange', [...])
        // -> onFilterChange -> performSearch with both min and max set.
        if (maxYear.HasValue)
        {
            await MaxYearInput.DispatchEventAsync("change");
        }
        else if (minYear.HasValue)
        {
            await MinYearInput.DispatchEventAsync("change");
        }
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Sets the length range. Ensures the specs accordion section is expanded first.
    /// Playwright's FillAsync dispatches 'input' event which updates localLengthRange
    /// in SpecsFilters.svelte. We then dispatch 'change' only after BOTH inputs are
    /// filled to avoid triggering intermediate searches with partial filter values.
    /// The 'change' event fires handleLengthCommit which commits to filterStore and
    /// triggers onFilterChange -> performSearch. By batching, only one search fires
    /// with both min and max length set.
    /// </summary>
    public async Task SetLengthRangeAsync(decimal? minLength, decimal? maxLength)
    {
        await EnsureAccordionExpandedAsync(SpecsSection);

        // Phase 1: Fill both inputs (triggers oninput -> updates localLengthRange only).
        // Do NOT dispatch 'change' yet to avoid triggering an intermediate search
        // with only the min length set.
        if (minLength.HasValue)
        {
            await MinLengthInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MinLengthInput.FillAsync(minLength.Value.ToString("0"));
        }

        if (maxLength.HasValue)
        {
            await MaxLengthInput.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await MaxLengthInput.FillAsync(maxLength.Value.ToString("0"));
        }

        // Phase 2: Now dispatch 'change' to commit the values to filterStore.
        // This triggers handleLengthCommit -> filterStore.setFilter('lengthRange', [...])
        // -> onFilterChange -> performSearch with both min and max set.
        if (maxLength.HasValue)
        {
            await MaxLengthInput.DispatchEventAsync("change");
        }
        else if (minLength.HasValue)
        {
            await MinLengthInput.DispatchEventAsync("change");
        }
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Selects hull material by clicking its checkbox in the hull material checkbox group.
    /// </summary>
    public async Task SelectHullMaterialAsync(string material)
    {
        await EnsureAccordionExpandedAsync(SpecsSection);

        // Scroll hull material group into view
        await HullMaterialCheckboxGroup.ScrollIntoViewIfNeededAsync();

        var materialLabel = HullMaterialCheckboxGroup.Locator($"label:has-text('{material}')");
        await materialLabel.ClickAsync();
        await WaitForAnimationAsync();
    }

    /// <summary>
    /// Selects rig type by clicking its checkbox in the rig type checkbox group.
    /// </summary>
    public async Task SelectRigTypeAsync(string rigType)
    {
        await EnsureAccordionExpandedAsync(SpecsSection);

        // Scroll rig type group into view
        await RigTypeCheckboxGroup.ScrollIntoViewIfNeededAsync();

        var rigTypeLabel = RigTypeCheckboxGroup.Locator($"label:has-text('{rigType}')");
        await rigTypeLabel.ClickAsync();
        await WaitForAnimationAsync();
    }

    /// <summary>
    /// Sets the location filter
    /// </summary>
    public async Task SetLocationAsync(string location)
    {
        await LocationInput.FillAsync(location);
    }

    /// <summary>
    /// Applies all current filters by clicking the Apply Filters button.
    /// Note: Filter inputs may have already triggered intermediate searches via
    /// handleCommit -> onFilterChange -> performSearch(). The Apply button click
    /// ensures the final definitive search fires with all filter values set.
    /// </summary>
    public async Task ApplyFiltersAsync()
    {
        // FilterPanel no longer has a dedicated "Apply Filters" button — the
        // Svelte filterStore auto-applies via handleCommit -> onFilterChange ->
        // performSearch() as soon as the user edits a field. This method is
        // kept for call-site compatibility; it waits for the results grid to update.
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Clears all filters by clicking the Reset Filters button.
    /// The reset button is only visible when there are active filters.
    /// Polls for the button to become visible because it may take a moment
    /// for Svelte to render the button after filters are applied.
    /// </summary>
    public async Task ClearFiltersAsync()
    {
        // Wait up to 5 seconds for the reset button to become visible — it only
        // renders when at least one filter is active.
        await ResetFiltersButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        // The FilterPanel sits inside a sticky scrolling container; when the
        // user has interacted with sections lower in the panel (price, specs)
        // the panel is scrolled so the reset button at the top can sit just
        // above the inner-scroll viewport. Playwright's default
        // scrollIntoViewIfNeeded does not always reposition reliably across
        // sticky + overflow-y-auto ancestors, which causes the click to be
        // dispatched at coordinates outside the scroll viewport — the click
        // event then lands on whatever element the screen coordinates hit
        // (often nothing useful) and handleReset never fires. Force the scroll
        // explicitly so the button is in the viewport before click.
        await ResetFiltersButton.EvaluateAsync("el => el.scrollIntoView({ block: 'center', inline: 'center' })");
        await ResetFiltersButton.ClickAsync();
        await WaitForResultsAsync();
    }

    /// <summary>
    /// Gets the count of active filters from the badge display.
    /// The filter panel shows "N active" badge when filters are applied.
    /// </summary>
    public async Task<int> GetActiveFilterCountAsync()
    {
        // Check for the "N active" badge in the filter panel header
        if (await ActiveFilterBadge.CountAsync() > 0)
        {
            var text = await ActiveFilterBadge.TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
                if (match.Success && int.TryParse(match.Groups[1].Value, out var count))
                {
                    return count;
                }
            }
        }

        // Fallback: check if reset button is visible (means at least 1 filter active)
        if (await ResetFiltersButton.CountAsync() > 0 && await ResetFiltersButton.IsVisibleAsync())
        {
            return 1; // At least one filter is active
        }

        return 0;
    }

    /// <summary>
    /// Applies multiple filters at once
    /// </summary>
    public async Task ApplyFiltersAsync(
        string? make = null,
        decimal? minPrice = null,
        decimal? maxPrice = null,
        int? minYear = null,
        int? maxYear = null,
        decimal? minLength = null,
        decimal? maxLength = null)
    {
        if (!string.IsNullOrEmpty(make))
        {
            await SelectMakeAsync(make);
        }

        if (minPrice.HasValue || maxPrice.HasValue)
        {
            await SetPriceRangeAsync(minPrice, maxPrice);
        }

        if (minYear.HasValue || maxYear.HasValue)
        {
            await SetYearRangeAsync(minYear, maxYear);
        }

        if (minLength.HasValue || maxLength.HasValue)
        {
            await SetLengthRangeAsync(minLength, maxLength);
        }

        await ApplyFiltersAsync();
    }

    /// <summary>
    /// Gets available makes from the checkbox group
    /// </summary>
    public async Task<List<string>> GetAvailableMakesAsync()
    {
        var makes = new List<string>();

        await EnsureAccordionExpandedAsync(BasicSearchSection);

        var labels = MakeCheckboxGroup.Locator("label span");
        var count = await labels.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await labels.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                makes.Add(text.Trim());
            }
        }

        return makes;
    }

    private async Task WaitForAnimationAsync()
    {
        await Task.Delay(300);
    }

    private async Task WaitForResultsAsync()
    {
        // Wait for loading indicator to appear (search started)
        try
        {
            await _page.WaitForSelectorAsync(
                "[data-testid='loading'], [data-testid='boat-card']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 5000
                });
        }
        catch (TimeoutException)
        {
            // Search may have completed very fast
        }

        // Wait for loading indicator to disappear (search finished)
        try
        {
            await _page.WaitForSelectorAsync(
                "[data-testid='loading']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 30000
                });
        }
        catch (TimeoutException)
        {
            // Loading may have already finished
        }

        // Wait for final state - either results or no-results
        try
        {
            await _page.WaitForSelectorAsync(
                "[data-testid='boat-card'], [data-testid='no-results']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                });
        }
        catch (TimeoutException)
        {
            // Page may be in an unexpected state
        }
    }
}
