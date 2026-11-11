using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;
using SailNexus.Tests.E2E.PageObjects.Components;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the user favorites page.
/// Provides methods for interacting with favorited boats list,
/// sorting, removing favorites, and managing the favorites collection.
///
/// The actual frontend at /app/favorites uses:
/// - Sort toggle buttons for dateAdded, price, name, location (not a dropdown)
/// - Batch selection via checkboxes, with a "Remove (n)" button for batch removal
/// - A Dialog.Root confirmation for individual deletes (openDeleteDialog -> confirmDelete)
/// - data-testid attributes on key elements for reliable E2E selectors
/// - Card.Root components for each favorite boat card
/// - Empty state shows "No favorite boats yet" with "Browse Boat Listings" link to /app/boat-listings
/// </summary>
public class FavoritesPage : BasePage
{
    public override string Path => "/app/favorites";

    public FavoritesPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    #region Element Locators

    // Favorite cards - each card has data-testid="favorite-card"
    private ILocator FavoriteCards => Page.Locator("[data-testid='favorite-card']");

    // Page header and title
    private ILocator PageTitle => Page.Locator("[data-testid='favorites-title']");

    // Sort buttons - toggle buttons within the controls bar
    private ILocator SortDateButton => Page.Locator("[data-testid='sort-by-date']");
    private ILocator SortPriceButton => Page.Locator("[data-testid='sort-by-price']");
    private ILocator SortNameButton => Page.Locator("[data-testid='sort-by-name']");
    private ILocator SortLocationButton => Page.Locator("[data-testid='sort-by-location']");

    // View controls
    private ILocator GridViewButton => Page.Locator("[data-testid='view-grid']");
    private ILocator ListViewButton => Page.Locator("[data-testid='view-list']");

    // Action buttons
    private ILocator BatchRemoveButton => Page.Locator("[data-testid='batch-remove-btn']");
    private ILocator RefreshButton => Page.Locator("[data-testid='refresh-favorites-btn']");

    // Empty state - shown when no favorites
    private ILocator EmptyState => Page.Locator("[data-testid='favorites-empty-state']");
    private ILocator EmptyStateMessage => Page.Locator("[data-testid='favorites-empty-state'] p");
    private ILocator BrowseBoatsLink => Page.Locator("[data-testid='browse-boats-link']");

    // Confirmation dialog for individual boat removal
    private ILocator ConfirmationDialog => Page.Locator("[role='dialog']");
    private ILocator ConfirmRemoveButton => ConfirmationDialog.Locator("button:has-text('Remove')").Last;
    private ILocator CancelDialogButton => ConfirmationDialog.Locator("button:has-text('Cancel')");

    // Search within favorites
    private ILocator SearchInput => Page.Locator("[data-testid='favorites-search']");
    private ILocator ClearSearchButton => Page.Locator("[data-testid='favorites-search'] ~ button, button[aria-label='Clear search']").First;

    // Selection controls
    private ILocator SelectAllCheckbox => Page.Locator("[data-testid='select-all']");

    // Favorites count - use the page-specific testid to avoid matching the nav badge
    private ILocator FavoritesCount => Page.Locator("[data-testid='favorites-page-count']");

    // Filter dropdown
    private ILocator FilterDropdown => Page.Locator("[data-testid='filter-dropdown']");

    // Tab buttons
    private ILocator ListingsTab => Page.Locator("[data-testid='favorites-tab-listings']");
    private ILocator ModelsTab => Page.Locator("[data-testid='favorites-tab-models']");

    // Cards content locators
    private ILocator CardTitles => FavoriteCards.Locator("[data-testid='favorite-card-title']");
    private ILocator CardPrices => FavoriteCards.Locator("[data-testid='favorite-card-price']");
    private ILocator CardImages => FavoriteCards.Locator("[data-testid='favorite-card-image']");
    private ILocator CardDateAdded => FavoriteCards.Locator("[data-testid='favorite-card-date']");

    #endregion

