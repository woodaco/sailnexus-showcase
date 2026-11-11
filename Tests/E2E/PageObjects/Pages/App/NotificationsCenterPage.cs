using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the notifications center page (/app/notifications).
/// Manages notification tabs, settings, devices, and analytics.
/// </summary>
public class NotificationsCenterPage : BasePage
{
    public override string Path => "/app/notifications";

    public NotificationsCenterPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='notifications-page']");

    // Tab triggers
    private ILocator TabInbox => Page.Locator("[data-testid='notifications-tab-inbox']");
    private ILocator TabOverview => Page.Locator("[data-testid='notifications-tab-overview']");
    private ILocator TabAlerts => Page.Locator("[data-testid='notifications-tab-alerts']");
    private ILocator TabDevices => Page.Locator("[data-testid='notifications-tab-devices']");
    private ILocator TabPreferences => Page.Locator("[data-testid='notifications-tab-preferences']");

    // Quick actions
    private ILocator QuickActions => Page.Locator("[data-testid='notifications-quick-actions']");

    // Stats
    private ILocator StatActive => Page.Locator("[data-testid='notifications-stat-active']");
    private ILocator OverviewStats => Page.Locator("[data-testid='notifications-overview-stats']");

    // Action buttons
    private ILocator RegisterDeviceButton => Page.Locator("[data-testid='notifications-register-device']");
    private ILocator SaveSettingsButton => Page.Locator("[data-testid='notifications-save-settings']");

    public async Task WaitForPageLoadedAsync()
    {
        await PageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 30000
        });
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickTabAsync(string tabName)
    {
        var tab = tabName.ToLowerInvariant() switch
        {
            "inbox" => TabInbox,
            "overview" => TabOverview,
            "alerts" or "price-alerts" or "price alerts" => TabAlerts,
            "devices" => TabDevices,
            "preferences" => TabPreferences,
            _ => Page.Locator($"[data-testid='notifications-tab-{tabName.ToLowerInvariant()}']")
        };

        // Map tab name to the Svelte Tabs.Content value attribute.
        // bits-ui v2 renders tab panels as <div role="tabpanel"> with a data-value attribute
        // matching the Tabs.Content value prop.
        var contentValue = tabName.ToLowerInvariant() switch
        {
            "alerts" or "price-alerts" or "price alerts" => "price-alerts",
            _ => tabName.ToLowerInvariant()
        };

        var testIdSuffix = tabName.ToLowerInvariant() switch
        {
            "alerts" or "price-alerts" or "price alerts" => "alerts",
            _ => tabName.ToLowerInvariant()
        };

        await tab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        // Special case: the "alerts" tab is wired to navigate the user to the
        // dedicated /app/alerts route via onValueChange, rather than swapping
        // tab content in-place. After the click the notifications page (and
        // therefore the tab trigger element) is unmounted, so the in-place
        // content-panel detection below would hang on the post-navigation
        // page. Click once and return — callers verify the navigation result.
        if (testIdSuffix == "alerts")
        {
            await tab.ScrollIntoViewIfNeededAsync();
            await tab.ClickAsync();
            try
            {
                await Page.WaitForURLAsync("**/app/alerts**", new PageWaitForURLOptions
                {
                    Timeout = 10000
                });
            }
            catch (TimeoutException)
            {
                // If the navigation didn't fire for some reason, fall through
                // to standard tab activation below.
            }
            await WaitForSvelteAsync();
            if (Page.Url.Contains("/app/alerts"))
            {
                return;
            }
        }

        // bits-ui Tabs.Content uses hidden attribute on inactive panels.
        // Try multiple selector strategies for the content panel since bits-ui
        // rendering may vary by version.
        var contentPanel = Page.Locator(
            $"div[role='tabpanel'][data-value='{contentValue}']:not([hidden]), " +
            $"div[data-value='{contentValue}'][data-state='active']");

        // Attempt 1: Standard click
        await tab.ScrollIntoViewIfNeededAsync();
        await tab.ClickAsync();
        await WaitForSvelteAsync();
        if (await WaitForTabContentActiveAsync(contentPanel, 3000)) return;

        // Attempt 2: Force click (bypasses transient overlays)
        await tab.ClickAsync();
        await WaitForSvelteAsync();
        if (await WaitForTabContentActiveAsync(contentPanel, 3000)) return;

        // Attempt 3: JavaScript-driven activation.
        // bits-ui tabs respond to both focus and click. Use JS to simulate both,
        // plus dispatch keyboard Enter to trigger activation mode.
        await Page.EvaluateAsync(@"(sel) => {
            const el = document.querySelector(sel);
            if (el) {
                el.focus();
                el.click();
                el.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
            }
        }", $"[data-testid='notifications-tab-{testIdSuffix}']");
        await WaitForSvelteAsync();
        if (await WaitForTabContentActiveAsync(contentPanel, 2000)) return;
        await WaitForSvelteAsync();

        // Attempt 4: If the panel is still not visible, try setting the tab value directly
        // by clicking the trigger via Playwright's dispatchEvent which is CSP-safe
        if (!await WaitForTabContentActiveAsync(contentPanel, 1000))
        {
            await tab.DispatchEventAsync("pointerdown");
            await Task.Delay(50);
            await tab.DispatchEventAsync("pointerup");
            await Task.Delay(50);
            await tab.DispatchEventAsync("click");
            await WaitForSvelteAsync();
            await WaitForTabContentActiveAsync(contentPanel, 3000);
        }
    }

    private async Task<bool> WaitForTabContentActiveAsync(ILocator contentPanel, int timeout = 3000)
    {
        try
        {
            await contentPanel.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = timeout
            });
            return true;
        }
        catch (TimeoutException)
        {
            return false;
        }
    }

    public async Task<bool> IsTabVisibleAsync(string tabName)
    {
        var tab = Page.Locator($"[data-testid='notifications-tab-{tabName.ToLowerInvariant()}']");
        return await IsVisibleAsync(tab, timeout: 5000);
    }

    public async Task<string?> GetStatActiveAsync()
    {
        return await GetTextContentAsync(StatActive);
    }

    public async Task<bool> IsOverviewStatsVisibleAsync()
    {
        return await IsVisibleAsync(OverviewStats, timeout: 10000);
    }

    public async Task ClickSaveSettingsAsync()
    {
        // The save settings button is inside the Preferences tab panel and is gated
        // by {#if !localSettings} in the frontend. The button only renders once
        // notificationStore.settings is loaded (triggering $effect to populate
        // localSettings). First verify the preferences tab is active.
        var preferencesTab = Page.Locator("[data-testid='notifications-tab-preferences']");
        var ariaSelected = await preferencesTab.GetAttributeAsync("aria-selected");
        if (ariaSelected != "true")
        {
            // Tab wasn't properly activated -- click it again
            await ClickTabAsync("preferences");
        }

        // Wait for the save settings button to be visible with extended timeout.
        // The button depends on API data being loaded and processed by Svelte reactivity.
        await SaveSettingsButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 20000
        });
        await SaveSettingsButton.ScrollIntoViewIfNeededAsync();
        await Task.Delay(200);
        await SaveSettingsButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsRegisterDeviceVisibleAsync()
    {
        return await IsVisibleAsync(RegisterDeviceButton, timeout: 5000);
    }

    public async Task ClickRegisterDeviceAsync()
    {
        await RegisterDeviceButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsQuickActionsVisibleAsync()
    {
        return await IsVisibleAsync(QuickActions, timeout: 5000);
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }
}
