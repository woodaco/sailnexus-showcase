using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the boat detail page
/// </summary>
public class BoatDetailPage : BasePage
{
    public override string Path => "/app/boat-listings/{id}";

    private readonly int? _boatId;

    public BoatDetailPage(IPage page, string baseUrl, int? boatId = null) : base(page, baseUrl)
    {
        _boatId = boatId;
    }

    // Element locators - Using real data-testid from frontend
    // IMPORTANT: Use .First to avoid strict mode violations during SvelteKit client-side
    // navigation. BoatCard components also use data-testid='boat-title', so during page
    // transitions both the listings page cards and the detail page title may coexist in the DOM.
    private ILocator BoatTitle => Page.Locator("[data-testid='boat-title']").First;
    private ILocator BoatPrice => Page.Locator("[data-testid='boat-price']").First;
    private ILocator BoatLocation => Page.Locator("[data-testid='boat-location']").First;

    // Extract make/model from title (frontend doesn't have separate testids for these)
    private ILocator BoatMake => Page.Locator("[data-testid='boat-title']").First;
    private ILocator BoatModel => Page.Locator("[data-testid='boat-title']").First;

    // Specifications are in a section with data-testid
    private ILocator BoatYear => Page.Locator("[data-testid='specifications'] >> text=/Year/i >> xpath=following-sibling::*[1]");
    private ILocator BoatLength => Page.Locator("[data-testid='specifications'] >> text=/Length Overall|LOA/i >> xpath=following-sibling::*[1]");

    // Use .First in case page has multiple matching elements
    private ILocator FavoriteButton => Page.Locator("[data-testid='favorite-button']").First;
    // Detail page compare button uses 'detail-compare-button' to avoid strict mode violations
    // when BoatCard components with 'compare-button' testid are also present on the page.
    private ILocator CompareButton => Page.Locator("[data-testid='detail-compare-button']");
    private ILocator ContactSellerButton => Page.Locator("[data-testid='contact-seller']");
    private ILocator ShareButton => Page.Locator("[data-testid='share-button']");
    private ILocator PrintButton => Page.Locator("[data-testid='print-button']");

    private ILocator ImageGallery => Page.Locator("[data-testid='image-gallery']");
    private ILocator MainImage => Page.Locator("[data-testid='image-gallery'] img").First;
    // ImageGallery.svelte uses .thumbnail CSS class on thumbnail buttons
    private ILocator ThumbnailImages => Page.Locator("[data-testid='image-gallery'] .thumbnail img, [data-testid='image-gallery'] button.thumbnail img");
    // ImageGallery.svelte uses data-testid="next-image" and data-testid="prev-image" with inline SVGs
    private ILocator NextImageButton => Page.Locator("[data-testid='next-image'], [data-testid='image-gallery'] button[aria-label*='Next']");
    private ILocator PreviousImageButton => Page.Locator("[data-testid='prev-image'], [data-testid='image-gallery'] button[aria-label*='Previous']");

    private ILocator SpecificationsList => Page.Locator("[data-testid='specifications']");
    private ILocator DescriptionSection => Page.Locator("[data-testid='description']");
    private ILocator SimilarBoatsSection => Page.Locator("[data-testid='similar-boats']");
    private ILocator PriceHistorySection => Page.Locator("[data-testid='price-history']");

    private ILocator BackButton => Page.Locator("[data-testid='back-button']");
    // The boat detail page surfaces price-alert creation through the WatchButton
    // component's target-editor popover (chevron next to "Watch"). There is no
    // standalone "create-alert-btn" on this page — the watch-target-toggle IS the
    // affordance that opens the price alert form.
    private ILocator CreateAlertButton => Page.Locator("[data-testid='watch-target-toggle']");
    private ILocator PriceAlertForm => Page.Locator("[data-testid='watch-target-editor']");