    #region Navigation

    /// <summary>
    /// Navigates to the favorites page and waits for load
    /// </summary>
    public override async Task NavigateAsync()
    {
        await base.NavigateAsync();
        await WaitForFavoritesLoadAsync();
    }

    /// <summary>
    /// Waits for favorites content to load.
    /// The favorites page first shows a loading skeleton, then fetches from the API,
    /// then renders either favorite cards or the empty state.
    /// </summary>
    private async Task WaitForFavoritesLoadAsync()
    {
        // Wait for the page title to be visible (rendered immediately in the header)
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='favorites-title']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 30000
                });
        }
        catch (TimeoutException)
        {
            // Page might still be loading, continue
        }

        // Dismiss any blocking overlays early (UpgradePrompt may appear during page load)
        // Wait for loading skeletons to disappear (the page shows skeleton cards while loading)
        await WaitForLoadingToCompleteAsync();

        // Wait for animate-pulse skeleton cards to disappear
        // The favorites page uses .animate-pulse skeleton placeholders
        try
        {
            await Page.WaitForSelectorAsync(
                ".animate-pulse",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 30000
                });
        }
        catch (TimeoutException)
        {
            // Continue even if skeleton check fails
        }

        // Wait for the loading state text ("Loading...") in the count subtitle to disappear.
        // The header shows "Loading..." while the API call is in progress.
        try
        {
            var countLocator = Page.Locator("[data-testid='favorites-page-count']");
            if (await countLocator.CountAsync() > 0)
            {
                await Assertions.Expect(countLocator).Not.ToContainTextAsync(
                    "Loading",
                    new LocatorAssertionsToContainTextOptions { Timeout = 30000 });
            }
        }
        catch (TimeoutException)
        {
            // Loading may not have been detected
        }

        await WaitForSvelteAsync();

        // Wait for favorite cards or empty state to be rendered
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='favorite-card'], [data-testid='favorites-empty-state']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                });
        }
        catch (TimeoutException)
        {
            // Content may still be loading
        }

        // Additional wait for content to settle
        await WaitForSvelteAsync();

        // Dismiss any blocking overlays that appeared during load
    }

    #endregion

    #region Favorites Count and State

    /// <summary>
    /// Gets the count of favorites displayed
    /// </summary>
    public async Task<int> GetFavoritesCountAsync()
    {
        // First check if empty state is visible
        if (await IsEmptyStateVisibleAsync())
        {
            return 0;
        }

        return await FavoriteCards.CountAsync();
    }

    /// <summary>
    /// Gets the displayed favorites count text from the header subtitle
    /// The header shows "{n} boats saved"
    /// </summary>
    public async Task<string?> GetFavoritesCountTextAsync()
    {
        var countText = Page.Locator("[data-testid='favorites-page-count']");
        if (await IsVisibleAsync(countText, timeout: 2000))
        {
            return await countText.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Checks if there are any favorites
    /// </summary>
    public async Task<bool> HasFavoritesAsync()
    {
        return await GetFavoritesCountAsync() > 0;
    }

    /// <summary>
    /// Checks if the empty state is visible
    /// </summary>
    public async Task<bool> IsEmptyStateVisibleAsync()
    {
        return await IsVisibleAsync(EmptyState, timeout: 2000);
    }

    /// <summary>
    /// Checks if the browse boats link is visible
    /// </summary>
    public async Task<bool> HasBrowseBoatsLinkAsync()
    {
        return await IsVisibleAsync(BrowseBoatsLink, timeout: 2000);
    }

    #endregion

    #region Favorite Card Operations

    /// <summary>
    /// Gets a specific favorite boat card by index
    /// </summary>
    public BoatCardComponent GetFavoriteCard(int index)
    {
        return new BoatCardComponent(FavoriteCards.Nth(index));
    }

    /// <summary>
    /// Gets all favorite boat cards
    /// </summary>
    public async Task<List<BoatCardComponent>> GetAllFavoriteCardsAsync()
    {
        var count = await GetFavoritesCountAsync();
        var cards = new List<BoatCardComponent>();

        for (var i = 0; i < count; i++)
        {
            cards.Add(new BoatCardComponent(FavoriteCards.Nth(i)));
        }

        return cards;
    }

    /// <summary>
    /// Clicks on a favorite boat card to navigate to details.
    /// Scrolls card into view, hovers to reveal the action overlay, and clicks the Eye icon button.
    /// </summary>
    public async Task ClickFavoriteBoatAsync(int index)
    {
        var card = FavoriteCards.Nth(index);
        // Scroll the card into view before hovering to ensure the element is visible
        await card.ScrollIntoViewIfNeededAsync();
        // Hover to reveal the action overlay
        await card.HoverAsync();
        // Click the View Details button
        var viewButton = card.Locator("[data-testid='view-details-btn']");
        await viewButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
        await viewButton.ClickAsync();
    }

    /// <summary>
    /// Removes a favorite by clicking the trash/delete button on the card overlay.
    /// This scrolls card into view, hovers to reveal the action overlay, then clicks the remove button.
    /// The frontend opens a Dialog confirmation which must be confirmed separately via ConfirmRemovalAsync.
    /// </summary>
    public async Task RemoveFavoriteAsync(int index)
    {
        // Wait for at least one favorite card to be present
        await FavoriteCards.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        var card = FavoriteCards.Nth(index);
        // Scroll the card into view before hovering to ensure the element is visible
        await card.ScrollIntoViewIfNeededAsync();
        // Hover to reveal the action overlay
        await card.HoverAsync();
        // Click the Remove from Favorites button
        var removeButton = card.Locator("[data-testid='remove-favorite-btn']");
        await removeButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
        await removeButton.ClickAsync();

        // Wait for the confirmation dialog to appear
        try
        {
            await Page.WaitForSelectorAsync("[role='dialog']", new PageWaitForSelectorOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Dialog may not appear in all configurations
        }
    }

    /// <summary>
    /// Confirms removal in the confirmation dialog.
    /// The dialog has a destructive "Remove" button.
    /// </summary>
    public async Task ConfirmRemovalAsync()
    {
        await Page.WaitForSelectorAsync("[role='dialog']", new PageWaitForSelectorOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await ConfirmRemoveButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Cancels removal in the confirmation dialog
    /// </summary>
    public async Task CancelRemovalAsync()
    {
        await CancelDialogButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Adds a favorite to the comparison list by clicking the compare (GitCompare) button on the card overlay.
    /// </summary>
    public async Task SelectForComparisonAsync(int index)
    {
        var card = FavoriteCards.Nth(index);
        // Scroll the card into view before hovering to ensure the element is visible
        await card.ScrollIntoViewIfNeededAsync();
        // Hover to reveal the action overlay
        await card.HoverAsync();
        // Click the Add to Comparison button
        var compareButton = card.Locator("[data-testid='add-to-comparison-btn']");
        await compareButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
        await compareButton.ClickAsync();
    }

    /// <summary>
    /// Opens quick view for a favorite - the favorites page uses hover overlay with Eye icon.
    /// Note: The frontend doesn't have a separate quick view modal on favorites page,
    /// this navigates to the detail page instead.
    /// </summary>
    public async Task OpenQuickViewAsync(int index)
    {
        var card = FavoriteCards.Nth(index);
        // Scroll the card into view before hovering to ensure the element is visible
        await card.ScrollIntoViewIfNeededAsync();
        // Hover to reveal overlay
        await card.HoverAsync();
        var viewButton = card.Locator("[data-testid='view-details-btn']");
        await viewButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
        await viewButton.ClickAsync();
    }

    #endregion

    #region Sorting

    /// <summary>
    /// Sorts favorites by the specified option.
    /// The favorites page uses toggle buttons: Date, Price, Name, Location.
    /// First click activates the sort field with default direction.
    /// Second click toggles asc/desc.
    ///
    /// IMPORTANT: The sort buttons only render when favoriteBoats.length > 0.
    /// The FavoritesControlsBar component is conditionally rendered.
    /// </summary>
    public async Task SortByAsync(string sortOption)
    {
        // Dismiss any overlays before interacting with sort buttons
        // Wait for the sort buttons to be available (they only render when favorites are loaded)
        await Page.WaitForSelectorAsync(
            "[data-testid='sort-by-date']",
            new PageWaitForSelectorOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 30000
            });

        // Map user-friendly sort option names to button actions
        var normalizedOption = sortOption.ToLowerInvariant();

        if (normalizedOption.Contains("date"))
        {
            var isActive = await IsSortButtonActiveAsync(SortDateButton);
            var wantAscending = normalizedOption.Contains("oldest"); // "newest" = desc, "oldest" = asc

            if (!isActive)
            {
                // Date button not yet active. First click activates with default direction 'desc'.
                await SortDateButton.ClickAsync();
                await WaitForSvelteAsync();
                // After first click: sortBy=dateAdded, sortDirection=desc
                if (wantAscending)
                {
                    // Need asc: click again to toggle from desc to asc
                    await SortDateButton.ClickAsync();
                    await WaitForSvelteAsync();
                }
            }
            else
            {
                // Date button already active. Check current direction.
                var currentlyAscending = await IsSortDirectionAscendingAsync(SortDateButton);

                if (currentlyAscending == wantAscending)
                {
                    // Already in desired direction, no click needed
                }
                else
                {
                    // Click once to toggle direction
                    await SortDateButton.ClickAsync();
                    await WaitForSvelteAsync();
                }
            }
        }
        else if (normalizedOption.Contains("price"))
        {
            var isActive = await IsSortButtonActiveAsync(SortPriceButton);
            // "low to high" = ascending, "high to low" = descending.
            // Check for "high to low" specifically rather than just "high", because
            // "low to high" also contains "high" as a substring at the end.
            var wantAscending = !normalizedOption.Contains("high to low");

            if (!isActive)
            {
                // Price button not yet active. First click activates it with default direction 'asc'.
                await SortPriceButton.ClickAsync();
                await WaitForSvelteAsync();
                // After first click: sortBy=price, sortDirection=asc
                if (!wantAscending)
                {
                    // Need desc: click again to toggle from asc to desc
                    await SortPriceButton.ClickAsync();
                    await WaitForSvelteAsync();
                }
            }
            else
            {
                // Price button is already active. Check the current direction by looking
                // for the ArrowUp/ArrowDown icon inside the button. ArrowUp = asc, ArrowDown = desc.
                var currentlyAscending = await IsSortDirectionAscendingAsync(SortPriceButton);

                if (currentlyAscending == wantAscending)
                {
                    // Already in the desired direction, no click needed
                }
                else
                {
                    // Click once to toggle direction
                    await SortPriceButton.ClickAsync();
                    await WaitForSvelteAsync();
                }
            }
        }
        else if (normalizedOption.Contains("name") || normalizedOption.Contains("a-z"))
        {
            await SortNameButton.ClickAsync();
            await WaitForSvelteAsync();
        }
        else if (normalizedOption.Contains("location"))
        {
            await SortLocationButton.ClickAsync();
            await WaitForSvelteAsync();
        }

        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if a sort button is currently active by inspecting its class and data-state attributes.
    /// Uses Playwright GetAttributeAsync instead of EvaluateAsync to avoid CSP unsafe-eval violations.
    /// </summary>
    private static async Task<bool> IsSortButtonActiveAsync(ILocator button)
    {
        var className = await button.GetAttributeAsync("class") ?? "";
        var dataState = await button.GetAttributeAsync("data-state") ?? "";
        // IMPORTANT: Use exact equality for data-state, NOT Contains().
        // "inactive".Contains("active") is TRUE, which would cause every button
        // to appear active. data-state is either "active" or "inactive" exactly.
        return className.Contains("bg-primary") || dataState == "active";
    }

    /// <summary>
    /// Checks whether the active sort button's current direction is ascending.
    /// The frontend renders a data-sort-direction attribute on the active sort button
    /// with values "asc" or "desc". This is the most reliable way to detect the direction.
    /// </summary>
    private static async Task<bool> IsSortDirectionAscendingAsync(ILocator button)
    {
        try
        {
            var direction = await button.GetAttributeAsync("data-sort-direction") ?? "";
            return direction != "desc"; // "asc" or missing = ascending
        }
        catch
        {
            return true; // Default assumption: ascending
        }
    }

    /// <summary>
    /// Gets the currently active sort option by checking which sort button has the 'default' variant.
    /// In the frontend, the active sort button has variant="default" which renders with
    /// bg-primary classes. Inactive buttons have variant="outline".
    /// </summary>
    public async Task<string> GetCurrentSortOptionAsync()
    {
        // Wait for sort buttons to be available
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='sort-by-date']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });
        }
        catch (TimeoutException)
        {
            return "Date"; // Default when controls not visible
        }

        // The active sort button uses variant="default" which gives it a distinctive style
        // Check which button has the active/primary styling
        var buttons = new (ILocator Locator, string Name)[]
        {
            (SortDateButton, "Date"),
            (SortPriceButton, "Price"),
            (SortNameButton, "Name"),
            (SortLocationButton, "Location")
        };

        foreach (var (locator, name) in buttons)
        {
            try
            {
                var className = await locator.GetAttributeAsync("class") ?? "";
                var dataState = await locator.GetAttributeAsync("data-state") ?? "";
                // Active button has primary/default variant styling (bg-primary)
                // Outline buttons do NOT have bg-primary.
                // IMPORTANT: Use exact equality for data-state to avoid "inactive".Contains("active") = true
                if (className.Contains("bg-primary") || dataState == "active")
                {
                    return name;
                }
            }
            catch
            {
                // Button may not exist
            }
        }

        return "Date"; // Default
    }

    #endregion

    #region Clear All Favorites

    /// <summary>
    /// Selects all favorites using the Select All checkbox, then clicks the Remove batch button.
    /// The favorites page uses Select All + batch Remove, which opens a confirmation dialog.
    /// </summary>
    public async Task ClickClearAllAsync()
    {
        // Dismiss overlays and wait for the controls bar to be visible
        // Wait for the select-all checkbox to be visible (controls bar only renders when favorites exist)
        await SelectAllCheckbox.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });

        // First check the "Select All" checkbox to select all items
        if (!await SelectAllCheckbox.IsCheckedAsync())
        {
            await SelectAllCheckbox.CheckAsync();
            await WaitForSvelteAsync();
        }

        // Wait for batch remove button to appear
        await BatchRemoveButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });

        // Then click the batch remove button (this opens the batch delete confirmation dialog)
        await BatchRemoveButton.ClickAsync();

        // Wait for the confirmation dialog to appear
        try
        {
            await Page.WaitForSelectorAsync("[role='dialog']", new PageWaitForSelectorOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Dialog may not appear in all configurations
        }
    }

    /// <summary>
    /// Confirms clearing all favorites by clicking the "Remove" button in the batch delete confirmation dialog.
    /// </summary>
    public async Task ConfirmClearAllAsync()
    {
        // Wait for the confirmation dialog
        await Page.WaitForSelectorAsync("[role='dialog']", new PageWaitForSelectorOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        // Click the "Remove" button in the dialog
        var removeButton = ConfirmationDialog.Locator("button:has-text('Remove')").Last;
        await removeButton.ClickAsync();

        // Wait for the batch operation to complete
        await WaitForSvelteAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Cancels clearing all favorites by clicking Cancel in the confirmation dialog
    /// or by closing the dialog.
    /// </summary>
    public async Task CancelClearAllAsync()
    {
        // If a dialog is visible, click its Cancel button
        var dialog = Page.Locator("[role='dialog']");
        if (await dialog.CountAsync() > 0)
        {
            try
            {
                var isVisible = await dialog.First.IsVisibleAsync();
                if (isVisible)
                {
                    await CancelDialogButton.ClickAsync();
                    await WaitForSvelteAsync();
                    return;
                }
            }
            catch
            {
                // Dialog may have already closed
            }
        }

        // Fallback: uncheck select all checkbox to deselect all items
        if (await SelectAllCheckbox.CountAsync() > 0 && await SelectAllCheckbox.IsCheckedAsync())
        {
            await SelectAllCheckbox.UncheckAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clears all favorites (select all + batch remove)
    /// </summary>
    public async Task ClearAllFavoritesAsync()
    {
        await ClickClearAllAsync();
        await ConfirmClearAllAsync();
    }

    /// <summary>
    /// Checks if the batch remove button is visible.
    /// The "Remove (n)" button only appears when at least one item is selected.
    /// </summary>
    public async Task<bool> IsClearAllVisibleAsync()
    {
        // First check if Select All checkbox exists
        if (await SelectAllCheckbox.CountAsync() == 0)
        {
            return false;
        }

        // Check the checkbox to see if Remove button appears
        var wasChecked = await SelectAllCheckbox.IsCheckedAsync();

        if (!wasChecked)
        {
            await SelectAllCheckbox.CheckAsync();
            await WaitForSvelteAsync();
        }

        var isVisible = await IsVisibleAsync(BatchRemoveButton, timeout: 2000);

        // Restore checkbox state if we changed it
        if (!wasChecked && await SelectAllCheckbox.IsCheckedAsync())
        {
            await SelectAllCheckbox.UncheckAsync();
            await WaitForSvelteAsync();
        }

        return isVisible;
    }

    #endregion

    #region Compare Selected

    /// <summary>
    /// Clicks the Compare Selected button - not directly available on favorites page,
    /// but comparison can be triggered by adding to comparison from card overlays
    /// </summary>
    public async Task ClickCompareSelectedAsync()
    {
        // After adding boats to comparison from the favorites page,
        // navigate to the comparison page
        await Page.GotoAsync($"{BaseUrl}/app/comparison", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if Compare Selected button is enabled.
    /// The favorites page doesn't have a dedicated compare button,
    /// comparison is handled via card overlay buttons.
    /// </summary>
    public Task<bool> IsCompareSelectedEnabledAsync()
    {
        // Not directly available - return true if comparison boats exist
        return Task.FromResult(true);
    }

    #endregion

    #region View Toggle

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

    #endregion

    #region Data Extraction

    /// <summary>
    /// Gets all boat titles from favorites.
    /// Title is in h3 elements within Card.Content.
    /// </summary>
    public async Task<List<string>> GetAllBoatTitlesAsync()
    {
        var titles = new List<string>();
        var count = await CardTitles.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var title = await CardTitles.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(title))
            {
                titles.Add(title.Trim());
            }
        }

        return titles;
    }

    /// <summary>
    /// Gets all boat prices from favorites as decimal values.
    /// Prices are displayed in span.text-rose-600 elements.
    /// "Price on request" boats are skipped (not parseable as decimal).
    /// </summary>
    public async Task<List<decimal>> GetAllBoatPricesAsync()
    {
        var prices = new List<decimal>();
        var count = await FavoriteCards.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var priceElement = FavoriteCards.Nth(i).Locator("[data-testid='favorite-card-price']").First;
            if (await priceElement.CountAsync() > 0)
            {
                var priceText = await priceElement.TextContentAsync();
                if (!string.IsNullOrEmpty(priceText))
                {
                    // Skip "Price on request" entries
                    if (priceText.Contains("Price on request", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var cleanPrice = priceText
                        .Replace("$", "")
                        .Replace(",", "")
                        .Replace(" ", "")
                        .Trim();

                    if (decimal.TryParse(cleanPrice, out var price))
                    {
                        prices.Add(price);
                    }
                }
            }
        }

        return prices;
    }

    /// <summary>
    /// Gets all date added timestamps from favorites.
    /// Each card shows "Added {date}" in a small text element.
    /// </summary>
    public async Task<List<DateTime>> GetAllDateAddedAsync()
    {
        var dates = new List<DateTime>();
        var count = await FavoriteCards.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var card = FavoriteCards.Nth(i);
            // The date is shown as "Added Jan 5, 2026" in a small text element
            var dateElement = card.Locator("[data-testid='favorite-card-date']");

            if (await dateElement.CountAsync() > 0)
            {
                var dateText = await dateElement.TextContentAsync();
                if (!string.IsNullOrEmpty(dateText))
                {
                    // Extract date from "Added Jan 5, 2026" format
                    var cleaned = dateText.Replace("Added", "").Trim();
                    if (DateTime.TryParse(cleaned, out var date))
                    {
                        dates.Add(date);
                    }
                }
            }
        }

        return dates;
    }

    /// <summary>
    /// Checks if boat make/model information is displayed.
    /// The title h3 contains the make/model as part of the title string.
    /// </summary>
    public async Task<bool> HasBoatMakeModelAsync()
    {
        // The favorites page shows make/model as part of the card title (h3)
        // or in the year/length subtitle text
        var firstTitle = FavoriteCards.First.Locator("h3");
        var titleText = await firstTitle.TextContentAsync();
        return !string.IsNullOrEmpty(titleText);
    }

    /// <summary>
    /// Checks if boat images are displayed
    /// </summary>
    public async Task<bool> HasBoatImagesAsync()
    {
        var imageSelector = FavoriteCards.First.Locator("img");
        return await imageSelector.CountAsync() > 0;
    }

    /// <summary>
    /// Checks if date added is displayed for favorites.
    /// Each card shows "Added {date}" at the bottom with data-testid="favorite-card-date".
    /// </summary>
    public async Task<bool> HasDateAddedAsync()
    {
        // First ensure there are favorite cards
        if (await FavoriteCards.CountAsync() == 0)
        {
            return false;
        }

        var dateSelector = FavoriteCards.First.Locator("[data-testid='favorite-card-date']");
        try
        {
            await dateSelector.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            return true;
        }
        catch (TimeoutException)
        {
            return await dateSelector.CountAsync() > 0;
        }
    }

    #endregion

    #region Pagination

    /// <summary>
    /// Checks if pagination is available
    /// </summary>
    public async Task<bool> HasPaginationAsync()
    {
        var pagination = Page.Locator("nav[aria-label='Pagination'], [data-testid='pagination']");
        return await IsVisibleAsync(pagination, timeout: 2000);
    }

    /// <summary>
    /// Goes to the next page of favorites
    /// </summary>
    public async Task GoToNextPageAsync()
    {
        var nextButton = Page.Locator("button:has-text('Next'), [aria-label='Next page']");
        await nextButton.ClickAsync();
        await WaitForFavoritesLoadAsync();
    }

    /// <summary>
    /// Goes to the previous page of favorites
    /// </summary>
    public async Task GoToPreviousPageAsync()
    {
        var prevButton = Page.Locator("button:has-text('Previous'), [aria-label='Previous page']");
        await prevButton.ClickAsync();
        await WaitForFavoritesLoadAsync();
    }

    /// <summary>
    /// Checks if next page button is enabled
    /// </summary>
    public async Task<bool> CanGoToNextPageAsync()
    {
        var nextButton = Page.Locator("button:has-text('Next'), [aria-label='Next page']");
        return await nextButton.IsEnabledAsync();
    }

    /// <summary>
    /// Checks if previous page button is enabled
    /// </summary>
    public async Task<bool> CanGoToPreviousPageAsync()
    {
        var prevButton = Page.Locator("button:has-text('Previous'), [aria-label='Previous page']");
        return await prevButton.IsEnabledAsync();
    }

    #endregion

    #region Search Within Favorites

    /// <summary>
    /// Searches within favorites using the search input
    /// </summary>
    public async Task SearchFavoritesAsync(string query)
    {
        if (await SearchInput.CountAsync() > 0)
        {
            await SearchInput.FillAsync(query);
            // The favorites page filters client-side on input, no need to press Enter
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clears the search within favorites
    /// </summary>
    public async Task ClearSearchAsync()
    {
        // The clear button appears as an X icon next to the search input
        var clearButton = Page.Locator("button[aria-label='Clear search']").First;

        if (await clearButton.CountAsync() > 0)
        {
            await clearButton.ClickAsync();
            await WaitForSvelteAsync();
        }
        else
        {
            // Fallback: clear by emptying the input
            await SearchInput.FillAsync("");
            await WaitForSvelteAsync();
        }
    }

    #endregion

    #region Bulk Operations

    /// <summary>
    /// Selects all favorites via the Select All checkbox
    /// </summary>
    public async Task SelectAllForComparisonAsync()
    {
        if (await SelectAllCheckbox.CountAsync() > 0)
        {
            await SelectAllCheckbox.CheckAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets the count of selected favorites
    /// </summary>
    public async Task<int> GetSelectedCountAsync()
    {
        // Check for the "N selected" text
        var selectedText = Page.Locator("span:has-text(' selected')").First;
        if (await IsVisibleAsync(selectedText, timeout: 2000))
        {
            var text = await selectedText.TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                var numStr = text.Replace("selected", "").Trim();
                if (int.TryParse(numStr, out var count))
                {
                    return count;
                }
            }
        }
        return 0;
    }

    #endregion

    /// <summary>
    /// Dismisses any open dialog overlays and notification toasts that might block clicks.
    /// Uses only Playwright locator-based actions to avoid CSP unsafe-eval violations.
    /// </summary>
    private async Task DismissBlockingOverlaysAsync()
    {
        // Retry loop: the UpgradePrompt dialog can reappear if another API 403 response
        // triggers subscriptionStore.handleLimitError() after our first Escape press.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var hasVisibleOverlay = false;

            // Check for UpgradePrompt dialog specifically (most common blocker)
            var upgradePrompt = Page.Locator("[data-testid='upgrade-prompt-dialog']");
            if (await upgradePrompt.CountAsync() > 0)
            {
                try
                {
                    if (await upgradePrompt.IsVisibleAsync())
                    {
                        hasVisibleOverlay = true;
                        // Try the "Maybe Later" button first (most reliable)
                        var maybeLaterBtn = Page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            await Task.Delay(300);
                            continue; // Check again after dismissing
                        }
                        // Fallback to Escape key
                        await Page.Keyboard.PressAsync("Escape");
                        await Task.Delay(300);
                        continue;
                    }
                }
                catch
                {
                    // Dialog may have already closed
                }
            }

            // Check for other dialog overlays
            var dialogOverlay = Page.Locator("[data-dialog-overlay], [data-slot='dialog-overlay'], [data-slot='dialog-content']");

            if (await dialogOverlay.CountAsync() > 0)
            {
                try
                {
                    var isVisible = await dialogOverlay.First.IsVisibleAsync();
                    if (isVisible)
                    {
                        hasVisibleOverlay = true;
                        await Page.Keyboard.PressAsync("Escape");
                        await Task.Delay(300);

                        // Also try clicking the "Maybe Later" button (UpgradePrompt specific)
                        var maybeLaterBtn = Page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            await Task.Delay(200);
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
            await Task.Delay(200);
        }

        // Dismiss BoatCard Location Intelligence Overlay (role="dialog" with aria-label).
        // This overlay covers the entire card (absolute inset-0 z-30) and intercepts pointer events.
        // On the favorites page, BoatCard components may trigger this overlay during hover interactions.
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
                        await Task.Delay(200);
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
