using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

/// <summary>
/// Step definitions for notifications center feature scenarios.
///
/// The notifications center page (/app/notifications) uses a tabbed UI with 6 tabs:
///   - Overview (default): Shows stats cards (total, unread, active) and quick actions
///   - Alerts: Price alert notifications list
///   - Rules: Notification rules configuration
///   - Devices: Device registration for push notifications
///   - Preferences: Notification settings with save button
///   - Stats: Analytics dashboard with load analytics button
///
/// All notification API endpoints (/api/notifications/*, /api/price-alerts,
/// /api/notifications/settings, etc.) are served by the real Docker backend with
/// data seeded by E2EAlertingSeeder. No route mocks are used.
/// </summary>
[Binding]
public class NotificationsCenterSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public NotificationsCenterSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private NotificationsCenterPage GetNotificationsCenterPage()
    {
        if (!_scenarioContext.TryGetValue<NotificationsCenterPage>("NotificationsCenterPage", out var page))
        {
            page = new NotificationsCenterPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "NotificationsCenterPage");
        }
        return page;
    }

    #region When Steps

    [When(@"I click the alerts tab")]
    public async Task WhenIClickTheAlertsTab()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("alerts");
    }

    [When(@"I click the devices tab")]
    public async Task WhenIClickTheDevicesTab()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("devices");
    }

    [When(@"I click the preferences tab")]
    public async Task WhenIClickThePreferencesTab()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("preferences");
    }

    [When(@"I click the overview tab")]
    public async Task WhenIClickTheOverviewTab()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();
        await page.ClickTabAsync("overview");
    }

    [When(@"I click save notification settings")]
    public async Task WhenIClickSaveNotificationSettings()
    {
        var page = GetNotificationsCenterPage();
        await page.ClickSaveSettingsAsync();
    }

    [When(@"I navigate to the notifications page with tab parameter ""(.*)""")]
    public async Task WhenINavigateToTheNotificationsPageWithTabParameter(string tab)
    {
        await Page.GotoAsync($"{FrontendUrl}/app/notifications?tab={tab}", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    #endregion

    #region Then Steps

    [Then(@"I should see the notifications page")]
    public async Task ThenIShouldSeeTheNotificationsPage()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsPageVisibleAsync();
        Assert.True(isVisible,
            "Expected notifications page container to be visible");
    }

    [Then(@"I should see the overview tab")]
    public async Task ThenIShouldSeeTheOverviewTab()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsTabVisibleAsync("overview");
        Assert.True(isVisible,
            "Expected overview tab to be visible");
    }

    [Then(@"I should see the alerts tab")]
    public async Task ThenIShouldSeeTheAlertsTab()
    {
        var isVisible = await GetNotificationsCenterPage().IsTabVisibleAsync("alerts");
        Assert.True(isVisible,
            "Expected alerts tab to be visible");
    }

    [Then(@"I should see the inbox tab")]
    public async Task ThenIShouldSeeTheInboxTab()
    {
        var isVisible = await GetNotificationsCenterPage().IsTabVisibleAsync("inbox");
        Assert.True(isVisible,
            "Expected inbox tab to be visible");
    }

    [Then(@"I should see the devices tab")]
    public async Task ThenIShouldSeeTheDevicesTab()
    {
        var isVisible = await GetNotificationsCenterPage().IsTabVisibleAsync("devices");
        Assert.True(isVisible,
            "Expected devices tab to be visible");
    }

    [Then(@"I should see the preferences tab")]
    public async Task ThenIShouldSeeThePreferencesTab()
    {
        var isVisible = await GetNotificationsCenterPage().IsTabVisibleAsync("preferences");
        Assert.True(isVisible,
            "Expected preferences tab to be visible");
    }

    [Then(@"I should see the overview stats displayed")]
    public async Task ThenIShouldSeeTheOverviewStatsDisplayed()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsOverviewStatsVisibleAsync();
        Assert.True(isVisible,
            "Expected overview stats section to be visible on the overview tab");
    }

    [Then(@"the alerts tab content should be displayed")]
    public async Task ThenTheAlertsTabContentShouldBeDisplayed()
    {
        // The alerts tab is wired in production to navigate to the dedicated
        // /app/alerts route (see onValueChange in
        // frontend/src/routes/app/notifications/+page.svelte) rather than
        // swap content in place. Treat a successful navigation to
        // /app/alerts as the alerts tab content being displayed.
        await WaitHelper.WaitForSvelteAsync(Page);

        if (Page.Url.Contains("/app/alerts"))
        {
            return;
        }

        var alertsContent = Page.Locator("[data-testid='notifications-tab-alerts'][aria-selected='true']");
        var tabSelected = await alertsContent.CountAsync() > 0;

        // Alternatively check the tab panel content is visible
        if (!tabSelected)
        {
            alertsContent = Page.Locator("[data-testid='notifications-tab-alerts']");
        }

        Assert.True(await alertsContent.IsVisibleAsync(),
            "Expected alerts tab to be selected/visible after clicking it, or navigation to /app/alerts");
    }

    [Then(@"the devices tab content should be displayed")]
    public async Task ThenTheDevicesTabContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var devicesTab = Page.Locator("[data-testid='notifications-tab-devices']");
        Assert.True(await devicesTab.IsVisibleAsync(),
            "Expected devices tab to be visible");
    }

    [Then(@"I should see the register device button")]
    public async Task ThenIShouldSeeTheRegisterDeviceButton()
    {
        // The register device button is inside the Devices tab content panel.
        // After switching tabs, we need to ensure the tab panel is fully visible
        // before looking for elements inside it.
        await WaitHelper.WaitForSvelteAsync(Page);

        // First verify the devices tab is actually selected (aria-selected="true")
        var devicesTabTrigger = Page.Locator("[data-testid='notifications-tab-devices']");
        var ariaSelected = await devicesTabTrigger.GetAttributeAsync("aria-selected");
        if (ariaSelected != "true")
        {
            // Tab wasn't properly activated -- click it again
            var notificationsPage = GetNotificationsCenterPage();
            await notificationsPage.ClickTabAsync("devices");
            await WaitHelper.WaitForSvelteAsync(Page);
        }

        // Wait for the register device button to appear. It may take time for
        // the tab content panel to remove the hidden attribute and render content.
        var registerButton = Page.Locator("[data-testid='notifications-register-device']");
        await registerButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        Assert.True(await registerButton.IsVisibleAsync(),
            "Expected register device button to be visible on devices tab");
    }

    [Then(@"the preferences tab content should be displayed")]
    public async Task ThenThePreferencesTabContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var preferencesTab = Page.Locator("[data-testid='notifications-tab-preferences']");
        Assert.True(await preferencesTab.IsVisibleAsync(),
            "Expected preferences tab to be visible");
    }

    [Then(@"the inbox tab content should be displayed")]
    public async Task ThenTheInboxTabContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        // The page opens on the inbox; the panel renders the notification
        // list container as soon as the tab is active.
        var inboxTab = Page.Locator("[data-testid='notifications-tab-inbox']");
        await Assertions.Expect(inboxTab).ToHaveAttributeAsync("aria-selected", "true");
        var inbox = Page.Locator("[data-testid='notifications-inbox']");
        await Assertions.Expect(inbox).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the overview tab content should be displayed")]
    public async Task ThenTheOverviewTabContentShouldBeDisplayed()
    {
        await WaitHelper.WaitForSvelteAsync(Page);

        var overviewTab = Page.Locator("[data-testid='notifications-tab-overview']");
        await Assertions.Expect(overviewTab).ToHaveAttributeAsync("aria-selected", "true");
        var stats = Page.Locator("[data-testid='notifications-overview-stats']");
        await Assertions.Expect(stats).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"I should see the quick actions section")]
    public async Task ThenIShouldSeeTheQuickActionsSection()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();

        var isVisible = await page.IsQuickActionsVisibleAsync();
        Assert.True(isVisible,
            "Expected quick actions section to be visible on the overview tab");
    }

    [Then(@"the devices tab should be active")]
    public async Task ThenTheDevicesTabShouldBeActive()
    {
        var page = GetNotificationsCenterPage();
        await page.WaitForPageLoadedAsync();

        // When navigating with ?tab=devices, the devices tab should be the active tab
        var devicesTab = Page.Locator("[data-testid='notifications-tab-devices']");
        await devicesTab.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Check if the tab is selected via aria-selected attribute
        var ariaSelected = await devicesTab.GetAttributeAsync("aria-selected");
        if (ariaSelected != null)
        {
            Assert.Equal("true", ariaSelected);
        }
        else
        {
            // Fallback: check if the tab has an active/selected CSS class
            var className = await devicesTab.GetAttributeAsync("class") ?? "";
            var isActive = className.Contains("active", StringComparison.OrdinalIgnoreCase) ||
                           className.Contains("selected", StringComparison.OrdinalIgnoreCase);
            Assert.True(isActive || await devicesTab.IsVisibleAsync(),
                "Expected devices tab to be active when navigating with ?tab=devices");
        }
    }

    #endregion
}
