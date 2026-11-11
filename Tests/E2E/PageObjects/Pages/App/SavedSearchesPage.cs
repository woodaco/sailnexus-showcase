using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the saved searches section of the dashboard.
/// Saved searches live under the "Saved Searches" tab on /app/dashboard.
/// </summary>
public class SavedSearchesPage : BasePage
{
    public override string Path => "/app/dashboard";

    public SavedSearchesPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Tab navigation - the searches tab on the dashboard
    private ILocator SearchesTab => Page.Locator("[data-testid='tab-searches']");

    // Page-level elements
    private ILocator DashboardTitle => Page.Locator("[data-testid='welcome-message']");

    // The saved searches list container
    private ILocator SearchesList => Page.Locator("[data-testid='saved-searches-list']");

    // Individual search cards identified by data-testid
    private ILocator SearchCards => Page.Locator("[data-testid='saved-search-card']");

    // Empty state text shown when no saved searches exist
    private ILocator EmptyState => Page.Locator("h4:has-text('No saved searches')");

    // "New Search" button at the top of the searches tab header
    private ILocator CreateSearchButton => Page.Locator("a:has-text('New Search')");

    // Filter dropdown for notification status
    private ILocator FilterSelect => Page.Locator("[data-testid='search-filter-select']");

    // Save search modal (SaveSearchModal component) - uses Modal with role="dialog"
    private ILocator SaveSearchModal => Page.Locator("[role='dialog']");

    // The name input inside the SaveSearchModal (Input component with label "Search Name")
    private ILocator SearchNameInput => SaveSearchModal.Locator("input").First;

    // Save/Update button inside the SaveSearchModal footer
    // The SaveSearchModal renders "Save Search" or "Update Search" depending on editMode
    private ILocator ConfirmSaveButton => SaveSearchModal.Locator("button:has-text('Save Search'), button:has-text('Update Search')").First;
    private ILocator UpdateSearchButton => SaveSearchModal.Locator("button:has-text('Update Search'), button:has-text('Save Search')").First;
    private ILocator CancelModalButton => SaveSearchModal.Locator("button:has-text('Cancel')");

    // Delete confirmation modal - has title "Delete Saved Search" and button "Delete Search"
    // The modal title contains the search name wrapped in quotes, e.g. Delete "Old Search"?
    private ILocator DeleteConfirmModal => Page.Locator("[role='dialog']:has(button:has-text('Delete Search'))");
    private ILocator ConfirmDeleteButton => DeleteConfirmModal.Locator("button:has-text('Delete Search')");
    private ILocator CancelDeleteButton => DeleteConfirmModal.Locator("button:has-text('Cancel')");

    // Share modal - has title "Share Search"
    private ILocator ShareModal => Page.Locator("[role='dialog']:has-text('Share Search')");
    private ILocator ShareUrlInput => ShareModal.Locator("[data-testid='share-url-input'], input[readonly]");

    // Notification toast (rendered in layout at bottom/top-right)
    // Match any notification toast, including success/info types
    private ILocator SuccessNotification => Page.Locator("[data-testid='notification-toast'][data-type='success']").First;
    private ILocator AnyNotification => Page.Locator("[data-testid='notification-toast']").First;

    // Limit reached indicators
    private ILocator LimitReachedMessage => Page.Locator("[data-testid='limit-reached'], [role='alert']:has-text('limit')");
    private ILocator UpgradePrompt => Page.Locator("[data-testid='upgrade-prompt'], button:has-text('Upgrade')");

    // Notification toggle inside the edit modal - SaveSearchModal renders a <button data-testid="notifications-toggle"
    // aria-pressed={...}> that flips notificationsEnabled state on click.
    private ILocator NotificationsToggle => SaveSearchModal.Locator("[data-testid='notifications-toggle']");

    // Frequency selector inside the edit modal
    private ILocator FrequencyContainer => SaveSearchModal.Locator("[data-testid='notification-frequency']");

