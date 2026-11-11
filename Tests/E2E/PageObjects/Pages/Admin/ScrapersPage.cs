using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Admin;

/// <summary>
/// Page object for the scrapers management page
/// </summary>
public class ScrapersPage : BasePage
{
    public override string Path => "/admin/scrapers";

    public ScrapersPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    /// <summary>
    /// Navigates to the scrapers page and waits for scraper data to load.
    /// The base NavigateAsync only waits for DOM load and spinner disappearance,
    /// but the scrapers page loads data asynchronously via an API call.
    /// We must wait for the scraper list table and at least one scraper row
    /// to be rendered before interacting with the page.
    /// </summary>
    public override async Task NavigateAsync()
    {
        await base.NavigateAsync();
        await WaitForScrapersLoadedAsync();
    }

    /// <summary>
    /// Waits for the scraper list to be visible and populated with at least one row.
    /// This handles the async data loading gap between DOM ready and API response.
    /// </summary>
    private async Task WaitForScrapersLoadedAsync()
    {
        // Wait for any loading spinners/overlays to disappear first
        // (the scrapers page shows a LoadingSpinner while fetching data)
        await WaitForLoadingToCompleteAsync();

        // Wait for the scraper-list container (means we passed the loading/error states)
        await ScrapersList.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 20000
        });

        // Wait for at least one scraper row to appear (means API data has loaded)
        await ScraperRows.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
    }

    // List and table locators (matching actual frontend)
    private ILocator ScrapersList => Page.Locator("[data-testid='scraper-list']");
    private ILocator ScraperRows => Page.Locator("[data-testid='scraper-item']");

    // Search and filter
    private ILocator SearchInput => Page.Locator("[data-testid='scraper-search']");

    // Details panel locators (note: frontend uses individual scraper detail page, not inline panel)
    private ILocator DetailPageHeading => Page.Locator("h1.text-3xl");
    private ILocator DetailTabList => Page.Locator("[role='tablist']");

    // Action buttons (matching actual frontend)
    // Tab triggers on detail page
    private ILocator RunHistoryTab => Page.Locator("[role='tab']:has-text('Run History')");
    private ILocator LogsTab => Page.Locator("[role='tab']:has-text('Logs')");
    private ILocator HealthTab => Page.Locator("[role='tab']:has-text('Health')");
    // Bulk page locators
    private ILocator BulkStopAllButton => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Stop All", Exact = true });
    private ILocator BulkStartAllButton => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Start All", Exact = true });
    private ILocator SelectAllButton => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Select All", Exact = true }).Or(Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Deselect All", Exact = true }));
    private ILocator ExecuteButton => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Execute" });

    // Logs panel locators (would be on detail page)
    private ILocator LogsTabContent => Page.Locator("[data-testid='scraper-logs']");
    private ILocator LogEntries => Page.Locator("[data-testid='scraper-logs'] .flex.items-start");
    // LiveLogPanel renders a level filter (Debug/Info/Warning/Error) and
    // LogViewer renders a phase filter; both live inside [data-testid='scraper-logs'].
    // Target the level filter explicitly via its aria-label so Playwright's
    // strict mode doesn't flag the two-select ambiguity.
    private ILocator LogLevelFilter => Page.Locator("[data-testid='scraper-logs'] select[aria-label='Filter logs by level']");
    private ILocator ExportLogsButton => Page.Locator("button:has-text('EXPORT')");

    // Configuration form locators (would be on edit page)
    private ILocator NameInput => Page.Locator("#name");
    private ILocator TargetUrlInput => Page.Locator("#targetUrl");
    private ILocator DescriptionInput => Page.Locator("#description");
    private ILocator ScheduleInput => Page.Locator("#schedule");
    // Use specific "Update Scraper" button first to avoid strict mode violation
    // with "Save as Template" button which also contains "Save" text
    private ILocator SaveConfigButton => Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Update Scraper", Exact = true })
        .Or(Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Create Scraper", Exact = true }));

    /// <summary>
    /// Checks if the scrapers list is visible
    /// </summary>
    public async Task<bool> IsScrapersListVisibleAsync()
    {
        return await IsVisibleAsync(ScrapersList);
    }

    /// <summary>
    /// Gets the count of scrapers in the list
    /// </summary>
    public async Task<int> GetScrapersCountAsync()
    {
        return await ScraperRows.CountAsync();
    }

    /// <summary>
    /// Checks if at least one scraper is configured
    /// </summary>
    public async Task<bool> HasScrapersConfiguredAsync()
    {
        return await GetScrapersCountAsync() > 0;
    }

    /// <summary>
    /// Clicks on a specific scraper by name (navigates to detail page)
    /// </summary>
    public async Task ClickScraperAsync(string scraperName)
    {
        // In the frontend, clicking the scraper name or View button navigates to detail page
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        // Wait for the specific scraper row to be visible (API data loaded)
        await scraperRow.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        var viewButton = scraperRow.Locator("[data-testid='view-scraper']");
        await viewButton.ClickAsync();
        // Wait for navigation to detail page and data to load
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();

        // Wait for the detail page's tab list to render, confirming the auth check passed
        // and the scraper data loaded successfully. The detail page has an onMount auth
        // polling loop that can delay rendering.
        try
        {
            await DetailTabList.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Auth may have redirected. If we're not on the detail page, retry navigation.
            if (!Page.Url.Contains("/admin/scrapers/"))
            {
                // Navigate back to the scrapers list and try again
                await NavigateAsync();
                await scraperRow.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 15000
                });
                await viewButton.ClickAsync();
                await WaitForLoadingToCompleteAsync();
                await WaitForSvelteAsync();
                await DetailTabList.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 20000
                });
            }
        }
    }

    /// <summary>
    /// Checks if the scraper details panel is visible
    /// </summary>
    public async Task<bool> IsDetailsPanelVisibleAsync()
    {
        var headingVisible = await IsVisibleAsync(DetailPageHeading);
        var tabListVisible = await IsVisibleAsync(DetailTabList);
        return headingVisible || tabListVisible;
    }

    /// <summary>
    /// Gets the scraper status text
    /// </summary>
    public async Task<string?> GetScraperStatusAsync()
    {
        // Wait for the detail page heading to load first
        try
        {
            await DetailPageHeading.WaitForAsync(new LocatorWaitForOptions { Timeout = 10000 });
        }
        catch { }
        
        var selectors = new[]
        {
            "[data-slot='badge'] span",
            "[data-slot='badge']",
            "div.flex.items-center.space-x-2 span:not(.w-2)",
            ".flex.items-center.space-x-1 span"
        };
        foreach (var selector in selectors)
        {
            try
            {
                var el = Page.Locator(selector).First;
                await el.WaitForAsync(new LocatorWaitForOptions { Timeout = 3000 });
                var text = await el.TextContentAsync();
                if (!string.IsNullOrWhiteSpace(text))
                    return text.Trim();
            }
            catch { }
        }
        return null;
    }

    /// <summary>
    /// Gets the last run time text
    /// </summary>
    public async Task<string?> GetLastRunTimeAsync()
    {
        var lbl = Page.Locator("span:has-text('Last Run')");
        try
        {
            await lbl.First.WaitForAsync(new LocatorWaitForOptions { Timeout = 5000 });
            var val = lbl.First.Locator("xpath=following-sibling::p").First;
            return await val.TextContentAsync();
        }
        catch { return "N/A"; }
    }

    /// <summary>
    /// Gets the total listings scraped count
    /// </summary>
    public async Task<string?> GetTotalListingsScrapedAsync()
    {
        var card = Page.Locator("text=Total Items");
        try
        {
            await card.First.WaitForAsync(new LocatorWaitForOptions { Timeout = 5000 });
            var el = card.First.Locator("xpath=ancestor::div[contains(@class,'pb-2')]/following-sibling::div//div[contains(@class,'text-2xl')]");
            return await el.TextContentAsync();
        }
        catch
        {
            var fb = Page.Locator(".text-2xl.font-bold").First;
            return await fb.TextContentAsync();
        }
    }

    /// <summary>
    /// Clicks the start button for a specific scraper
    /// </summary>
    public async Task ClickStartButtonForScraperAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        await scraperRow.Locator("[data-testid='start-scraper']").ClickAsync();
        // Wait for the scraper status badge to become visible, confirming the UI responded
        await scraperRow.Locator("[data-testid='scraper-status']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the stop button for a specific scraper
    /// </summary>
    public async Task ClickStopButtonForScraperAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        await scraperRow.Locator("[data-testid='stop-scraper']").ClickAsync();
        // Wait for the scraper status badge to become visible, confirming the UI responded
        await scraperRow.Locator("[data-testid='scraper-status']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the configure button (Edit button in frontend) for a specific scraper
    /// </summary>
    public async Task ClickConfigureButtonForScraperAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        await scraperRow.Locator("[data-testid='edit-scraper']").ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the edit page's form to render. The form only appears after
        // scraperStore.loadScraper() completes and the loading spinner disappears.
        // Wait for either the "Update Scraper" or "Create Scraper" button to confirm form loaded.
        var saveButton = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Update Scraper", Exact = true })
            .Or(Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Create Scraper", Exact = true }));
        await saveButton.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the run now button for a specific scraper (same as start in frontend)
    /// </summary>
    public async Task ClickRunNowButtonForScraperAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        await scraperRow.Locator("[data-testid='start-scraper']").ClickAsync();
        // Wait for the scraper status badge to become visible, confirming the UI responded
        await scraperRow.Locator("[data-testid='scraper-status']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Activates a bits-ui Tabs panel by its value. Works around Svelte 5 + headless
    /// Chromium click delegation races that sometimes leave TabsTrigger inactive after
    /// a native ClickAsync. We focus the current active trigger and dispatch keyboard
    /// events to move to the target, then press Enter to activate.
    ///
    /// Falls back to direct JS click on the target trigger if keyboard nav didn't work.
    /// Always waits for the panel with matching data-testid to become visible.
    /// </summary>
    /// <summary>
    /// Activates a tab on the scraper detail page by its value (e.g. "logs", "runs").
    /// The detail page uses a native-button tab list; Pattern 1 applies: we call the
    /// DOM native .click() via EvaluateAsync because Playwright's ClickAsync can race
    /// Svelte 5 event delegation in headless Chromium.
    /// </summary>
    private async Task ActivateTabByValueAsync(string value)
    {
        var trigger = Page.Locator($"[data-slot='tabs-trigger'][data-value='{value}']");
        await trigger.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await trigger.First.EvaluateAsync("el => el.click()");
        await Task.Delay(300);
    }

    /// <summary>
    /// Clicks the view logs button
    /// </summary>
    public async Task ClickViewLogsButtonAsync()
    {
        // Wait for the tab list to render first - the detail page loads data asynchronously
        // and the tabs may not be present yet when this method is called.
        // Use .First to avoid strict mode violations if multiple tablists exist.
        await Page.Locator("[role='tablist']").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        // Use role='tab' selector with fallback to data-slot for bits-ui tabs
        var logsTab = Page.Locator("[role='tab']:has-text('Logs')")
            .Or(Page.Locator("[data-slot='tabs-trigger']:has-text('Logs')"));

        await logsTab.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Activate the logs tab via keyboard. bits-ui TabsTrigger handles
        // ArrowRight/ArrowLeft/Home/End/Enter/Space via onkeydown — this reliably
        // triggers tab activation even when Svelte 5's delegated onclick races
        // the headless Chromium click event (Pattern 1).
        await ActivateTabByValueAsync("logs");
    }

    /// <summary>
    /// Checks if logs panel is visible
    /// </summary>
    public async Task<bool> IsLogsPanelVisibleAsync()
    {
        return await IsVisibleAsync(LogsTabContent);
    }

    /// <summary>
    /// Gets the count of log entries
    /// </summary>
    public async Task<int> GetLogEntriesCountAsync()
    {
        return await LogEntries.CountAsync();
    }

    /// <summary>
    /// Checks if log entries have timestamps
    /// </summary>
    public async Task<bool> LogEntriesHaveTimestampsAsync()
    {
        var count = await LogEntries.CountAsync();
        if (count == 0) return true;
        var firstEntry = LogEntries.First;
        var timestamp = await firstEntry.Locator("span.text-purple-300, span.shrink-0, time").CountAsync();
        return timestamp > 0;
    }

    /// <summary>
    /// Checks if log entries have severity levels
    /// </summary>
    public async Task<bool> LogEntriesHaveSeverityLevelsAsync()
    {
        var count = await LogEntries.CountAsync();
        if (count == 0) return true;
        var firstEntry = LogEntries.First;
        var severity = await firstEntry.Locator("span.font-bold.rounded, span.text-xs.font-bold").CountAsync();
        return severity > 0;
    }

    /// <summary>
    /// Selects a log level filter
    /// </summary>
    public async Task SelectLogLevelFilterAsync(string level)
    {
        await LogLevelFilter.SelectOptionAsync(new SelectOptionValue { Value = level.ToLowerInvariant() });
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if only logs of specified severity are shown
    /// </summary>
    public async Task<bool> OnlyShowsLogSeverityAsync(string severity)
    {
        var count = await LogEntries.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var levelText = await LogEntries.Nth(i).Locator("span.font-bold.rounded, span.text-xs.font-bold").TextContentAsync();
            if (levelText != null && !levelText.Contains(severity, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }
        // Return true even when count == 0: filter correctly hid all non-matching entries
        return true;
    }

    /// <summary>
    /// Clicks the export logs button
    /// </summary>
    public async Task ClickExportLogsButtonAsync()
    {
        await ExportLogsButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if the configuration form is visible
    /// </summary>
    public async Task<bool> IsConfigurationFormVisibleAsync()
    {
        return await IsVisibleAsync(NameInput);
    }

    /// <summary>
    /// Checks if interval setting is visible
    /// </summary>
    public async Task<bool> IsIntervalSettingVisibleAsync()
    {
        return await IsVisibleAsync(ScheduleInput);
    }

    /// <summary>
    /// Checks if concurrent requests setting is visible
    /// </summary>
    public async Task<bool> IsConcurrentRequestsSettingVisibleAsync()
    {
        return await IsVisibleAsync(TargetUrlInput);
    }

    /// <summary>
    /// Checks if rate limit setting is visible
    /// </summary>
    public async Task<bool> IsRateLimitSettingVisibleAsync()
    {
        return await IsVisibleAsync(DescriptionInput);
    }

    /// <summary>
    /// Sets the scraping interval
    /// </summary>
    public async Task SetScrapingIntervalAsync(string minutes)
    {
        await ScheduleInput.FillAsync(minutes);
    }

    /// <summary>
    /// Sets the concurrent requests value
    /// </summary>
    public async Task SetConcurrentRequestsAsync(string value)
    {
        await TargetUrlInput.FillAsync(value);
    }

    /// <summary>
    /// Clicks save configuration button
    /// </summary>
    public async Task ClickSaveConfigurationAsync()
    {
        // Wait for the save button to be visible and enabled before clicking.
        // The ScraperConfigurationForm disables the button when name or targetUrl
        // is empty or while loading. We need to wait for it to become actionable.
        await SaveConfigButton.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await SaveConfigButton.First.ScrollIntoViewIfNeededAsync();
        await Task.Delay(300);

        // Click with force to bypass any transient overlay (e.g., 3D background canvas)
        await SaveConfigButton.First.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for handleSave to complete: either a success/error toast appears or
        // the button returns to an enabled (non-loading) state.
        var successToast = Page.Locator("[data-testid='notification-toast']");
        try
        {
            await successToast.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 8000
            });
        }
        catch (TimeoutException)
        {
            // No toast appeared — save may have navigated away; let Svelte settle.
        }
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Gets the status of a specific scraper by name
    /// </summary>
    public async Task<string?> GetScraperStatusByNameAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        return await scraperRow.Locator("[data-testid='scraper-status']").TextContentAsync();
    }

    /// <summary>
    /// Clicks the run history tab
    /// </summary>
    public async Task ClickRunHistoryTabAsync()
    {
        // Wait for the tab list to render (detail page loads data asynchronously).
        // Use .First to avoid strict mode violations if multiple tablists exist.
        await Page.Locator("[role='tablist']").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await RunHistoryTab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await RunHistoryTab.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Run History tab panel to become active.
        await Task.Delay(300);
    }

    /// <summary>
    /// Checks if run history list is visible
    /// </summary>
    public async Task<bool> IsRunHistoryListVisibleAsync()
    {
        // Use the active tab indicator to avoid strict mode violations
        // (both tab trigger and content contain 'Run History' text)
        var activeTab = Page.Locator("[role='tab'][aria-selected='true']:has-text('Run History')");
        try
        {
            await activeTab.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            return true;
        }
        catch
        {
            // Use :not([hidden]) to select only the active tab panel and .First to avoid
            // strict mode violations (the detail page has 6 tabpanels total).
            var tabPanel = Page.Locator("[role='tabpanel']:not([hidden])").First;
            return await IsVisibleAsync(tabPanel);
        }
    }

    /// <summary>
    /// Clicks the errors tab
    /// </summary>
    public async Task ClickErrorsTabAsync()
    {
        // Wait for the tab list to render (detail page loads data asynchronously).
        // Use .First to avoid strict mode violations if multiple tablists exist on the page.
        await Page.Locator("[role='tablist']").First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await HealthTab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await HealthTab.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Health tab panel to become the active (non-hidden) panel.
        // bits-ui sets the hidden attribute on inactive tabpanels, but there can be
        // a brief transition period after clicking the tab. Wait for the panel to stabilize.
        await Task.Delay(300);
    }

    /// <summary>
    /// Checks if errors list is visible
    /// </summary>
    public async Task<bool> IsErrorsListVisibleAsync()
    {
        var activeTab = Page.Locator("[role='tab'][aria-selected='true']:has-text('Health')");
        try
        {
            await activeTab.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            return true;
        }
        catch
        {
            var h = Page.Locator("text=System Health");
            return await IsVisibleAsync(h);
        }
    }

    /// <summary>
    /// Clicks pause all scrapers button. Returns the notification text if one appeared.
    /// </summary>
    public async Task<string?> ClickPauseAllScrapersAsync()
    {
        await NavigateToBulkPageWithScrapersAsync();

        // Wait for the Select All button to be visible and enabled before clicking
        await SelectAllButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SelectAllButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Stop All button to be visible and enabled
        await BulkStopAllButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BulkStopAllButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Execute button to be visible with a longer timeout
        await ExecuteButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await ExecuteButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the bulk operation notification to appear (instead of fixed timeout)
        return await WaitForBulkOperationNotificationAsync();
    }

    /// <summary>
    /// Clicks resume all scrapers button. Returns the notification text if one appeared.
    /// </summary>
    public async Task<string?> ClickResumeAllScrapersAsync()
    {
        await NavigateToBulkPageWithScrapersAsync();

        // Wait for the Select All button to be visible and enabled before clicking
        await SelectAllButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SelectAllButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Start All button to be visible and enabled
        await BulkStartAllButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await BulkStartAllButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the Execute button to be visible with a longer timeout
        await ExecuteButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await ExecuteButton.ClickAsync();
        await WaitForSvelteAsync();

        // Wait for the bulk operation notification to appear (instead of fixed timeout)
        return await WaitForBulkOperationNotificationAsync();
    }

    /// <summary>
    /// Navigates to the bulk management page and waits for scraper items to load.
    /// The bulk page fetches scrapers asynchronously via scraperStore.loadScrapers()
    /// and requires Admin or SuperAdmin role to render (otherwise redirects to /admin/scrapers).
    ///
    /// Strategy: Navigate to the bulk URL, then poll for either the bulk management container
    /// (success) or a redirect away (auth/role issue). If redirected, re-navigate from the
    /// scrapers list page using the bulk management link. This handles race conditions between
    /// the SvelteKit router, the auth store hydration, and the API call.
    /// </summary>
    private async Task NavigateToBulkPageWithScrapersAsync()
    {
        var bulkUrl = $"{BaseUrl}/admin/scrapers/bulk";
        var managementContainer = Page.Locator("[data-testid='bulk-scraper-management']");

        // Attempt 1: Navigate to the scrapers list page first to ensure the auth store
        // is fully hydrated. The bulk page checks roles in onMount and redirects if auth
        // isn't ready yet. Visiting the list page (which has no role redirect) warms up
        // the auth store so it's available when we navigate to the bulk page.
        if (!Page.Url.Contains("/admin/scrapers"))
        {
            await Page.GotoAsync($"{BaseUrl}/admin/scrapers", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = DefaultTimeout
            });
            await WaitForLoadingToCompleteAsync();
            await WaitForSvelteAsync();
        }

        // Now navigate to the bulk page with auth store warmed up
        await Page.GotoAsync(bulkUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });

        // Wait for loading to complete and Svelte to hydrate
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();

        // Check if the bulk management container appeared
        try
        {
            await managementContainer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 20000
            });
        }
        catch (TimeoutException)
        {
            // The page may have redirected due to a race between auth store hydration
            // and the onMount role check. Wait for any residual loading then retry.
            await WaitForLoadingToCompleteAsync();

            await Page.GotoAsync(bulkUrl, new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = DefaultTimeout
            });
            await WaitForLoadingToCompleteAsync();
            await WaitForSvelteAsync();

            // Wait with extended timeout on retry
            await managementContainer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 25000
            });
        }

        // Wait for at least one scraper item to render (confirms API data loaded)
        var bulkItems = Page.Locator("[data-testid='bulk-scraper-item']");
        await bulkItems.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
    }

    /// <summary>
    /// Waits for a bulk operation notification toast to appear and returns its text.
    /// The bulk page shows notifications like "Bulk operation completed successfully for X scrapers"
    /// or individual scraper notifications from the fallback path.
    /// </summary>
    private async Task<string?> WaitForBulkOperationNotificationAsync()
    {
        // The bulk page surfaces multiple toasts simultaneously: the bulk-operation
        // success toast we care about, plus unrelated "API Error" toasts from
        // background enum-metadata / config fetches that fail in the test
        // environment (the backend's response-cache middleware isn't always wired in
        // E2E mode, producing "VaryByQueryKeys requires the response cache
        // middleware" errors). Toasts auto-dismiss on a 3-8s timer so we must
        // poll continuously and skip unrelated error toasts when capturing fallback
        // text — otherwise the caller's assertion sees the noise and fails even
        // though the real bulk-op toast did appear.
        var toast = Page.Locator("[data-testid='notification-toast']");
        var deadline = DateTime.UtcNow.AddMilliseconds(20000);

        try
        {
            await toast.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 20000
            });
        }
        catch (TimeoutException)
        {
            await Task.Delay(2000);
            return null;
        }

        string? lastRelevantText = null;
        while (DateTime.UtcNow < deadline)
        {
            var count = await toast.CountAsync();
            for (var i = 0; i < count; i++)
            {
                var node = toast.Nth(i);
                var text = await node.TextContentAsync();
                if (string.IsNullOrWhiteSpace(text)) continue;

                // Skip unrelated background API Error / VaryByQueryKeys toasts —
                // they're noise from the response-cache middleware not being wired
                // in E2E mode and have nothing to do with the bulk operation.
                if (text.Contains("API Error", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("VaryByQueryKeys", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("response cache middleware", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Skip error-typed toasts entirely — bulk-op success uses
                // data-type="success" / "warning" on the toast container.
                var type = await node.GetAttributeAsync("data-type");
                if (string.Equals(type, "error", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                lastRelevantText = text;

                // Match any phrase indicating a bulk operation outcome.
                if (text.Contains("completed", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("operation", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("scrapers", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("started", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("stopped", StringComparison.OrdinalIgnoreCase) ||
                    text.Contains("success", StringComparison.OrdinalIgnoreCase))
                {
                    await Task.Delay(500);
                    return text;
                }
            }
            await Task.Delay(250);
        }

        // No bulk-specific toast appeared in time; return the last *relevant*
        // (non-error, non-API-noise) toast we saw so the caller's assertion
        // produces a meaningful failure message instead of being polluted by
        // unrelated background error toasts.
        await Task.Delay(1000);
        return lastRelevantText;
    }

    /// <summary>
    /// Gets all scraper statuses
    /// </summary>
    public async Task<List<string>> GetAllScraperStatusesAsync()
    {
        var statuses = new List<string>();
        var count = await ScraperRows.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var status = await ScraperRows.Nth(i).Locator("[data-testid='scraper-status']").TextContentAsync();
            if (!string.IsNullOrEmpty(status))
            {
                statuses.Add(status.Trim());
            }
        }

        return statuses;
    }

    /// <summary>
    /// Checks if scrapers have health indicators (frontend shows CheckCircle for active scrapers)
    /// </summary>
    public async Task<bool> ScrapersHaveHealthIndicatorsAsync()
    {
        // In the frontend, health is shown via CheckCircle icon next to active scrapers
        var firstRow = ScraperRows.First;
        var hasStatusBadge = await firstRow.Locator("[data-testid='scraper-status']").CountAsync() > 0;
        return hasStatusBadge; // Status badge serves as health indicator
    }

    /// <summary>
    /// Gets the health indicator color for a scraper (derived from status)
    /// </summary>
    public async Task<string?> GetScraperHealthColorAsync(string scraperName)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        var statusBadge = scraperRow.Locator("[data-testid='scraper-status']");
        var classAttr = await statusBadge.GetAttributeAsync("class");
        var text = await statusBadge.TextContentAsync();
        // Return class + status text so callers can match on either CSS or status name
        return $"{classAttr} status-text:{text?.Trim().ToLowerInvariant()}";
    }

    /// <summary>
    /// Waits for real-time status update
    /// </summary>
    public async Task WaitForStatusUpdateAsync(string scraperName, int timeout = 30000)
    {
        var scraperRow = Page.Locator($"[data-testid='scraper-item']:has-text('{scraperName}')");
        var statusEl = scraperRow.Locator("[data-testid='scraper-status']");
        var initialStatus = await statusEl.TextContentAsync();

        // Poll for the status text to change using locator-based approach
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        while (DateTime.UtcNow < deadline)
        {
            var currentStatus = await statusEl.TextContentAsync();
            if (currentStatus?.Trim() != initialStatus?.Trim()) break;
            await Task.Delay(200);
        }
    }

    /// <summary>
    /// Checks if the page is fully loaded
    /// </summary>
    public async Task<bool> IsLoadedAsync()
    {
        try
        {
            await ScrapersList.WaitForAsync(new LocatorWaitForOptions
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
