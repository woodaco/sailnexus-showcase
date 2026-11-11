using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for a boat card in listings
/// </summary>
public class BoatCardComponent
{
    private readonly ILocator _root;

    public BoatCardComponent(ILocator root)
    {
        _root = root;
    }

    // Element locators relative to the card - using real data-testid from BoatCard.svelte
    private ILocator Title => _root.Locator("[data-testid='boat-title']");
    // Use boat-price-value (the inner element with just the price text) to avoid
    // picking up the price-per-foot sub-element which makes parsing fail.
    private ILocator Price => _root.Locator("[data-testid='boat-price-value']");
    private ILocator Image => _root.Locator("[data-testid='boat-image']");
    private ILocator Location => _root.Locator("[data-testid='boat-location']");

    // Make/Model/Year/Length are not separate elements in the frontend - they're in the title or specs
    private ILocator Make => _root.Locator("[data-testid='boat-title']");
    private ILocator Model => _root.Locator("[data-testid='boat-title']");
    private ILocator Year => _root.Locator("[data-testid='boat-title']");
    private ILocator Length => _root.Locator("[data-testid='boat-title']");

    // Use .First to avoid strict mode violation - BoatCard has two favorite buttons
    private ILocator FavoriteButton => _root.Locator("[data-testid='favorite-button']").First;
    // Use exact-match selectors so [data-testid='compare-button'] does NOT also
    // match the always-visible [data-testid='compare-button-bottom'] variant.
    // Playwright's attribute selector with quotes is exact-match by default.
    private ILocator CompareButtonHover => _root.GetByTestId("compare-button");
    private ILocator CompareButtonBottom => _root.GetByTestId("compare-button-bottom");
    private ILocator QuickViewButton => _root.Locator("[data-testid='quick-view']");
    private ILocator ViewDetailsLink => _root.Locator("[data-testid='view-details']");

    /// <summary>
    /// Gets the boat title
    /// </summary>
    public async Task<string?> GetTitleAsync()
    {
        return await Title.TextContentAsync();
    }

    /// <summary>
    /// Gets the boat price text.
    /// Waits briefly for the price element to be present in the DOM before reading.
    /// The BoatCard always renders a boat-price-value element, but during Svelte
    /// transitions (scale/fade) or re-renders, it may briefly be absent.
    /// </summary>
    public async Task<string?> GetPriceTextAsync()
    {
        // Wait for the price element to exist within the card (up to 5 seconds).
        // This handles the case where Svelte is still rendering the card content
        // (e.g., during scale transition with staggered delay).
        try
        {
            await Price.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Element may not exist in this card variant
            return null;
        }

        return await Price.TextContentAsync();
    }