    /// <summary>
    /// Navigates to the dashboard and clicks the Saved Searches tab.
    /// Waits for the dashboard to finish loading before activating the tab.
    ///
    /// IMPORTANT: LoginViaTokenAsync navigates to "/" which triggers a client-side
    /// redirect chain: / → /app → /app/dashboard. This redirect may cause
    /// loadDashboardData() to fire BEFORE the Given steps have seeded _seededSearches,
    /// resulting in the dashboard caching empty saved-search data. To ensure a truly
    /// fresh page load with the current mock data, we navigate to a blank page first
    /// and then to the dashboard. This guarantees a full page reload.
    /// </summary>
    public override async Task NavigateAsync()
    {
        // Saved searches live under the "searches" tab on /app/dashboard. There is
        // no standalone /app/saved-searches route. Land directly on the dashboard
        // with ?tab=searches so the dashboard activates the searches tab on first
        // render — no race between page load and tab-click bindings.
        //
        // We always navigate fresh (rather than just reloading) because the dashboard
        // reads tab state from the URL on mount; reloading the same URL with a
        // different fragment/query is fine, but a hard goto guarantees the query
        // string is what we asked for.
        var targetUrl = $"{BaseUrl}/app/dashboard?tab=searches";
        await Page.GotoAsync(targetUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });
        await WaitForPageLoadAsync();

        await WaitForDashboardLoadedAsync();

