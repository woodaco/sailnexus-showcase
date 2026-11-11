using Microsoft.Playwright;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Admin;

/// <summary>
/// Page object for the user management page
/// </summary>
public class UserManagementPage : BasePage
{
    public override string Path => "/admin/users";

    public UserManagementPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    /// <summary>
    /// Navigates to the user management page and waits for user data to load from the API.
    /// Includes retry logic to handle the auth store hydration delay that can occur when
    /// signalrService.start() is called during checkAuth() in the admin layout.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await base.NavigateAsync();
        await WaitForSvelteAsync();

        // Wait for the user-list table to render (confirms the admin layout allowed access
        // and the page component mounted successfully)
        var userList = Page.Locator("[data-testid='user-list']");
        try
        {
            await userList.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // The admin layout's auth check may have delayed child rendering, or the page
            // was redirected because auth store wasn't ready. Retry navigation.
            if (!Page.Url.Contains("/admin/users"))
            {
                await Page.GotoAsync($"{BaseUrl}{Path}", new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.DOMContentLoaded,
                    Timeout = DefaultTimeout
                });
                await WaitForLoadingToCompleteAsync();
                await WaitForSvelteAsync();
            }

            // Wait longer for the user-list on retry
            await userList.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 20000
            });
        }

        // Wait for user rows to appear (API data loaded via route mock)
        try
        {
            await Page.Locator("[data-testid='user-item']").First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Users may not have loaded yet. This can happen if the API mock wasn't
            // intercepted in time. Wait briefly and re-check.
            await WaitForSvelteAsync();
        }
    }

    // List and table locators
    private ILocator UsersList => Page.Locator("[data-testid='user-list']");
    private ILocator UserRows => Page.Locator("[data-testid='user-item']");
    private ILocator NoUsersMessage => Page.Locator(":text('No users found')");

    // Search and filter locators
    private ILocator SearchInput => Page.Locator("[data-testid='user-search']");

    // Action buttons (updated to match actual frontend)
    private ILocator EditUserButton => Page.Locator("[data-testid='edit-user']");
    private ILocator DisableUserButton => Page.Locator("[data-testid='disable-user']");
    private ILocator ExportButton => Page.Locator("[data-testid='export-users-btn']");

    // Edit dialog locators
    private ILocator EditDialog => Page.Locator("[role='dialog']:has-text('Edit User')");
    private ILocator EmailInput => EditDialog.Locator("input[type='email']");
    private ILocator SaveChangesButton => EditDialog.Locator("button:has-text('Save Changes')");
    private ILocator CancelButton => EditDialog.Locator("button:has-text('Cancel')");

    // Bulk action locators
    private ILocator SelectAllCheckbox => Page.Locator("thead input[type='checkbox']");
    private ILocator BulkActionsBar => Page.Locator("[data-testid='bulk-actions-bar']");
    private ILocator BulkEnableButton => Page.Locator("button:has-text('Enable All')");
    private ILocator BulkDisableButton => Page.Locator("button:has-text('Disable All')");
    private ILocator BulkDeleteButton => Page.Locator("button:has-text('Delete All')");

    // Confirmation dialog
    private ILocator ConfirmDialog => Page.Locator("[role='dialog']:has-text('Confirm')");
    // Target the confirm action button by its text content. The dialog has 3 buttons:
    //   1. Cancel button
    //   2. Confirm button (e.g., "Disable 2 User(s)")
    //   3. X close button (from DialogContent's showCloseButton, rendered AFTER children)
    // Using .Last would incorrectly select the X close button, so we target by text.
    private ILocator ConfirmActionButton => ConfirmDialog.Locator("button:has-text('User(s)')").First;

    /// <summary>
    /// Checks if the users list is visible
    /// </summary>
    public async Task<bool> IsUsersListVisibleAsync()
    {
        return await IsVisibleAsync(UsersList);
    }

    /// <summary>
    /// Gets the count of users in the list
    /// </summary>
    public async Task<int> GetUsersCountAsync()
    {
        return await UserRows.CountAsync();
    }

    /// <summary>
    /// Checks if at least one user exists
    /// </summary>
    public async Task<bool> HasUsersAsync()
    {
        return await GetUsersCountAsync() > 0;
    }

    /// <summary>
    /// Searches for users by typing the query into the search input.
    /// Uses FillAsync which reliably sets the input value and triggers Svelte's
    /// bind:value reactivity. Also dispatches explicit input events as a safety
    /// measure. Verifies the input value was set correctly and waits for the
    /// $derived filter to recompute.
    /// </summary>
    public async Task SearchUsersAsync(string query)
    {
        // Wait for search input to be ready
        await SearchInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Also wait for at least one user row to be rendered before searching,
        // so the search has data to filter. If users haven't loaded yet from the API,
        // searching would show no results.
        try
        {
            await Page.Locator("[data-testid='user-item']").First.WaitForAsync(
                new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
        }
        catch (TimeoutException)
        {
            // Continue even if no users appeared - the search should still work
        }

        // Focus and clear the input first
        await SearchInput.ClickAsync();
        await SearchInput.FillAsync("");
        await WaitForSvelteAsync();

        // Use FillAsync which sets the value and dispatches input/change events.
        // This is more reliable than PressSequentiallyAsync for Svelte bind:value.
        await SearchInput.FillAsync(query);

        // Dispatch explicit input event to ensure Svelte's bind:value reacts
        await SearchInput.DispatchEventAsync("input");
        await WaitForSvelteAsync();

        // Verify the input value matches what we typed.
        var actualValue = await SearchInput.InputValueAsync();
        if (actualValue != query)
        {
            // Fallback: clear and try PressSequentiallyAsync for character-by-character input
            await SearchInput.ClearAsync();
            await WaitForSvelteAsync();
            await SearchInput.PressSequentiallyAsync(query, new LocatorPressSequentiallyOptions { Delay = 50 });
            await WaitForSvelteAsync();
        }

        // Wait for user row elements to appear after the search filter recomputes.
        // WaitForAsync auto-retries until the locator becomes visible or times out,
        // so no fixed delay is needed before it.
        try
        {
            await Page.Locator("[data-testid='user-item']").First.WaitForAsync(
                new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 10000 });
        }
        catch (TimeoutException) { /* search returned no results */ }
    }

    /// <summary>
    /// Checks if a user is visible in the results.
    /// Tries multiple locator strategies: first by data-testid attributes containing
    /// the text, then by :has-text which matches any text within the row.
    /// </summary>
    public async Task<bool> IsUserVisibleAsync(string emailOrName)
    {
        // Strategy 1: Look for a user-item row containing the text anywhere
        var userRow = Page.Locator($"[data-testid='user-item']:has-text('{emailOrName}')");
        try
        {
            // Use a longer timeout because reactive search filters may take
            // time to propagate to the DOM after Svelte's $derived recomputes
            await userRow.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
            return true;
        }
        catch (TimeoutException)
        {
            // Strategy 2: Look specifically in the user-name data-testid element
            var nameCell = Page.Locator($"[data-testid='user-name']:has-text('{emailOrName}')");
            try
            {
                await nameCell.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 5000
                });
                return true;
            }
            catch (TimeoutException)
            {
                // Strategy 3: Look in the user-email data-testid element
                var emailCell = Page.Locator($"[data-testid='user-email']:has-text('{emailOrName}')");
                try
                {
                    await emailCell.First.WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 5000
                    });
                    return true;
                }
                catch (TimeoutException)
                {
                    return false;
                }
            }
        }
    }

    /// <summary>
    /// Clicks on a specific user row to open edit dialog
    /// </summary>
    public async Task ClickUserAsync(string email)
    {
        var userRow = Page.Locator($"[data-testid='user-item']:has-text('{email}')").First;
        var editButton = userRow.Locator("[data-testid='edit-user']");
        await editButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if edit dialog is visible
    /// </summary>
    public async Task<bool> IsDetailsPanelVisibleAsync()
    {
        return await IsVisibleAsync(EditDialog);
    }

    /// <summary>
    /// Gets the user email from the edit dialog
    /// </summary>
    public async Task<string?> GetUserEmailAsync()
    {
        return await EmailInput.InputValueAsync();
    }

    /// <summary>
    /// Gets the user role from the table row
    /// </summary>
    public async Task<string?> GetUserRoleAsync()
    {
        var roleElement = UserRows.First.Locator("[data-testid='user-role']");
        return await GetTextContentAsync(roleElement);
    }

    /// <summary>
    /// Gets the user status from the table row
    /// </summary>
    public async Task<string?> GetUserStatusAsync()
    {
        var statusElement = UserRows.First.Locator("[data-testid='user-status']");
        return await GetTextContentAsync(statusElement);
    }

    /// <summary>
    /// Gets the registration date from the edit dialog or table
    /// </summary>
    public async Task<string?> GetRegistrationDateAsync()
    {
        // Get from table - last cell before actions
        var dateCell = UserRows.First.Locator("td").Nth(7);
        return await GetTextContentAsync(dateCell);
    }

    /// <summary>
    /// Clicks the edit role button (opens edit dialog)
    /// </summary>
    public async Task ClickEditRoleButtonAsync()
    {
        // Already in edit dialog, just need to change role checkboxes
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Selects a new role by ensuring only this role (plus User baseline) is checked.
    /// Unchecks other elevated roles to avoid display priority conflicts.
    /// </summary>
    public async Task SelectRoleAsync(string role)
    {
        // Uncheck elevated roles that would override the target role in display priority
        var elevatedRoles = new[] { "SuperAdmin", "Admin", "Pro" };
        foreach (var elevated in elevatedRoles)
        {
            if (string.Equals(elevated, role, StringComparison.OrdinalIgnoreCase)) continue;
            var cb = EditDialog.Locator($"input[type='checkbox'][id*='role-{elevated}']");
            if (await cb.CountAsync() > 0 && await cb.IsCheckedAsync())
            {
                await cb.UncheckAsync();
            }
        }

        // Check the target role
        var roleCheckbox = EditDialog.Locator($"input[type='checkbox'][id*='role-{role}']");
        await roleCheckbox.CheckAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks save changes button
    /// </summary>
    public async Task ClickSaveChangesAsync()
    {
        await SaveChangesButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the disable user button
    /// </summary>
    public async Task ClickDisableUserButtonAsync()
    {
        await DisableUserButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the enable user button (dynamic testid based on user status).
    /// Uses enable-user testid for disabled users.
    /// </summary>
    public async Task ClickEnableUserButtonAsync()
    {
        var enableButton = Page.Locator("[data-testid='enable-user']");
        await enableButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the disable/enable toggle button directly on a specific user row by email
    /// </summary>
    public async Task ClickDisableButtonForUserAsync(string email)
    {
        var userRow = Page.Locator("[data-testid='user-item']:has-text('" + email + "')").First;
        var disableButton = userRow.Locator("[data-testid='disable-user']");
        await disableButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the enable button directly on a specific user row by email.
    /// Disabled users have data-testid='enable-user' (dynamic testid based on status).
    /// If the user appears with wrong status (stale Identity state from previous scenario),
    /// reloads the page to get fresh API data before clicking.
    /// </summary>
    public async Task ClickEnableButtonForUserAsync(string email)
    {
        var userRow = Page.Locator("[data-testid='user-item']:has-text('" + email + "')").First;
        // Wait for the user row to be visible (API data loaded and rendered)
        await userRow.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Check if the enable button exists. If the user's status is 'Active' (stale
        // Identity state from a previous scenario), the button would have testid
        // 'disable-user' instead. In that case, reload to get fresh data.
        var enableButton = userRow.Locator("[data-testid='enable-user']");
        var enableCount = await enableButton.CountAsync();

        if (enableCount == 0)
        {
            // Status might be stale - check actual status badge
            var statusBadge = userRow.Locator("[data-testid='user-status']");
            var statusText = await statusBadge.TextContentAsync();

            if (statusText?.Trim() == "Active")
            {
                // Stale Identity state. Reload page to trigger fresh API call.
                // The ResetTestDataAsync should have fixed the Identity state,
                // but the page may have cached the old API response.
                await WaitHelper.ReloadPageAsync(Page, "UserManagementPage: stale status reload");
                await WaitForPageLoadAsync();

                // Wait for user rows to reload
                await Page.Locator("[data-testid='user-item']").First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                });

                // Re-locate the user row and enable button
                userRow = Page.Locator("[data-testid='user-item']:has-text('" + email + "')").First;
                await userRow.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });
                enableButton = userRow.Locator("[data-testid='enable-user']");
            }
        }

        await enableButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await enableButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if the disable/enable toggle button is absent or disabled for a specific user.
    /// For SuperAdmin users, the button is conditionally excluded from the DOM
    /// via Svelte's {#if} block. The button uses dynamic data-testid: 'disable-user'
    /// for active users and 'enable-user' for disabled users.
    /// </summary>
    public async Task<bool> IsDisableButtonAbsentForUserAsync(string email)
    {
        var userRow = Page.Locator("[data-testid='user-item']:has-text('" + email + "')").First;
        try
        {
            await userRow.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            return true; // Row not found means button is absent
        }

        // Wait for Svelte to finish rendering the row (roles-based conditional rendering)
        await WaitForSvelteAsync();

        // Check that neither the disable nor enable toggle button is present in the row.
        // For SuperAdmin users, the button is excluded from the DOM entirely.
        // The button uses dynamic data-testid based on user status.
        var disableButton = userRow.Locator("[data-testid='disable-user']");
        var enableButton = userRow.Locator("[data-testid='enable-user']");
        var disableCount = await disableButton.CountAsync();
        var enableCount = await enableButton.CountAsync();

        if (disableCount == 0 && enableCount == 0) return true;

        // If either button exists, check if it's disabled (secondary protection)
        if (disableCount > 0) return await disableButton.IsDisabledAsync();
        return await enableButton.IsDisabledAsync();
    }

    /// <summary>
    /// Confirms an action in the confirmation dialog.
    /// Waits for the dialog to be visible before clicking the confirm button,
    /// then waits for the dialog to close and the operation to complete.
    /// The dialog has 3 buttons: Cancel, Confirm (action), and X close.
    /// The X close button is rendered AFTER children in DialogContent,
    /// so we must target the confirm button specifically (not .Last).
    /// </summary>
    public async Task ConfirmActionAsync()
    {
        // Wait for the confirmation dialog to be fully rendered
        await ConfirmDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Find the confirm button. It contains "User(s)" text for bulk actions
        // (e.g., "Disable 2 User(s)"). Exclude the Cancel button and the X close button.
        var confirmButton = ConfirmDialog.Locator("button:has-text('User(s)')").First;
        var confirmButtonCount = await confirmButton.CountAsync();

        if (confirmButtonCount > 0)
        {
            await confirmButton.ClickAsync();
        }
        else
        {
            // Fallback: find the last non-close button (exclude the sr-only "Close" X button).
            // The X close button has class containing "absolute" for positioning.
            var dialogButtons = ConfirmDialog.Locator("button:not(:has(> span.sr-only))");
            await dialogButtons.Last.ClickAsync();
        }

        // Wait for the dialog to close (indicates the operation has started)
        await ConfirmDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = 15000
        });
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Filters users by role using the shadcn Select component.
    /// Waits for the dropdown to open, selects the option, then waits for the
    /// $derived filter to recompute and the DOM to update.
    /// </summary>
    public async Task FilterByRoleAsync(string role)
    {
        // Click role filter trigger to open dropdown
        var roleTrigger = Page.Locator("[data-testid='role-filter']");
        await roleTrigger.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the dropdown options to appear
        var roleOption = Page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = role, Exact = true });
        await roleOption.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await roleOption.ClickAsync();

        // Wait for the dropdown to close and the $derived filter to recompute.
        // WaitForAsync on the first user-item auto-retries until the DOM settles.
        await WaitForSvelteAsync();
        try
        {
            await UserRows.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException) { /* filter returned no results */ }
    }

    /// <summary>
    /// Filters users by status using the shadcn Select component.
    /// Waits for the dropdown to open, selects the option, then waits for the
    /// $derived filter to recompute and the DOM to update.
    /// </summary>
    public async Task FilterByStatusAsync(string status)
    {
        // Click status filter trigger to open dropdown
        var statusTrigger = Page.Locator("[data-testid='status-filter']");
        await statusTrigger.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the dropdown options to appear
        var statusOption = Page.GetByRole(AriaRole.Option, new PageGetByRoleOptions { Name = status, Exact = true });
        await statusOption.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await statusOption.ClickAsync();

        // Wait for the dropdown to close and the $derived filter to recompute.
        // WaitForAsync on the first user-item auto-retries until the DOM settles.
        await WaitForSvelteAsync();
        try
        {
            await UserRows.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException) { /* filter returned no results */ }
    }

    /// <summary>
    /// Checks if only users with specified role are shown
    /// </summary>
    public async Task<bool> OnlyShowsUsersWithRoleAsync(string role)
    {
        var count = await UserRows.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var roleBadge = await UserRows.Nth(i).Locator("[data-testid='user-role']").TextContentAsync();
            if (roleBadge != null && !roleBadge.Contains(role, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return count > 0;
    }

    /// <summary>
    /// Checks if only users with specified status are shown
    /// </summary>
    public async Task<bool> OnlyShowsUsersWithStatusAsync(string status)
    {
        var count = await UserRows.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var statusBadge = await UserRows.Nth(i).Locator("[data-testid='user-status']").TextContentAsync();
            if (statusBadge != null && !statusBadge.Contains(status, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        return count > 0;
    }

    /// <summary>
    /// Sorts users by clicking the sortable column header. The header is a
    /// 3-state toggle: off → asc → desc → off. We click once if the target
    /// state is "asc" and twice if "desc". Field names mirror the frontend
    /// sort keys: name | email | createdAt | lastLogin | status. Aliases
    /// (registration → createdAt) are translated for Gherkin readability.
    /// </summary>
    public async Task SortByAsync(string field, string order)
    {
        var lower = field.Trim().ToLowerInvariant();
        var resolved = lower switch
        {
            "registration" or "registered" or "registration date" or
            "created" or "createdate" or "created at" or "createdat" => "createdAt",
            "last login" or "lastlogin" => "lastLogin",
            "name" => "name",
            "email" => "email",
            "status" => "status",
            _ => field
        };

        var orderLower = order.Trim().ToLowerInvariant();
        if (orderLower is "descending") orderLower = "desc";
        else if (orderLower is "ascending") orderLower = "asc";

        var header = Page.Locator($"[data-testid='sort-header-{resolved}']");
        await header.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Read current state and click until we reach the target.
        // data-sort-state: 'none' | 'asc' | 'desc'.
        var targetState = orderLower == "desc" ? "desc" : "asc";

        for (var attempt = 0; attempt < 3; attempt++)
        {
            var currentState = await header.GetAttributeAsync("data-sort-state") ?? "none";
            if (currentState == targetState) return;
            await header.ClickAsync();
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets the role of a user by email
    /// </summary>
    public async Task<string?> GetUserRoleByEmailAsync(string email)
    {
        var userRow = Page.Locator($"[data-testid='user-item']:has-text('{email}')").First;
        var roleBadge = userRow.Locator("[data-testid='user-role']");
        return await GetTextContentAsync(roleBadge);
    }

    /// <summary>
    /// Gets the status of a user by email
    /// </summary>
    public async Task<string?> GetUserStatusByEmailAsync(string email)
    {
        var userRow = Page.Locator($"[data-testid='user-item']:has-text('{email}')").First;
        var statusBadge = userRow.Locator("[data-testid='user-status']");
        return await GetTextContentAsync(statusBadge);
    }

    // ---------------------------------------------------------------
    // User-detail dialog (Profile / Activity / Saved Boats / Price Alerts)
    // ---------------------------------------------------------------

    private ILocator UserDetailDialog => Page.Locator("[data-testid='user-detail-dialog']");

    /// <summary>
    /// Opens the detail dialog for a user row. The frontend exposes a
    /// <c>view-user-details</c> button per row that opens a tabbed drawer.
    /// </summary>
    public async Task OpenUserDetailAsync(string email)
    {
        var row = Page.Locator($"[data-testid='user-item']:has-text('{email}')").First;
        var btn = row.Locator("[data-testid='view-user-details']").First;
        await btn.ClickAsync();
        await UserDetailDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    /// <summary>
    /// Ensures the detail dialog is open for the currently-selected user,
    /// then activates the Activity tab and waits for its content to render.
    /// </summary>
    public async Task ClickActivityHistoryTabAsync()
    {
        await EnsureUserDetailOpenAsync();
        var tab = UserDetailDialog.Locator("[data-testid='tab-activity']");
        await tab.ClickAsync();
        await Page.Locator("[data-testid='tab-content-activity']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// True when the Activity tab rendered either a populated list or the
    /// empty-state message — both are valid "loaded" states.
    /// </summary>
    public async Task<bool> IsActivityHistoryVisibleAsync()
    {
        var list = Page.Locator("[data-testid='activity-list']");
        var empty = Page.Locator("[data-testid='activity-empty']");
        try
        {
            await Task.WhenAny(
                list.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 }),
                empty.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 })
            );
        }
        catch (TimeoutException)
        {
            // Either both failed to appear — treat as not visible.
        }
        return await list.IsVisibleAsync() || await empty.IsVisibleAsync();
    }

    /// <summary>
    /// Activates the Saved Boats tab on the user-detail dialog.
    /// </summary>
    public async Task ClickSavedBoatsTabAsync()
    {
        await EnsureUserDetailOpenAsync();
        var tab = UserDetailDialog.Locator("[data-testid='tab-saved-boats']");
        await tab.ClickAsync();
        await Page.Locator("[data-testid='tab-content-saved']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsSavedBoatsListVisibleAsync()
    {
        var list = Page.Locator("[data-testid='saved-boats-list']");
        var empty = Page.Locator("[data-testid='saved-boats-empty']");
        try
        {
            await Task.WhenAny(
                list.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 }),
                empty.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 })
            );
        }
        catch (TimeoutException)
        {
        }
        return await list.IsVisibleAsync() || await empty.IsVisibleAsync();
    }

    /// <summary>
    /// Activates the Price Alerts tab on the user-detail dialog.
    /// </summary>
    public async Task ClickPriceAlertsTabAsync()
    {
        await EnsureUserDetailOpenAsync();
        var tab = UserDetailDialog.Locator("[data-testid='tab-price-alerts']");
        await tab.ClickAsync();
        await Page.Locator("[data-testid='tab-content-alerts']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsPriceAlertsListVisibleAsync()
    {
        var list = Page.Locator("[data-testid='alerts-list']");
        var empty = Page.Locator("[data-testid='alerts-empty']");
        try
        {
            await Task.WhenAny(
                list.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 }),
                empty.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 8000 })
            );
        }
        catch (TimeoutException)
        {
        }
        return await list.IsVisibleAsync() || await empty.IsVisibleAsync();
    }

    /// <summary>
    /// If the user-detail dialog is not yet open, open it for the first
    /// visible user row. This lets Gherkin scenarios say "click the
    /// activity history tab" without an explicit "open details" step.
    /// </summary>
    private async Task EnsureUserDetailOpenAsync()
    {
        if (await UserDetailDialog.IsVisibleAsync()) return;

        // If any other modal dialog is open (e.g. the Edit User dialog opened
        // by the "I click on the user" step), its overlay will intercept
        // pointer events on the row buttons. Close every open bits-ui dialog
        // overlay before clicking the view-details button. Press Escape and
        // wait for all overlays to detach.
        var openOverlay = Page.Locator("[data-dialog-overlay][data-state='open']");
        var maxClose = 5;
        while (await openOverlay.CountAsync() > 0 && maxClose-- > 0)
        {
            await Page.Keyboard.PressAsync("Escape");
            try
            {
                await openOverlay.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Detached,
                    Timeout = 2000
                });
            }
            catch (TimeoutException)
            {
                // Try clicking Cancel as a fallback for dialogs that don't
                // close on Escape.
                if (await CancelButton.IsVisibleAsync())
                {
                    await CancelButton.ClickAsync();
                }
            }
            await WaitForSvelteAsync();
        }

        // Prefer the first row that has a view-details button (SuperAdmin
        // rows also have it, so this is safe).
        var firstDetailsBtn = Page.Locator("[data-testid='view-user-details']").First;
        await firstDetailsBtn.ClickAsync();
        await UserDetailDialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    // ---------------------------------------------------------------
    // Pagination
    // ---------------------------------------------------------------

    private ILocator PaginationNext => Page.Locator("[data-testid='pagination-next']");
    private ILocator PaginationPrev => Page.Locator("[data-testid='pagination-prev']");
    private ILocator PaginationCurrentNumber => Page.Locator("[data-testid='pagination-current-number']");

    /// <summary>
    /// Advances the user list pagination to the requested 1-based page
    /// number by repeatedly clicking next/prev. Falls back to clicking
    /// Next once when the target exceeds the number of available pages —
    /// the pager clamps itself to the last page, which matches the
    /// "should end up on page 1 when only one page exists" test expectation.
    /// </summary>
    public async Task NavigateToPageAsync(int pageNumber)
    {
        await PaginationCurrentNumber.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        for (var attempt = 0; attempt < 50; attempt++)
        {
            var current = await GetCurrentPageAsync();
            if (current == pageNumber) return;
            if (current < pageNumber)
            {
                if (await PaginationNext.IsDisabledAsync()) return;
                await PaginationNext.ClickAsync();
            }
            else
            {
                if (await PaginationPrev.IsDisabledAsync()) return;
                await PaginationPrev.ClickAsync();
            }
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Reads the current 1-based page number from the pager. Returns 1
    /// when the pager is not yet rendered (e.g., no users loaded).
    /// </summary>
    public async Task<int> GetCurrentPageAsync()
    {
        if (!await PaginationCurrentNumber.IsVisibleAsync()) return 1;
        var text = (await PaginationCurrentNumber.TextContentAsync())?.Trim() ?? "1";
        return int.TryParse(text, out var n) ? n : 1;
    }

    /// <summary>
    /// Clicks the export users button and returns a download for verification.
    /// Sets up download listener BEFORE clicking so we don't miss the event.
    /// </summary>
    public async Task<IDownload?> ClickExportUsersButtonAndWaitForDownloadAsync()
    {
        var downloadTask = Page.WaitForDownloadAsync(new PageWaitForDownloadOptions { Timeout = 10000 });
        await ExportButton.ClickAsync();
        try
        {
            var download = await downloadTask;
            return download;
        }
        catch (TimeoutException)
        {
            return null;
        }
    }

    /// <summary>
    /// Clicks the export users button
    /// </summary>
    public async Task ClickExportUsersButtonAsync()
    {
        await ExportButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Selects multiple users by clicking their checkboxes.
    /// bits-ui Checkbox renders as a button[role='checkbox'], not input[type='checkbox'].
    /// Also looks for data-slot='checkbox' attribute which is set by the Checkbox component.
    /// </summary>
    public async Task SelectUsersAsync(params string[] emails)
    {
        foreach (var email in emails)
        {
            var userRow = Page.Locator($"[data-testid='user-item']:has-text('{email}')").First;

            // Wait for the specific user row to be visible before interacting
            await userRow.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });

            // Scroll into view to ensure the checkbox is clickable
            await userRow.ScrollIntoViewIfNeededAsync();

            // bits-ui Checkbox renders as a <button role="checkbox">, not <input type="checkbox">.
            // The Checkbox component also sets data-slot="checkbox" on the root element.
            // Try multiple selectors to find the checkbox reliably.
            var checkbox = userRow.Locator("button[role='checkbox']");
            var count = await checkbox.CountAsync();

            if (count == 0)
            {
                // Fallback: try data-slot attribute from the Checkbox component
                checkbox = userRow.Locator("[data-slot='checkbox']");
                count = await checkbox.CountAsync();
            }

            if (count == 0)
            {
                // Final fallback: try native input checkbox
                checkbox = userRow.Locator("input[type='checkbox']");
                count = await checkbox.CountAsync();
            }

            if (count > 0)
            {
                await checkbox.First.ScrollIntoViewIfNeededAsync();
                await checkbox.First.ClickAsync();
            }
            else
            {
                // If no checkbox found, the user might be a SuperAdmin (no checkbox rendered).
                // This should not happen since we filter out SuperAdmin users in the step definition.
                throw new InvalidOperationException(
                    $"No checkbox found in user row for email '{email}'. " +
                    $"The user might be a SuperAdmin or the Checkbox component rendered differently.");
            }

            // Brief wait between selections for Svelte reactivity
            await WaitForSvelteAsync();
        }
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the bulk actions button (bulk enable/disable/delete)
    /// </summary>
    public async Task ClickBulkActionsButtonAsync()
    {
        // Bulk actions are directly visible when users are selected, no button to click
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Selects a bulk action. Waits for the bulk actions bar to be visible first,
    /// since it only appears when users are selected (Svelte conditional rendering).
    /// </summary>
    public async Task SelectBulkActionAsync(string action)
    {
        // Wait for the bulk actions bar to be visible (it appears when users are selected)
        await BulkActionsBar.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Map action names to button text
        var button = action.ToLowerInvariant() switch
        {
            "disable" => BulkDisableButton,
            "enable" => BulkEnableButton,
            "delete" => BulkDeleteButton,
            _ => throw new ArgumentException($"Unknown bulk action: {action}")
        };

        await button.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await button.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if disable user button is disabled for current user
    /// </summary>
    public async Task<bool> IsDisableUserButtonDisabledAsync()
    {
        // Wait for user rows to be rendered first
        await UserRows.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();

        // Find the first disable button in a user row
        var button = UserRows.First.Locator("[data-testid='disable-user']");
        try
        {
            await button.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Button not found - could mean it's absent (which is a form of "disabled")
            return true;
        }
        return await button.IsDisabledAsync();
    }

    /// <summary>
    /// Gets the tooltip text from disable user button
    /// </summary>
    public async Task<string?> GetDisableButtonTooltipAsync()
    {
        // Wait for user rows to render first
        await UserRows.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var button = UserRows.First.Locator("[data-testid='disable-user']");
        try
        {
            await button.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Button not found
            return null;
        }
        return await button.GetAttributeAsync("title") ?? await button.GetAttributeAsync("data-tooltip");
    }

    /// <summary>
    /// Checks if the page is fully loaded
    /// </summary>
    public async Task<bool> IsLoadedAsync()
    {
        try
        {
            await UsersList.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
            // Also wait for at least one user row to appear (data loaded from API)
            await UserRows.First.WaitForAsync(new LocatorWaitForOptions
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
}