    /// <summary>
    /// Gets the boat price as decimal (parsed from text)
    /// </summary>
    public async Task<decimal?> GetPriceAsync()
    {
        var priceText = await GetPriceTextAsync();
        if (string.IsNullOrEmpty(priceText)) return null;

        // Handle non-numeric price text BEFORE stripping symbols.
        // The BoatCard uses formatPrice() from $lib/types/boat.ts which returns:
        //   "N/A" for null/undefined prices, "$0" for zero, "$1,234" for valid prices.
        // Other formatPrice variants (e.g. $lib/utils/boat.ts) may return
        //   "Price on request" for zero. We handle all variants defensively.
        var trimmed = priceText.Trim();
        if (trimmed.Equals("N/A", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("request", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("contact", StringComparison.OrdinalIgnoreCase) ||
            trimmed.Contains("call", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        // Remove currency symbols and commas
        var cleanPrice = trimmed.Replace("$", "").Replace(",", "").Replace(" ", "");

        if (decimal.TryParse(cleanPrice, out var price))
        {
            return price;
        }

        return null;
    }

    /// <summary>
    /// Gets the boat make - extracted from title
    /// </summary>
    public async Task<string?> GetMakeAsync()
    {
        var title = await Make.TextContentAsync();
        if (string.IsNullOrEmpty(title)) return null;

        // Title format: "YEAR MAKE MODEL"
        var parts = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 1 ? parts[1] : null;
    }

    /// <summary>
    /// Gets the boat model - extracted from title
    /// </summary>
    public async Task<string?> GetModelAsync()
    {
        var title = await Model.TextContentAsync();
        if (string.IsNullOrEmpty(title)) return null;

        // Title format: "YEAR MAKE MODEL..."
        var parts = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 2 ? string.Join(" ", parts.Skip(2)) : null;
    }

    /// <summary>
    /// Gets the boat year - extracted from title
    /// </summary>
    public async Task<int?> GetYearAsync()
    {
        var title = await Year.TextContentAsync();
        if (string.IsNullOrEmpty(title)) return null;

        // Year is the first word in the title
        var parts = title.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length > 0 && int.TryParse(parts[0], out var year))
        {
            return year;
        }
        return null;
    }

    /// <summary>
    /// Gets the boat length - may be in specs or metadata
    /// </summary>
    public async Task<string?> GetLengthAsync()
    {
        // Try to find length in the card (may be in badges or metadata)
        var lengthLocator = _root.Locator("text=/\\d+'|\\d+ft/i").First;
        if (await lengthLocator.CountAsync() > 0)
        {
            return await lengthLocator.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets the boat location
    /// </summary>
    public async Task<string?> GetLocationAsync()
    {
        return await Location.TextContentAsync();
    }

    /// <summary>
    /// Gets the image source URL
    /// </summary>
    public async Task<string?> GetImageSourceAsync()
    {
        return await Image.GetAttributeAsync("src");
    }

    /// <summary>
    /// Clicks on the card to view details
    /// </summary>
    public async Task ClickAsync()
    {
        // Try clicking the view details link first, then the card itself
        if (await ViewDetailsLink.CountAsync() > 0)
        {
            await ViewDetailsLink.ClickAsync();
        }
        else
        {
            await _root.ClickAsync();
        }
    }

    /// <summary>
    /// Adds the boat to favorites.
    /// Hovers the card to reveal the hover overlay, then clicks the heart button.
    /// Uses WaitForResponseAsync to confirm the API round-trip completed, then
    /// waits for the button's visual state to change (title flips to "Remove from favorites").
    /// </summary>
    public async Task AddToFavoritesAsync()
    {
        // Scroll the card into view before hovering to prevent off-screen hover failures
        await _root.ScrollIntoViewIfNeededAsync();

        // Hover the card to reveal the hover overlay where the favorite button is.
        // WaitForAsync(Visible) below auto-retries until the button is fully visible
        // after the CSS duration-300 transition completes — no arbitrary delay needed.
        await _root.HoverAsync();

        // Wait for the favorite button to become visible after the hover overlay animates in.
        // This ensures the button is fully opaque and in its final position.
        try
        {
            await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Button may already be visible (e.g., list view where it's always shown).
            // Re-hover and let WaitForAsync retry on its own.
            await _root.HoverAsync();
            await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }

        // Start listening for the favorite API response BEFORE clicking.
        // The frontend calls POST /api/listings/{id}/favorite to add.
        var page = _root.Page;
        var responseTask = page.WaitForResponseAsync(
            response => response.Url.Contains("/api/listings/") &&
                        response.Url.Contains("/favorite") &&
                        response.Request.Method == "POST",
            new PageWaitForResponseOptions { Timeout = 15000 }
        );

        await FavoriteButton.ClickAsync();

        // Wait for the API response to confirm the favorite was added
        try
        {
            await responseTask;
        }
        catch (TimeoutException)
        {
            // API mock may not be installed yet, or response was very fast.
            // Fall through to state check.
        }

        // Wait for the favorite state to actually change.
        // The BoatCard.svelte button title flips to "Remove from favorites" when favorited,
        // and the class gains "bg-coral-500". Playwright auto-retries this assertion.
        await WaitForFavoriteStateAsync(true, timeoutMs: 10000);

        // Wait for the "Remove from favorites" title attribute so Svelte reactivity has
        // propagated across all components before the caller proceeds.
        await Assertions.Expect(FavoriteButton).ToHaveAttributeAsync(
            "title", new System.Text.RegularExpressions.Regex("Remove from favorites", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });
    }

    /// <summary>
    /// Removes the boat from favorites.
    /// Hovers the card to reveal the hover overlay, then clicks the heart button.
    /// Uses WaitForResponseAsync to confirm the API round-trip completed, then
    /// waits for the button's visual state to change (title flips to "Add to favorites").
    /// </summary>
    public async Task RemoveFromFavoritesAsync()
    {
        // Scroll the card into view before hovering to prevent off-screen hover failures
        await _root.ScrollIntoViewIfNeededAsync();

        // Hover the card to reveal the hover overlay where the favorite button is.
        // WaitForAsync(Visible) below auto-retries until the button is fully visible
        // after the CSS duration-300 transition completes — no arbitrary delay needed.
        await _root.HoverAsync();

        // Wait for the favorite button to become visible after the hover overlay animates in.
        try
        {
            await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Button may already be visible (e.g., list view). Re-hover and let WaitForAsync retry.
            await _root.HoverAsync();
            await FavoriteButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }

        // Start listening for the favorite API response BEFORE clicking.
        // The frontend calls DELETE /api/listings/{id}/favorite to remove.
        var page = _root.Page;
        var responseTask = page.WaitForResponseAsync(
            response => response.Url.Contains("/api/listings/") &&
                        response.Url.Contains("/favorite") &&
                        response.Request.Method == "DELETE",
            new PageWaitForResponseOptions { Timeout = 15000 }
        );

        await FavoriteButton.ClickAsync();

        // Wait for the API response to confirm the favorite was removed
        try
        {
            await responseTask;
        }
        catch (TimeoutException)
        {
            // API mock may not be installed yet, or response was very fast.
            // Fall through to state check.
        }

        // Wait for the favorite state to actually change.
        // The BoatCard.svelte button title flips to "Add to favorites" when unfavorited,
        // and the class loses "bg-coral-500". Playwright auto-retries this assertion.
        await WaitForFavoriteStateAsync(false, timeoutMs: 10000);

        // Wait for the "Add to favorites" title attribute so Svelte reactivity has
        // propagated across all components before the caller proceeds.
        await Assertions.Expect(FavoriteButton).ToHaveAttributeAsync(
            "title", new System.Text.RegularExpressions.Regex("Add to favorites", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });
    }

    /// <summary>
    /// Checks if the boat is favorited.
    /// The BoatCard.svelte uses different indicators depending on view mode:
    /// - Grid view hover overlay: class contains "bg-coral-500" when favorited
    /// - List view actions: class contains "bg-coral-500" when favorited
    /// - Both: title="Remove from favorites" when favorited
    /// - Detail page: text content "Saved" when favorited, class contains "sunset"
    /// </summary>
    public async Task<bool> IsFavoritedAsync()
    {
        // Check ALL favorite buttons on the card, not just the first one.
        // The grid view has one in the hover overlay and the list view has one in the actions.
        var allFavoriteButtons = _root.Locator("[data-testid='favorite-button']");
        var buttonCount = await allFavoriteButtons.CountAsync();

        for (var i = 0; i < buttonCount; i++)
        {
            var button = allFavoriteButtons.Nth(i);
            var ariaPressed = await button.GetAttributeAsync("aria-pressed");
            var dataActive = await button.GetAttributeAsync("data-active");
            var className = await button.GetAttributeAsync("class") ?? "";
            var title = await button.GetAttributeAsync("title") ?? "";
            var textContent = await button.TextContentAsync() ?? "";

            // NOTE: do NOT match raw "active" / "coral" / "sunset" / "filled" —
            // BoatCard buttons carry Tailwind pseudo-class utilities like
            // "active:scale-75" and ring/border colors like "ring-coral-300"
            // independently of favorite state, which produced false positives
            // (skipping Add) and silently broke "Remove favorite" scenarios.
            // Match only on tokens the favorited template actually emits.
            if (ariaPressed == "true" ||
                dataActive == "true" ||
                className.Contains("favorited") ||
                className.Contains("bg-coral-500") ||
                className.Contains("bg-sunset-50") ||
                className.Contains("text-sunset-500") ||
                title.Contains("Remove from favorites", StringComparison.OrdinalIgnoreCase) ||
                textContent.Contains("Saved", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Waits for the favorite state to change to the expected value using Playwright
    /// auto-retry assertions instead of a manual polling loop.
    /// Useful after clicking the favorite button, since the state update requires
    /// an API round trip before the UI reflects the change.
    /// </summary>
    public async Task<bool> WaitForFavoriteStateAsync(bool expectedState, int timeoutMs = 15000)
    {
        // Use Playwright's built-in auto-retry on the title attribute, which is the
        // single reliable indicator that Svelte has committed the new favorite state.
        // This replaces the manual deadline/poll/Task.Delay(500) loop.
        var allFavoriteButtons = _root.Locator("[data-testid='favorite-button']");
        var expectedTitlePattern = expectedState
            ? new System.Text.RegularExpressions.Regex("Remove from favorites", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
            : new System.Text.RegularExpressions.Regex("Add to favorites", System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        try
        {
            await Assertions.Expect(allFavoriteButtons.First).ToHaveAttributeAsync(
                "title", expectedTitlePattern,
                new LocatorAssertionsToHaveAttributeOptions { Timeout = timeoutMs });
            return true;
        }
        catch (TimeoutException)
        {
            // Fall back to reading the current state
            return await IsFavoritedAsync() == expectedState;
        }
    }

    /// <summary>
    /// Adds the boat to comparison.
    /// Prefers the always-visible bottom button; falls back to hover overlay button.
    /// </summary>
    public async Task AddToCompareAsync()
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                // Use the always-visible bottom compare button (grid view).
                // The sticky comparison bar (fixed bottom-0, z-50) that appears
                // after the first add overlays the lower portion of the viewport
                // and intercepts pointer events on the bottom compare button
                // (z-20). Strategy: scroll the target button into the upper
                // half of the viewport — above the comparison bar — then do a
                // normal click. Scroll uses block:'center' to position the
                // button away from both the page header and the comparison bar.
                if (await CompareButtonBottom.CountAsync() > 0)
                {
                    await CompareButtonBottom.EvaluateAsync(
                        "el => el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'instant' })");
                    await Task.Delay(150);
                    await CompareButtonBottom.ClickAsync(new LocatorClickOptions { Timeout = 5000 });
                    return;
                }

                // Fall back to the hover overlay button (need to hover first).
                if (await CompareButtonHover.CountAsync() > 0)
                {
                    await _root.EvaluateAsync(
                        "el => el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'instant' })");
                    await _root.HoverAsync();
                    await CompareButtonHover.WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 3000
                    });
                    await CompareButtonHover.ClickAsync(new LocatorClickOptions { Timeout = 5000 });
                    return;
                }

                // Last resort: prefer the always-visible bottom button by exact testid
                // to avoid accidentally targeting the hover-only opacity-0 variant.
                var anyCompare = _root.GetByTestId("compare-button-bottom").First;
                await anyCompare.EvaluateAsync(
                    "el => el.scrollIntoView({ block: 'center', inline: 'nearest', behavior: 'instant' })");
                await anyCompare.ClickAsync(new LocatorClickOptions { Timeout = 5000 });
                return;
            }
            catch (TimeoutException) when (attempt < 2)
            {
                // Click was blocked by a dialog. Dismiss overlays and wait for the
                // compare button to be stable before retrying.
                await DismissBlockingOverlaysAsync();
                await CompareButtonBottom.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 3000
                });
            }
        }
    }

    /// <summary>
    /// Checks if the boat is selected for comparison.
    /// Checks both the bottom button and hover overlay button for aria-pressed state.
    /// </summary>
    public async Task<bool> IsSelectedForCompareAsync()
    {
        // Check the always-visible bottom button first
        if (await CompareButtonBottom.CountAsync() > 0)
        {
            var ariaPressed = await CompareButtonBottom.GetAttributeAsync("aria-pressed");
            if (ariaPressed == "true") return true;
        }

        // Check the hover overlay button
        if (await CompareButtonHover.CountAsync() > 0)
        {
            var ariaPressed = await CompareButtonHover.GetAttributeAsync("aria-pressed");
            if (ariaPressed == "true") return true;
        }

        return false;
    }

    /// <summary>
    /// Opens quick view modal
    /// </summary>
    public async Task OpenQuickViewAsync()
    {
        if (await QuickViewButton.CountAsync() > 0)
        {
            await QuickViewButton.ClickAsync();
        }
    }

    /// <summary>
    /// Hovers over the card
    /// </summary>
    public async Task HoverAsync()
    {
        await _root.HoverAsync();
    }

    /// <summary>
    /// Checks if the card is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await _root.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the boat ID from the card (if available in data attribute or link)
    /// </summary>
    public async Task<int?> GetBoatIdAsync()
    {
        // Try data attribute first
        var dataId = await _root.GetAttributeAsync("data-boat-id");
        if (!string.IsNullOrEmpty(dataId) && int.TryParse(dataId, out var id))
        {
            return id;
        }

        // Try to extract from link href
        if (await ViewDetailsLink.CountAsync() > 0)
        {
            var href = await ViewDetailsLink.GetAttributeAsync("href");
            if (!string.IsNullOrEmpty(href))
            {
                var match = System.Text.RegularExpressions.Regex.Match(href, @"/boat-listings/(\d+)");
                if (match.Success && int.TryParse(match.Groups[1].Value, out var boatId))
                {
                    return boatId;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// Dismisses any open modal dialog overlays and notification toasts that might block clicks.
    /// bits-ui Dialog.Overlay and alert dialogs can intercept pointer events.
    /// Uses only Playwright locator-based actions to avoid CSP unsafe-eval violations.
    /// Targets only actual modal dialogs (bits-ui Dialog components), not inline overlays
    /// like the BoatCard location intelligence overlay which also use role="dialog".
    ///
    /// Retries up to 3 times because the UpgradePrompt dialog (triggered by 403 subscription
    /// limit responses) may reappear if the frontend processes additional API responses
    /// between dismiss attempts.
    /// </summary>
    private async Task DismissBlockingOverlaysAsync()
    {
        var page = _root.Page;

        // Retry loop: the UpgradePrompt dialog can reappear if another API 403 response
        // triggers subscriptionStore.handleLimitError() after our first Escape press.
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var dialogOverlay = page.Locator("[data-dialog-overlay], [data-slot='dialog-overlay'], [data-slot='dialog-content']");
            var hasVisibleOverlay = false;

            if (await dialogOverlay.CountAsync() > 0)
            {
                try
                {
                    var isVisible = await dialogOverlay.First.IsVisibleAsync();
                    if (isVisible)
                    {
                        hasVisibleOverlay = true;
                        await page.Keyboard.PressAsync("Escape");

                        // Wait for the overlay to become hidden rather than sleeping.
                        try
                        {
                            await dialogOverlay.First.WaitForAsync(new LocatorWaitForOptions
                            {
                                State = WaitForSelectorState.Hidden,
                                Timeout = 2000
                            });
                        }
                        catch (TimeoutException) { /* overlay may already be gone */ }

                        // Also try clicking the "Maybe Later" button (UpgradePrompt specific)
                        // which calls subscriptionStore.dismissLimitError() directly.
                        var maybeLaterBtn = page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            try
                            {
                                await maybeLaterBtn.WaitForAsync(new LocatorWaitForOptions
                                {
                                    State = WaitForSelectorState.Hidden,
                                    Timeout = 2000
                                });
                            }
                            catch (TimeoutException) { /* button may already be gone */ }
                        }
                    }
                }
                catch
                {
                    // Dialog may have already closed, continue
                }
            }

            // If no visible overlay was found, we're done
            if (!hasVisibleOverlay) break;
        }

        // Dismiss any generic role="dialog" elements (e.g. TravelOptionsModal)
        // that may not have data-dialog-overlay/data-slot attributes
        var genericDialogs = page.Locator("div[role='dialog']:not([aria-label='Location intelligence details'])");
        if (await genericDialogs.CountAsync() > 0)
        {
            try
            {
                for (var i = await genericDialogs.CountAsync() - 1; i >= 0; i--)
                {
                    var dialog = genericDialogs.Nth(i);
                    if (await dialog.IsVisibleAsync())
                    {
                        await page.Keyboard.PressAsync("Escape");

                        // Wait for the dialog to become hidden rather than sleeping.
                        try
                        {
                            await dialog.WaitForAsync(new LocatorWaitForOptions
                            {
                                State = WaitForSelectorState.Hidden,
                                Timeout = 2000
                            });
                        }
                        catch (TimeoutException)
                        {
                            // If still visible after Escape, try clicking a Close button inside it
                            try
                            {
                                if (await dialog.CountAsync() > 0 && await dialog.IsVisibleAsync())
                                {
                                    var closeBtn = dialog.Locator("button:has-text('Close'), button[aria-label='Close']").First;
                                    if (await closeBtn.CountAsync() > 0 && await closeBtn.IsVisibleAsync())
                                    {
                                        await closeBtn.ClickAsync();
                                        await closeBtn.WaitForAsync(new LocatorWaitForOptions
                                        {
                                            State = WaitForSelectorState.Hidden,
                                            Timeout = 2000
                                        });
                                    }
                                }
                            }
                            catch { /* Dialog may have been dismissed by Escape */ }
                        }
                        break;
                    }
                }
            }
            catch { /* Dialog may have already closed */ }
        }

        // Dismiss toast notifications by clicking their dismiss buttons.
        // Each NotificationToast.svelte has a dismiss button with aria-label="Dismiss notification".
        var dismissButtons = page.Locator("[data-testid='notification-toast'] button[aria-label='Dismiss notification']");
        var dismissCount = await dismissButtons.CountAsync();
        for (var i = dismissCount - 1; i >= 0; i--)
        {
            try
            {
                var btn = dismissButtons.Nth(i);
                if (await btn.IsVisibleAsync())
                {
                    await btn.ClickAsync();
                    // Wait for this toast to disappear rather than sleeping.
                    try
                    {
                        await btn.WaitForAsync(new LocatorWaitForOptions
                        {
                            State = WaitForSelectorState.Hidden,
                            Timeout = 2000
                        });
                    }
                    catch (TimeoutException) { /* toast may already be gone */ }
                }
            }
            catch
            {
                // Toast may have already been dismissed
            }
        }

        // Dismiss BoatCard Location Intelligence Overlay (role="dialog" with aria-label)
        // This overlay covers the entire card (absolute inset-0 z-30) and intercepts pointer events.
        var locationOverlay = page.Locator("div[role='dialog'][aria-label='Location intelligence details']");
        if (await locationOverlay.CountAsync() > 0)
        {
            try
            {
                for (var i = await locationOverlay.CountAsync() - 1; i >= 0; i--)
                {
                    var overlay = locationOverlay.Nth(i);
                    if (await overlay.IsVisibleAsync())
                    {
                        // Click the overlay to close it (its onclick sets showLocationDetails = false)
                        await overlay.ClickAsync();
                        // Wait for the overlay to become hidden rather than sleeping.
                        try
                        {
                            await overlay.WaitForAsync(new LocatorWaitForOptions
                            {
                                State = WaitForSelectorState.Hidden,
                                Timeout = 2000
                            });
                        }
                        catch (TimeoutException) { /* overlay may already be gone */ }
                    }
                }
            }
            catch
            {
                // Overlay may have already closed
            }
        }

        // Scroll the card into view before any hover/click interaction
        try
        {
            await _root.ScrollIntoViewIfNeededAsync();
        }
        catch
        {
            // Card may not be attached yet, continue
        }
    }
}