    /// <summary>
    /// Navigates to a specific boat's detail page
    /// </summary>
    public async Task NavigateToBoatAsync(int boatId)
    {
        await Page.GotoAsync($"{BaseUrl}/app/boat-listings/{boatId}", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitForPageLoadAsync();

        // Wait for boat title to confirm the detail page data has loaded
        try
        {
            await BoatTitle.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Title may not appear for invalid/deleted boats
        }
    }

    /// <summary>
    /// Gets the boat title
    /// </summary>
    public async Task<string?> GetTitleAsync()
    {
        return await GetTextContentAsync(BoatTitle);
    }

    /// <summary>
    /// Gets the boat price
    /// </summary>
    public async Task<string?> GetPriceAsync()
    {
        return await GetTextContentAsync(BoatPrice);
    }

    /// <summary>
    /// Gets the boat make - extracted from title (e.g., "2020 Beneteau Oceanis 40.1")
    /// </summary>
    public async Task<string?> GetMakeAsync()
    {
        var title = await GetTextContentAsync(BoatMake);
        if (string.IsNullOrEmpty(title)) return null;

        // Title format: "YEAR MAKE MODEL" - extract middle part
        var parts = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? parts[1] : null;
    }

    /// <summary>
    /// Gets the boat model - extracted from title
    /// </summary>
    public async Task<string?> GetModelAsync()
    {
        var title = await GetTextContentAsync(BoatModel);
        if (string.IsNullOrEmpty(title)) return null;

        // Title format: "YEAR MAKE MODEL..." - extract from 3rd word onward
        var parts = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 2 ? string.Join(" ", parts.Skip(2)) : null;
    }

    /// <summary>
    /// Gets the boat year
    /// </summary>
    public async Task<int?> GetYearAsync()
    {
        var yearText = await GetTextContentAsync(BoatYear);
        if (int.TryParse(yearText, out var year))
        {
            return year;
        }
        return null;
    }

    /// <summary>
    /// Gets the boat length
    /// </summary>
    public async Task<string?> GetLengthAsync()
    {
        return await GetTextContentAsync(BoatLength);
    }

    /// <summary>
    /// Gets the boat location
    /// </summary>
    public async Task<string?> GetLocationAsync()
    {
        return await GetTextContentAsync(BoatLocation);
    }

    /// <summary>
    /// Clicks the favorite button and waits for the API response.
    /// The detail page button text changes from "Save" to "Saved" (or vice versa)
    /// and the class changes to include "sunset" colors when favorited.
    /// Does NOT dismiss the resulting toast -- callers that need to assert on the toast
    /// should not have their toasts removed prematurely.
    /// </summary>
    public async Task ToggleFavoriteAsync()
    {
        // Ensure boat data has loaded (the favorite button only renders in {:else if boat})
        await WaitForBoatDataLoadedAsync();
        // Scroll the favorite button into view and wait for it to be visible.
        // The button is in the header action bar which may be off-screen if
        // previous test steps scrolled down.
        await FavoriteButton.ScrollIntoViewIfNeededAsync();
        await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for the favorites API response to complete before reading the button state.
        // After a full page navigation (GotoAsync), the Svelte app reinitializes and
        // boatStore.loadFavorites() fires asynchronously from $effect. Until the GET
        // /api/dashboard/favorites response arrives and Svelte propagates the derived
        // isFavorite, the button text shows "Save" (unfavorited) even if the boat IS
        // favorited. Reading wasFavorite too early causes toggleFavorite to POST (add)
        // instead of DELETE (remove), leaving the button in the wrong state.
        // Wait for the favorites API response, then wait for the button to become visible
        // (confirms Svelte rendered the current favorite state from the API result).
        try
        {
            await Page.WaitForResponseAsync(
                resp => (resp.Url.Contains("/api/dashboard/favorites") || resp.Url.Contains("/api/favorites")) && resp.Status == 200,
                new PageWaitForResponseOptions { Timeout = 10000 });
            await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Favorites API response may have already arrived before we started waiting.
            // Fall through; the button state may already be correct.
        }

        // Capture current state before clicking
        var wasFavorite = await IsFavoriteAsync();

        // Use WaitForResponseAsync to intercept the favorite API call completion.
        // The frontend calls POST (add) or DELETE (remove) /api/listings/{id}/favorite.
        // We start listening BEFORE clicking so we don't miss the response.
        var responseTask = Page.WaitForResponseAsync(
            response => response.Url.Contains("/api/listings/") &&
                        response.Url.Contains("/favorite") &&
                        (response.Request.Method == "POST" || response.Request.Method == "DELETE"),
            new PageWaitForResponseOptions { Timeout = 15000 }
        );

        await FavoriteButton.ClickAsync();

        // Wait for the API response to complete
        try
        {
            await responseTask;
        }
        catch (TimeoutException)
        {
            // API call may have completed before we started waiting, or
            // the mock may not be installed (e.g., Boat Details feature uses its own mocks).
            // Continue and check the button state change instead.
        }

        // Wait for the button state to change (confirms Svelte reactivity propagated).
        // The button transitions between aria-pressed="true"/"false" or acquires/loses
        // the "bg-sunset-50" / "text-sunset-500" classes when favorited state flips.
        // Use Expect auto-retry so we don't need a manual polling loop.
        if (wasFavorite)
        {
            // Was favorited → now should be unfavorited: aria-pressed gone or false, no sunset classes
            await Assertions.Expect(FavoriteButton)
                .Not.ToHaveAttributeAsync("aria-pressed", "true", new LocatorAssertionsToHaveAttributeOptions { Timeout = 10000 });
        }
        else
        {
            // Was unfavorited → now should be favorited: aria-pressed="true" or sunset class present
            await Assertions.Expect(FavoriteButton)
                .ToHaveAttributeAsync("aria-pressed", "true", new LocatorAssertionsToHaveAttributeOptions { Timeout = 10000 });
        }

        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if boat is marked as favorite
    /// </summary>
    public async Task<bool> IsFavoriteAsync()
    {
        var ariaPressed = await FavoriteButton.GetAttributeAsync("aria-pressed");
        var dataActive = await FavoriteButton.GetAttributeAsync("data-active");
        var className = await FavoriteButton.GetAttributeAsync("class") ?? "";

        // The frontend detail page uses sunset-500 classes when favorited
        // e.g., class="text-sunset-500 border-sunset-300 bg-sunset-50"
        // Also check for the button text content "Saved" vs "Save"
        var textContent = await FavoriteButton.TextContentAsync() ?? "";

        // Avoid raw "active" / "sunset" matches — Tailwind pseudo-class prefixes
        // ("active:scale-...") and sunset tokens can appear independently of
        // favorited state; match only the explicit favorited-state utilities.
        return ariaPressed == "true" ||
               dataActive == "true" ||
               className.Contains("bg-sunset-50") ||
               className.Contains("text-sunset-500") ||
               className.Contains("favorited") ||
               textContent.Contains("Saved", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Clicks the compare button.
    /// Waits for the boat data to load first (the button only renders inside the
    /// {:else if boat} block), then waits for the button to become visible.
    /// </summary>
    public async Task AddToCompareAsync()
    {
        // First, ensure the boat detail page has fully loaded its data.
        // The action buttons (compare, favorite, alert) only render inside the
        // {:else if boat} conditional block. If boat data hasn't loaded yet,
        // these buttons won't be in the DOM at all.
        await WaitForBoatDataLoadedAsync();
        // The compare button is in the header action bar. If previous steps scrolled
        // down to view other sections, scroll the title into view first to ensure
        // the header action bar is accessible.
        try
        {
            await BoatTitle.ScrollIntoViewIfNeededAsync();
        }
        catch
        {
            // Title may not be visible yet; continue to wait for the button
        }

        await CompareButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 10000
        });
        await CompareButton.ScrollIntoViewIfNeededAsync();
        await CompareButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await CompareButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the contact seller button
    /// </summary>
    public async Task ClickContactSellerAsync()
    {
        // Contact seller button is in the sidebar broker info card,
        // may need scrolling into view
        await ContactSellerButton.ScrollIntoViewIfNeededAsync();
        await ContactSellerButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Clicks the share button.
    /// Waits for the boat data to load first (the button only renders inside the
    /// {:else if boat} block), dismisses any blocking overlays, and scrolls to
    /// the header action bar before clicking.
    /// </summary>
    public async Task ClickShareAsync()
    {
        // Ensure boat data has loaded (the share button only renders in {:else if boat})
        await WaitForBoatDataLoadedAsync();
        // The share button is in the header action bar. If previous steps scrolled
        // down to view other sections, scroll the title into view first to ensure
        // the header action bar is accessible.
        try
        {
            await BoatTitle.ScrollIntoViewIfNeededAsync();
        }
        catch
        {
            // Title may not be visible yet; continue to wait for the button
        }

        await ShareButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 10000
        });
        await ShareButton.ScrollIntoViewIfNeededAsync();
        await ShareButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await ShareButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Gets the number of images in the gallery
    /// </summary>
    public async Task<int> GetImageCountAsync()
    {
        return await ThumbnailImages.CountAsync();
    }

    /// <summary>
    /// Navigates to the next image in the gallery
    /// </summary>
    public async Task NextImageAsync()
    {
        if (await NextImageButton.CountAsync() > 0)
        {
            await NextImageButton.First.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Navigates to the previous image in the gallery
    /// </summary>
    public async Task PreviousImageAsync()
    {
        if (await PreviousImageButton.CountAsync() > 0)
        {
            await PreviousImageButton.First.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clicks a specific thumbnail to view that image
    /// </summary>
    public async Task ClickThumbnailAsync(int index)
    {
        var count = await ThumbnailImages.CountAsync();
        if (count > index)
        {
            await ThumbnailImages.Nth(index).ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets all specification key-value pairs
    /// Frontend uses flex layout with labels and values in divs, not dt/dd
    /// </summary>
    public async Task<Dictionary<string, string>> GetSpecificationsAsync()
    {
        var specs = new Dictionary<string, string>();

        // Frontend uses: <div class="flex justify-between py-2 border-b ..."><span>Label</span><span>Value</span></div>
        var specRows = SpecificationsList.Locator("div.flex.justify-between, .flex.justify-between");
        var count = await specRows.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var row = specRows.Nth(i);
            var spans = row.Locator("span");

            if (await spans.CountAsync() >= 2)
            {
                var key = await spans.First.TextContentAsync();
                var value = await spans.Last.TextContentAsync();

                if (!string.IsNullOrEmpty(key))
                {
                    specs[key.Trim()] = value?.Trim() ?? string.Empty;
                }
            }
        }

        return specs;
    }

    /// <summary>
    /// Gets the boat description text
    /// </summary>
    public async Task<string?> GetDescriptionAsync()
    {
        return await GetTextContentAsync(DescriptionSection);
    }

    /// <summary>
    /// Checks if similar boats section is visible
    /// </summary>
    public async Task<bool> HasSimilarBoatsAsync()
    {
        // Similar boats are loaded asynchronously after the main boat data,
        // so we need a longer timeout to wait for the API call to complete
        return await IsVisibleAsync(SimilarBoatsSection, timeout: 15000);
    }

    /// <summary>
    /// Gets the count of similar boats
    /// </summary>
    public async Task<int> GetSimilarBoatsCountAsync()
    {
        if (!await HasSimilarBoatsAsync()) return 0;

        // Similar boats in the frontend are rendered as <a> links wrapping Card components
        var cards = SimilarBoatsSection.Locator("a.group, a[href*='boat-listings']");
        return await cards.CountAsync();
    }

    /// <summary>
    /// Clicks the back button to return to listings.
    /// Uses NoWaitAfter because the back button is an &lt;a&gt; tag and SvelteKit
    /// handles the navigation via history.pushState() which does not fire the
    /// browser Load event that Playwright waits for by default.
    /// </summary>
    public async Task GoBackToListingsAsync()
    {
        await BackButton.ScrollIntoViewIfNeededAsync();
        await BackButton.ClickAsync(new LocatorClickOptions { NoWaitAfter = true });
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Clicks create price alert button.
    /// The button is in the header action bar at the top of the page, which may need
    /// scrolling back into view if previous test steps scrolled down to view other sections
    /// (e.g., price history, similar boats). The boat detail page loads data asynchronously
    /// so the button may take time to appear.
    /// </summary>
    public async Task ClickCreateAlertAsync()
    {
        // Ensure the boat detail page data has loaded (buttons only render in {:else if boat})
        await WaitForBoatDataLoadedAsync();

        // Dismiss any blocking overlays (toasts, dialogs) that might intercept the click
        // The Create Alert button is in the header action bar at the top of the page.
        // Scroll the page to top first to ensure the header is visible, since previous
        // test steps may have scrolled down to view other sections.
        try
        {
            await BoatTitle.ScrollIntoViewIfNeededAsync();
        }
        catch
        {
            // Title might not be scrollable; continue
        }
        await WaitForSvelteAsync();

        // Wait for the Create Alert button to be attached to the DOM first (it renders
        // after the {:else if boat} conditional block resolves with boat data)
        await CreateAlertButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 10000
        });

        // Now scroll the button into view and wait for it to be visible
        await CreateAlertButton.ScrollIntoViewIfNeededAsync();
        await CreateAlertButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        await CreateAlertButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Waits for the boat detail page data to be fully loaded.
    /// The detail page has three states:
    ///   1. loading=true: Shows a LoadingSpinner
    ///   2. loading=false, boat!=null: Shows the full detail page with action buttons
    ///   3. loading=false, boat=null: Shows nothing (API error)
    /// This method waits for state 2 by watching for the boat title to appear,
    /// which confirms the {:else if boat} block has rendered.
    /// </summary>
    private async Task WaitForBoatDataLoadedAsync()
    {
        // First, wait for any loading spinner to disappear
        try
        {
            var loadingSpinner = Page.Locator("[data-testid='loading'], .animate-spin");
            if (await loadingSpinner.CountAsync() > 0 && await loadingSpinner.First.IsVisibleAsync())
            {
                await loadingSpinner.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 15000
                });
            }
        }
        catch (TimeoutException)
        {
            // Loading may have already finished
        }

        // Wait for the boat title to be visible - this confirms the boat data loaded
        // and the {:else if boat} block rendered (which contains all action buttons)
        await BoatTitle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        // Brief wait for Svelte reactivity to settle after data loads
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Verifies the page is loaded for a specific boat
    /// </summary>
    public async Task<bool> IsLoadedAsync()
    {
        try
        {
            await BoatTitle.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
            return true;
        }
        catch
        {
            return false;
        }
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
                        // Wait for the dialog overlay to disappear rather than using a blind delay
                        try
                        {
                            await dialogOverlay.First.WaitForAsync(new LocatorWaitForOptions
                            {
                                State = WaitForSelectorState.Hidden,
                                Timeout = 3000
                            });
                        }
                        catch (TimeoutException)
                        {
                            // Dialog may not respond to Escape; try the explicit close button
                        }

                        // Also try clicking the "Maybe Later" button (UpgradePrompt specific)
                        var maybeLaterBtn = Page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            try
                            {
                                await maybeLaterBtn.WaitForAsync(new LocatorWaitForOptions
                                {
                                    State = WaitForSelectorState.Hidden,
                                    Timeout = 3000
                                });
                            }
                            catch (TimeoutException)
                            {
                                // Button may have already disappeared
                            }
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
            // Wait for all toast dismiss buttons to disappear (toasts have been clicked)
            try
            {
                await dismissButtons.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 3000
                });
            }
            catch (TimeoutException)
            {
                // Toasts may have already been removed from the DOM
            }
        }

        // Dismiss BoatCard Location Intelligence Overlay (role="dialog" with aria-label).
        // This overlay covers the entire card (absolute inset-0 z-30) and intercepts pointer events.
        // On the detail page, this overlay may appear if the page includes BoatCard components
        // (e.g., in the similar boats section). Clicking the overlay closes it.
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
                        try
                        {
                            await locationOverlay.Nth(i).WaitForAsync(new LocatorWaitForOptions
                            {
                                State = WaitForSelectorState.Hidden,
                                Timeout = 3000
                            });
                        }
                        catch (TimeoutException)
                        {
                            // Overlay may have already closed
                        }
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