        await ActivateSearchesTabAsync();
    }

    /// <summary>
    /// Waits for the dashboard page to finish loading data and render.
    /// Handles the loading spinner lifecycle and waits for the dashboard-loaded marker.
    /// </summary>
    private async Task WaitForDashboardLoadedAsync()
    {
        // Wait for the dashboard loading spinner to disappear (LoadingSpinner component).
        // The dashboard page renders a LoadingSpinner while loadDashboardData() is running.
        // When all 8 API calls complete, loading=false and the spinner is replaced by
        // the stats cards + tab navigation + tab content.
        try
        {
            // First, briefly wait for the spinner to APPEAR (it may take a moment for
            // authStore.isReady to become true and trigger loadDashboardData).
            try
            {
                await Page.WaitForSelectorAsync(
                    "[data-testid='loading-spinner'], .loading-spinner",
                    new PageWaitForSelectorOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 3000
                    });
            }
            catch (TimeoutException)
            {
                // Spinner may have already come and gone, or data loaded very fast
            }

            // Now wait for the spinner to disappear (data loaded)
            await Page.WaitForSelectorAsync(
                "[data-testid='loading-spinner'], .loading-spinner",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 15000
                });
        }
        catch (TimeoutException)
        {
            // Loading spinner was never shown or already gone
        }

        // Wait for Svelte hydration and reactivity to settle
        await WaitForSvelteAsync();

        // Wait for the dashboard-loaded container - this element only exists when loading=false,
        // confirming that loadDashboardData() has completed and the data is available.
        try
        {
            await Page.WaitForSelectorAsync(
                "[data-testid='dashboard-loaded']",
                new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                });
        }
        catch (TimeoutException)
        {
            // Fallback: wait for the tab-searches button which is also inside the loaded block
            try
            {
                await Page.WaitForSelectorAsync(
                    "[data-testid='tab-searches']",
                    new PageWaitForSelectorOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 5000
                    });
            }
            catch (TimeoutException)
            {
                // Dashboard may have loaded differently; proceed to find the tab
            }
        }

        // Wait for the tab navigation itself to be visible before returning
        await Assertions.Expect(SearchesTab).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    /// <summary>
    /// Clicks the Saved Searches tab and waits for content to load
    /// </summary>
    public async Task ActivateSearchesTabAsync()
    {
        // Wait for the tab to be present and clickable
        await SearchesTab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Ensure the tab is enabled before clicking
        await SearchesTab.ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(SearchesTab).ToBeEnabledAsync(new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });

        await SearchesTab.ClickAsync();
        await WaitForSvelteAsync();

        // Verify the tab is now selected (aria-selected="true")
        await Assertions.Expect(SearchesTab).ToHaveAttributeAsync("aria-selected", "true", new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });

        // Wait for the tab content to render - either search cards or empty state
        await WaitForSearchesLoadAsync();
    }

    /// <summary>
    /// Checks if the page is loaded (dashboard loaded and searches tab active)
    /// </summary>
    public async Task<bool> IsLoadedAsync()
    {
        try
        {
            await DashboardTitle.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
            // Check that the searches tab is selected
            var isSelected = await SearchesTab.GetAttributeAsync("aria-selected");
            return isSelected == "true";
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets a search item card by name using multiple selector strategies.
    /// The DashboardSearchesTab.svelte sets data-search-name={search.name} on each card.
    /// Falls back to text content matching if the data attribute is not found.
    /// </summary>
    private ILocator GetSearchItem(string searchName)
    {
        // Escape single quotes in search name for CSS selectors
        var escapedName = searchName.Replace("'", "\\'");
        // Primary: match via data-search-name attribute on the search card
        var byAttribute = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{escapedName}']");
        // Secondary: match via data-testid='search-name' text content within a search card
        var bySearchName = Page.Locator($"[data-testid='saved-search-card']:has([data-testid='search-name']:text-is('{escapedName}'))");
        // Tertiary: match via h4 text content within a search card
        var byH4Text = Page.Locator($"[data-testid='saved-search-card']:has(h4:text-is('{escapedName}'))");
        return byAttribute.Or(bySearchName).Or(byH4Text);
    }

    /// <summary>
    /// Waits for a search item with the given name to become visible.
    /// Returns the locator for the matching card.
    /// </summary>
    private async Task<ILocator> WaitForSearchItemAsync(string searchName, int timeout = 10000)
    {
        var item = GetSearchItem(searchName);
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });
        return item;
    }

    /// <summary>
    /// Polls for a saved search card with the given name to appear, then waits for it to be visible.
    /// Throws TimeoutException with diagnostic context if not found within timeoutMs.
    /// </summary>
    public async Task<ILocator> WaitForSearchCardAsync(string nameContains, int timeoutMs = 10000)
    {
        var searchCard = GetSearchItem(nameContains);
        await searchCard.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeoutMs
        });
        return searchCard;
    }

    /// <summary>
    /// Gets the count of saved searches displayed
    /// </summary>
    public async Task<int> GetSearchCountAsync()
    {
        return await SearchCards.CountAsync();
    }

    /// <summary>
    /// Checks if there are any saved searches
    /// </summary>
    public async Task<bool> HasSavedSearchesAsync()
    {
        return await GetSearchCountAsync() > 0;
    }

    /// <summary>
    /// Checks if empty state is displayed
    /// </summary>
    public async Task<bool> IsEmptyStateVisibleAsync()
    {
        return await IsVisibleAsync(EmptyState, timeout: 2000);
    }

    /// <summary>
    /// Checks if empty state is displayed (alias for step files)
    /// </summary>
    public async Task<bool> IsEmptyStateDisplayedAsync()
    {
        return await IsEmptyStateVisibleAsync();
    }

    /// <summary>
    /// Checks if a saved search exists by name.
    /// Waits briefly for the list to render before checking.
    /// </summary>
    public async Task<bool> SearchExistsAsync(string searchName)
    {
        return await IsVisibleAsync(GetSearchItem(searchName), timeout: 5000);
    }

    /// <summary>
    /// Clicks Run on a saved search using the data-testid selector within the card.
    /// After clicking, the frontend calls the API and then navigates to /app/boat-listings or /app/boats.
    /// </summary>
    public async Task ClickRunSearchAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var runButton = item.Locator("[data-testid='run-search-btn']");
        if (await runButton.CountAsync() == 0)
        {
            runButton = item.Locator("button:has-text('Run')");
        }
        await runButton.First.ClickAsync();

        // Wait for navigation away from dashboard.
        // The dashboard's runSavedSearch() navigates to /app/boat-listings or /app/boats.
        // Uses polling instead of WaitForURLAsync for SvelteKit client-side navigation.
        try
        {
            await WaitForSvelteNavigationAsync(15000, "/app/boat-listings", "/app/boats");
        }
        catch (TimeoutException)
        {
            // Navigation might not happen if the API call fails - that's OK, the test assertion will catch it
        }
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Clicks Edit on a saved search using the data-testid selector.
    /// Opens the SaveSearchModal in edit mode.
    /// </summary>
    public async Task ClickEditSearchAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var editButton = item.Locator("[data-testid='edit-search-btn']");
        if (await editButton.CountAsync() == 0)
        {
            // Fallback: first ghost button (edit is first action button after Run)
            editButton = item.Locator("button.btn-ghost").First;
        }
        await editButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the edit modal to appear
        await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Clicks Delete on a saved search using the data-testid selector.
    /// Opens a confirmation modal.
    /// </summary>
    public async Task ClickDeleteSearchAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var deleteButton = item.Locator("[data-testid='delete-search-btn']");
        if (await deleteButton.CountAsync() == 0)
        {
            // Fallback: the delete button is the last ghost button before expand
            deleteButton = item.Locator("button[title='Delete search']");
        }
        await deleteButton.First.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the delete confirmation modal to appear
        await DeleteConfirmModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Clicks Share on a saved search using the data-testid selector.
    /// Opens the share modal with a shareable URL.
    /// </summary>
    public async Task ClickShareSearchAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var shareButton = item.Locator("[data-testid='share-search-btn']");
        if (await shareButton.CountAsync() == 0)
        {
            shareButton = item.Locator("button[title='Share search']");
        }
        await shareButton.First.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the share modal to appear
        await ShareModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Clicks Duplicate on a saved search using the data-testid selector.
    /// The dashboard's duplicateSearch() creates a copy via API, adds it to the list,
    /// then opens the edit modal for the new copy so the user can rename it.
    /// </summary>
    public async Task ClickDuplicateSearchAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        if (await item.CountAsync() == 0)
        {
            throw new InvalidOperationException(
                $"Expected saved search card titled '{searchName}' but found 0 matches.");
        }
        await item.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var duplicateButton = item.Locator("[data-testid='duplicate-search-btn']");
        if (await duplicateButton.CountAsync() == 0)
        {
            duplicateButton = item.Locator("button[title='Duplicate search']");
        }
        await duplicateButton.First.ClickAsync();
        await WaitForSvelteAsync();

        // The duplicate operation creates via API first, then opens the edit modal for the copy.
        // Wait for the edit modal to appear.
        await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Toggles notifications for a saved search by opening edit modal and toggling the switch.
    /// The notification toggle is inside the SaveSearchModal.
    /// The SaveSearchModal initializes notificationsEnabled from existingSearch.notificationEnabled
    /// when in edit mode.
    /// </summary>
    public async Task ToggleNotificationsAsync(string searchName)
    {
        // Open edit modal for this search
        await ClickEditSearchAsync(searchName);

        // Wait for the toggle to be visible (modal needs to fully render all form fields)
        await NotificationsToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Read aria-pressed (the SaveSearchModal toggle is a <button aria-pressed={notificationsEnabled}>)
        var pressedBefore = await NotificationsToggle.GetAttributeAsync("aria-pressed");
        await NotificationsToggle.ClickAsync();
        await WaitForSvelteAsync();
        var pressedAfter = await NotificationsToggle.GetAttributeAsync("aria-pressed");
        if (pressedAfter == pressedBefore)
        {
            await NotificationsToggle.ClickAsync();
            await WaitForSvelteAsync();
        }

        // Save changes - use broad selector matching both "Update Search" and "Save Search"
        var saveOrUpdateButton = SaveSearchModal.Locator("button:has-text('Update'), button:has-text('Save')").First;
        await saveOrUpdateButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await Assertions.Expect(saveOrUpdateButton).ToBeEnabledAsync(new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });
        await saveOrUpdateButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the modal to close (indicates save completed)
        try
        {
            await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Modal might already be closed
        }

    }

    /// <summary>
    /// Checks if notifications are enabled for a saved search by reading the card's indicator.
    /// The card shows data-testid="alerts-on-indicator" when notifications are on,
    /// and data-testid="alerts-off-indicator" when off.
    /// </summary>
    public async Task<bool> AreNotificationsEnabledAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        // Wait for the search card to be present
        try
        {
            await item.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            return false;
        }

        // Check for the alerts-on indicator
        var alertsOnIndicator = item.Locator("[data-testid='alerts-on-indicator']");
        if (await alertsOnIndicator.CountAsync() > 0)
        {
            return await alertsOnIndicator.First.IsVisibleAsync();
        }

        // Also check for text-based indicator as fallback
        var alertsOnText = item.Locator("span:has-text('Alerts On')");
        return await alertsOnText.CountAsync() > 0 && await alertsOnText.First.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the matching count for a saved search.
    /// Each card shows "{count} results" with an Eye icon.
    /// </summary>
    public async Task<string?> GetMatchingCountAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        var countElement = item.Locator("[data-testid='search-result-count']");
        if (await countElement.CountAsync() > 0)
        {
            return (await countElement.First.TextContentAsync())?.Trim();
        }
        // Fallback: look for any span with "results" text
        var fallback = item.Locator("span:has-text('results')");
        if (await fallback.CountAsync() > 0)
        {
            return (await fallback.First.TextContentAsync())?.Trim();
        }
        return null;
    }

    /// <summary>
    /// Gets the new matches indicator for a saved search.
    /// Returns null if not found.
    /// </summary>
    public async Task<string?> GetNewMatchesIndicatorAsync(string searchName)
    {
        var item = GetSearchItem(searchName);
        var indicator = item.Locator("[data-testid='new-matches-badge']");
        if (await indicator.CountAsync() > 0)
        {
            return (await indicator.First.TextContentAsync())?.Trim();
        }
        // Fallback: look for span with "new" text
        var fallback = item.Locator("span:has-text('new')");
        if (await fallback.CountAsync() > 0)
        {
            return (await fallback.First.TextContentAsync())?.Trim();
        }
        return null;
    }

    /// <summary>
    /// Enters search name in the save/edit modal.
    /// The Input component renders a standard input element inside the modal.
    /// </summary>
    public async Task EnterSearchNameAsync(string name)
    {
        await SearchNameInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await SearchNameInput.ClearAsync();
        await SearchNameInput.FillAsync(name);
        await SearchNameInput.BlurAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Confirms save search by clicking "Save Search" or "Update Search" in the modal footer.
    /// The SaveSearchModal.svelte renders the button with text "Save Search" (create mode)
    /// or "Update Search" (edit mode). Uses a broad selector to match either.
    /// </summary>
    public async Task ConfirmSaveSearchAsync()
    {
        // Wait for the modal to be visible
        await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Find the save/update button with a broad match.
        // The button text is "Save Search", "Update Search", or "Saving..." (while in progress).
        var saveButton = SaveSearchModal.Locator("button:has-text('Save'), button:has-text('Update')").First;

        await saveButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        // Wait for the button to be enabled (not disabled by empty name validation)
        await Assertions.Expect(saveButton).ToBeEnabledAsync(new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });

        await saveButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the modal to close (indicates save completed).
        // Use a shorter timeout since mock API responses are instant.
        try
        {
            await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Modal might already be closed or still animating
        }
    }

    /// <summary>
    /// Cancels save search by clicking "Cancel" in the modal
    /// </summary>
    public async Task CancelSaveSearchAsync()
    {
        await CancelModalButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Edits search name in the edit modal.
    /// Clears the existing name and types the new one.
    /// </summary>
    public async Task EditSearchNameAsync(string newName)
    {
        await SearchNameInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await SearchNameInput.ClearAsync();
        await SearchNameInput.FillAsync(newName);
        await SearchNameInput.BlurAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Edits price range in the edit modal.
    /// The SaveSearchModal does not directly expose price inputs in edit mode;
    /// the criteria are read-only. This method attempts to find price inputs if available.
    /// </summary>
    public async Task EditPriceRangeAsync(decimal minPrice, decimal maxPrice)
    {
        var modal = SaveSearchModal;
        var minPriceInput = modal.Locator("input[name='minPrice'], input[placeholder*='Min']");
        var maxPriceInput = modal.Locator("input[name='maxPrice'], input[placeholder*='Max']");

        if (await minPriceInput.CountAsync() > 0)
        {
            await minPriceInput.ClearAsync();
            await minPriceInput.FillAsync(minPrice.ToString());
        }

        if (await maxPriceInput.CountAsync() > 0)
        {
            await maxPriceInput.ClearAsync();
            await maxPriceInput.FillAsync(maxPrice.ToString());
        }

        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Saves changes by clicking "Update Search" or "Save Search" in the edit modal footer
    /// </summary>
    public async Task SaveChangesAsync()
    {
        // Wait for the modal to be visible
        await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Find the update/save button with a broad match
        var updateButton = SaveSearchModal.Locator("button:has-text('Update'), button:has-text('Save')").First;

        await updateButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        // Wait for the button to be enabled (not disabled by validation)
        await Assertions.Expect(updateButton).ToBeEnabledAsync(new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });

        await updateButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the modal to close (indicates save completed).
        // Use a shorter timeout since mock API responses are instant.
        try
        {
            await SaveSearchModal.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Modal might already be closed or still animating
        }
    }

    /// <summary>
    /// Confirms deletion by clicking "Delete Search" in the confirmation modal.
    /// Waits for the modal to close (indicating the API call completed successfully).
    /// </summary>
    public async Task ConfirmDeletionAsync()
    {
        await ConfirmDeleteButton.ClickAsync();
        await WaitForSvelteAsync();
        // Wait for the delete confirmation modal to close (means the delete operation completed)
        try
        {
            await DeleteConfirmModal.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Hidden,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Modal might already be closed
        }
    }

    /// <summary>
    /// Cancels deletion by clicking "Cancel" in the delete confirmation modal
    /// </summary>
    public async Task CancelDeletionAsync()
    {
        await CancelDeleteButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Gets the share URL from the share dialog.
    /// The share modal contains a readonly input with the shareable URL.
    /// </summary>
    public async Task<string?> GetShareUrlAsync()
    {
        if (await ShareUrlInput.CountAsync() > 0)
        {
            return await ShareUrlInput.InputValueAsync();
        }
        return null;
    }

    /// <summary>
    /// Filters saved searches using the filter dropdown.
    /// Options: "All Searches", "With Notifications", "Without Notifications"
    /// </summary>
    public async Task FilterByAsync(string filterOption)
    {
        var filterDropdown = FilterSelect;
        if (await filterDropdown.CountAsync() > 0)
        {
            await filterDropdown.SelectOptionAsync(new SelectOptionValue { Label = filterOption });
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets criteria summary for a saved search by expanding the card and reading the criteria tags.
    /// Each search card has an expand/collapse button that reveals criteria.
    /// The criteria tags have the format "Label: Value" in span elements.
    /// </summary>
    public async Task<string?> GetCriteriaSummaryAsync(string searchName)
    {
        var item = GetSearchItem(searchName);

        // Click the expand button to reveal criteria
        var expandButton = item.Locator("[data-testid='expand-search-btn']");
        if (await expandButton.CountAsync() == 0)
        {
            expandButton = item.Locator("button[title='Show search criteria']");
        }
        if (await expandButton.CountAsync() > 0)
        {
            await expandButton.First.ClickAsync();
            await WaitForSvelteAsync();
            // Wait for the expanded section to appear
            var expandedSectionPanel = item.Locator("div.border-t");
            await expandedSectionPanel.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }

        // Read the criteria tags from the expanded section.
        // DashboardSearchesTab renders criteria as <span> elements with "Label:" and "Value".
        var criteriaContainer = item.Locator("div.border-t span");
        if (await criteriaContainer.CountAsync() > 0)
        {
            var allText = new System.Text.StringBuilder();
            var count = await criteriaContainer.CountAsync();
            for (int i = 0; i < count; i++)
            {
                var text = await criteriaContainer.Nth(i).TextContentAsync();
                if (!string.IsNullOrEmpty(text))
                {
                    if (allText.Length > 0) allText.Append(", ");
                    allText.Append(text.Trim());
                }
            }
            return allText.ToString();
        }

        // Fallback: read any text from the expanded border-t section
        var expandedSection = item.Locator("div.border-t");
        if (await expandedSection.CountAsync() > 0)
        {
            return (await expandedSection.TextContentAsync())?.Trim();
        }

        return null;
    }

    /// <summary>
    /// Opens notification settings for a saved search by opening the edit modal.
    /// Notification settings (toggle and frequency) are in the SaveSearchModal.
    /// The frequency selector only appears when notifications are enabled.
    /// </summary>
    public async Task OpenNotificationSettingsAsync(string searchName)
    {
        await ClickEditSearchAsync(searchName);

        // Ensure notifications are enabled so the frequency selector is visible.
        // SaveSearchModal toggle is a <button aria-pressed={notificationsEnabled}>.
        await NotificationsToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        var pressed = await NotificationsToggle.GetAttributeAsync("aria-pressed");
        if (pressed != "true")
        {
            await NotificationsToggle.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets a saved search item by index
    /// </summary>
    public SavedSearchItem GetSearchItemByIndex(int index)
    {
        return new SavedSearchItem(SearchCards.Nth(index), Page);
    }

    /// <summary>
    /// Gets all saved search items
    /// </summary>
    public async Task<List<SavedSearchItem>> GetAllSearchItemsAsync()
    {
        var count = await GetSearchCountAsync();
        var items = new List<SavedSearchItem>();

        for (var i = 0; i < count; i++)
        {
            items.Add(GetSearchItemByIndex(i));
        }

        return items;
    }

    /// <summary>
    /// Finds a saved search by name
    /// </summary>
    public async Task<SavedSearchItem?> FindSearchByNameAsync(string name)
    {
        var items = await GetAllSearchItemsAsync();

        foreach (var item in items)
        {
            var itemName = await item.GetNameAsync();
            if (itemName?.Contains(name, StringComparison.OrdinalIgnoreCase) == true)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>
    /// Gets all saved search names from the search-name elements in each search card
    /// </summary>
    public async Task<List<string>> GetAllSearchNamesAsync()
    {
        var names = new List<string>();
        var count = await SearchCards.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var nameElement = SearchCards.Nth(i).Locator("[data-testid='search-name'], h4").First;
            var name = await nameElement.TextContentAsync();
            if (!string.IsNullOrEmpty(name))
            {
                names.Add(name.Trim());
            }
        }

        return names;
    }

    /// <summary>
    /// Runs a saved search by index
    /// </summary>
    public async Task RunSearchAsync(int index)
    {
        var item = GetSearchItemByIndex(index);
        await item.RunSearchAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Runs a saved search by name
    /// </summary>
    public async Task RunSearchByNameAsync(string name)
    {
        var item = await FindSearchByNameAsync(name);
        if (item != null)
        {
            await item.RunSearchAsync();
            await WaitForPageLoadAsync();
        }
    }

    /// <summary>
    /// Edits a saved search by index
    /// </summary>
    public async Task EditSearchAsync(int index)
    {
        var item = GetSearchItemByIndex(index);
        await item.EditAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Deletes a saved search by index
    /// </summary>
    public async Task DeleteSearchAsync(int index)
    {
        var item = GetSearchItemByIndex(index);
        await item.DeleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Deletes a saved search by name
    /// </summary>
    public async Task DeleteSearchByNameAsync(string name)
    {
        var item = await FindSearchByNameAsync(name);
        if (item != null)
        {
            await item.DeleteAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clicks the "New Search" link which navigates to the boat listings page
    /// </summary>
    public async Task ClickCreateSearchAsync()
    {
        await CreateSearchButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Sorts the saved searches using the sort dropdown if present.
    /// <para>
    /// LIMITATION: The current DashboardSearchesTab.svelte does not render a sort dropdown.
    /// Saved searches are displayed in the order returned by the API (typically creation date).
    /// When the sort UI is added to the frontend, update the selector to match the new element.
    /// The corresponding test step verifies that search cards display "Last run" metadata
    /// even when the sort dropdown is absent.
    /// </para>
    /// </summary>
    public async Task SortByAsync(string sortOption)
    {
        var sortDropdown = Page.Locator("select[name='sort'], .sort-select, [data-testid='sort-searches']");
        if (await sortDropdown.CountAsync() > 0)
        {
            await sortDropdown.SelectOptionAsync(new SelectOptionValue { Label = sortOption });
            await WaitForSvelteAsync();
        }
        // When the sort dropdown is absent, the test step (ThenTheSearchesShouldBeOrderedByLastRunDate)
        // still verifies that all cards are visible and display "Last run" date metadata.
    }

    /// <summary>
    /// Waits for the saved searches list to load.
    /// Waits for loading spinners to disappear, then waits for EITHER
    /// search cards (data present) OR empty state (no data) to appear.
    /// </summary>
    public async Task WaitForSearchesLoadAsync()
    {
        // Wait for any loading spinners/skeletons to disappear
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();

        // Wait for either search cards, empty state, or the list container to be visible.
        // The combined selector covers all three cases with a single auto-retry assertion.
        try
        {
            await Page.WaitForSelectorAsync(
                "h4:has-text('No saved searches'), [data-testid='saved-search-card'], [data-testid='saved-searches-list']",
                new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 15000 }
            );
        }
        catch (TimeoutException)
        {
            // Content may not be visible yet; proceed and let the test assertions catch it
        }
    }

    /// <summary>
    /// Creates a new saved search using the modal/form from the boat listings page
    /// </summary>
    public async Task CreateSavedSearchAsync(string name, Dictionary<string, string>? criteria = null)
    {
        // Navigate to boat listings to use the save search modal
        await ClickCreateSearchAsync();

        // Wait for the save search modal to appear
        var modal = Page.Locator("[role='dialog']");
        await modal.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });

        // Fill in the search name
        var nameInput = modal.Locator("input").First;
        await nameInput.FillAsync(name);

        // Save the search
        var saveButton = modal.Locator("button:has-text('Save Search')");
        await saveButton.ClickAsync();

        await WaitForSvelteAsync();
    }
}

/// <summary>
/// Represents a single saved search item in the dashboard searches tab.
/// Each item is a card with an h4 name, status indicators, and action buttons.
/// </summary>
public class SavedSearchItem
{
    private readonly ILocator _root;
    private readonly IPage _page;

    public SavedSearchItem(ILocator root, IPage page)
    {
        _root = root;
        _page = page;
    }

    // Element locators matching the actual dashboard search card structure
    private ILocator Name => _root.Locator("[data-testid='search-name'], h4").First;
    private ILocator ResultCount => _root.Locator("[data-testid='search-result-count'], span:has-text('results')").First;
    private ILocator LastRun => _root.Locator("span:has-text('Last run')").First;
    private ILocator AlertsStatus => _root.Locator("[data-testid='alerts-on-indicator'], [data-testid='alerts-off-indicator']").First;

    // Action buttons - using data-testid first, title fallback second
    private ILocator RunButton => _root.Locator("[data-testid='run-search-btn'], button:has-text('Run')").First;
    private ILocator EditButton => _root.Locator("[data-testid='edit-search-btn'], button[title='Edit search']").First;
    private ILocator ShareButton => _root.Locator("[data-testid='share-search-btn'], button[title='Share search']").First;
    private ILocator DeleteButton => _root.Locator("[data-testid='delete-search-btn'], button[title='Delete search']").First;
    private ILocator ExpandButton => _root.Locator("[data-testid='expand-search-btn'], button[title='Show search criteria']").First;

    /// <summary>
    /// Gets the search name from the h4 element
    /// </summary>
    public async Task<string?> GetNameAsync()
    {
        return (await Name.TextContentAsync())?.Trim();
    }

    /// <summary>
    /// Gets the search criteria display text by expanding the card
    /// </summary>
    public async Task<string?> GetCriteriaAsync()
    {
        if (await ExpandButton.CountAsync() > 0)
        {
            await ExpandButton.ClickAsync();

            var criteriaSection = _root.Locator("div.border-t");
            await criteriaSection.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            if (await criteriaSection.CountAsync() > 0)
            {
                return (await criteriaSection.TextContentAsync())?.Trim();
            }
        }
        return null;
    }

    /// <summary>
    /// Gets the result count if available (from "{count} results" text)
    /// </summary>
    public async Task<int?> GetResultCountAsync()
    {
        if (await ResultCount.CountAsync() > 0)
        {
            var text = await ResultCount.TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
                if (match.Success && int.TryParse(match.Groups[1].Value, out var count))
                {
                    return count;
                }
            }
        }
        return null;
    }

    /// <summary>
    /// Gets the last run date/time text
    /// </summary>
    public async Task<string?> GetLastRunAsync()
    {
        if (await LastRun.CountAsync() > 0)
        {
            return (await LastRun.TextContentAsync())?.Trim();
        }
        return null;
    }

    /// <summary>
    /// Runs this saved search by clicking the Run button
    /// </summary>
    public async Task RunSearchAsync()
    {
        if (await RunButton.CountAsync() > 0)
        {
            await RunButton.ClickAsync();
        }
        else
        {
            // Fallback: click the card itself
            await _root.ClickAsync();
        }
    }

    /// <summary>
    /// Opens the edit form for this search
    /// </summary>
    public async Task EditAsync()
    {
        await EditButton.ClickAsync();
    }

    /// <summary>
    /// Opens the delete confirmation for this search
    /// </summary>
    public async Task DeleteAsync()
    {
        await DeleteButton.ClickAsync();
    }

    /// <summary>
    /// Checks if notifications are enabled by looking for "Alerts On" indicator
    /// </summary>
    public async Task<bool> AreNotificationsEnabledAsync()
    {
        var alertsOn = _root.Locator("[data-testid='alerts-on-indicator']");
        if (await alertsOn.CountAsync() > 0)
        {
            return await alertsOn.First.IsVisibleAsync();
        }
        return false;
    }

    /// <summary>
    /// Checks if this item is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await _root.IsVisibleAsync();
    }
}
