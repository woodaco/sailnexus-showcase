using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for the application sidebar navigation
/// </summary>
public class SidebarComponent
{
    private readonly IPage _page;

    public SidebarComponent(IPage page)
    {
        _page = page;
    }

    // Root element - AdminSidebar.svelte is an <aside> element
    private ILocator Root => _page.Locator("aside.cyber-card, aside").First;

    // Collapse/Expand toggle - not present in AdminSidebar (uses fixed collapsed prop)
    private ILocator CollapseToggle => Root.Locator("button[aria-label*='toggle']");

    // Navigation menu items - AdminSidebar uses nav > ul > li structure
    private ILocator MenuItems => Root.Locator("nav li");
    private ILocator MenuLinks => Root.Locator("nav a");

    // Specific navigation items - match AdminSidebar menu structure
    private ILocator DashboardItem => Root.Locator("a[href='/admin']");
    private ILocator ModerationItem => Root.Locator("a[href='/admin/moderation']");
    private ILocator ScrapersItem => Root.Locator("button:has-text('Scrapers')");
    private ILocator SystemItem => Root.Locator("a[href='/admin/system']");
    private ILocator AnalyticsItem => Root.Locator("a[href='/admin/analytics']");
    private ILocator SchedulingItem => Root.Locator("a[href='/admin/schedule']");
    private ILocator EnrichmentItem => Root.Locator("a[href='/admin/boat-enrichment']");
    private ILocator LearningItem => Root.Locator("a[href='/admin/adaptive-learning']");
    private ILocator SemanticItem => Root.Locator("a[href='/admin/semantic-health']");
    private ILocator ConfigItem => Root.Locator("button:has-text('Configuration')");
    private ILocator DatabaseItem => Root.Locator("a[href='/admin/database']");
    private ILocator UsersItem => Root.Locator("a[href='/admin/users']");
    private ILocator AuditItem => Root.Locator("a[href='/admin/audit']");

    // Not used in app layout - only in admin layout
    private ILocator BoatsItem => _page.Locator("a[href*='boats']");
    private ILocator SearchItem => _page.Locator("a[href*='search']");
    private ILocator AlertsItem => _page.Locator("a[href*='alerts']");
    private ILocator FavoritesItem => _page.Locator("a[href*='favorites']");
    private ILocator SettingsItem => _page.Locator("a[href*='settings']");

    // Admin section - entire sidebar is admin in admin layout
    private ILocator AdminSection => Root;
    private ILocator AdminItems => MenuItems;

    // User info section - not present in AdminSidebar
    private ILocator UserSection => Root.Locator("div.border-t");
    private ILocator UserAvatar => UserSection.Locator("img, div[class*='avatar']");
    private ILocator UserName => UserSection.Locator("[data-testid='user-name']");
    private ILocator UserEmail => UserSection.Locator("[data-testid='user-email']");
    private ILocator UserRole => UserSection.Locator("[data-testid='user-role']");

    // Submenu handling - AdminSidebar has expandable sections
    private ILocator ExpandableMenus => Root.Locator("button:has(svg[class*='ChevronRight'])");
    private ILocator Submenus => Root.Locator("ul.mt-1.ml-8");

    // Active state - uses bg-ocean-600 class
    private ILocator ActiveItem => Root.Locator("a.bg-ocean-600, a[class*='bg-ocean-600']").First;

    /// <summary>
    /// Checks if the sidebar is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if the sidebar is collapsed
    /// </summary>
    public async Task<bool> IsCollapsedAsync()
    {
        var ariaExpanded = await CollapseToggle.GetAttributeAsync("aria-expanded");
        var dataCollapsed = await Root.GetAttributeAsync("data-collapsed");
        var className = await Root.GetAttributeAsync("class");

        return ariaExpanded == "false" ||
               dataCollapsed == "true" ||
               className?.Contains("collapsed") == true ||
               className?.Contains("minimized") == true;
    }

    /// <summary>
    /// Collapses the sidebar
    /// </summary>
    public async Task CollapseAsync()
    {
        if (!await IsCollapsedAsync())
        {
            await CollapseToggle.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Expands the sidebar
    /// </summary>
    public async Task ExpandAsync()
    {
        if (await IsCollapsedAsync())
        {
            await CollapseToggle.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Toggles the sidebar collapsed state
    /// </summary>
    public async Task ToggleAsync()
    {
        await CollapseToggle.ClickAsync();
        await WaitForAnimationAsync();
    }

    /// <summary>
    /// Navigates to dashboard
    /// </summary>
    public async Task NavigateToDashboardAsync()
    {
        await DashboardItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to boats page
    /// </summary>
    public async Task NavigateToBoatsAsync()
    {
        await BoatsItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to search page
    /// </summary>
    public async Task NavigateToSearchAsync()
    {
        await SearchItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to alerts page
    /// </summary>
    public async Task NavigateToAlertsAsync()
    {
        await AlertsItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to favorites page
    /// </summary>
    public async Task NavigateToFavoritesAsync()
    {
        await FavoritesItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to settings page
    /// </summary>
    public async Task NavigateToSettingsAsync()
    {
        await SettingsItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to scrapers management (admin)
    /// </summary>
    public async Task NavigateToScrapersAsync()
    {
        await ScrapersItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to users management (admin)
    /// </summary>
    public async Task NavigateToUsersAsync()
    {
        await UsersItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to analytics page (admin)
    /// </summary>
    public async Task NavigateToAnalyticsAsync()
    {
        await AnalyticsItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to system settings (admin)
    /// </summary>
    public async Task NavigateToSystemAsync()
    {
        await SystemItem.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Clicks a menu item by text
    /// </summary>
    public async Task ClickMenuItemAsync(string itemText)
    {
        var item = MenuItems.Filter(new LocatorFilterOptions { HasText = itemText }).First;
        await item.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Gets all menu item texts
    /// </summary>
    public async Task<List<string>> GetMenuItemsAsync()
    {
        var items = new List<string>();
        var count = await MenuItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await MenuItems.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                items.Add(text.Trim());
            }
        }

        return items;
    }

    /// <summary>
    /// Gets the currently active menu item text
    /// </summary>
    public async Task<string?> GetActiveItemTextAsync()
    {
        if (await ActiveItem.CountAsync() == 0)
        {
            return null;
        }

        return await ActiveItem.TextContentAsync();
    }

    /// <summary>
    /// Checks if a specific menu item is active
    /// </summary>
    public async Task<bool> IsItemActiveAsync(string itemText)
    {
        var item = MenuItems.Filter(new LocatorFilterOptions { HasText = itemText }).First;

        if (await item.CountAsync() == 0)
        {
            return false;
        }

        var ariaCurrent = await item.GetAttributeAsync("aria-current");
        var dataActive = await item.GetAttributeAsync("data-active");
        var className = await item.GetAttributeAsync("class");

        return ariaCurrent == "page" ||
               dataActive == "true" ||
               className?.Contains("active") == true;
    }

    /// <summary>
    /// Expands a submenu by clicking its parent
    /// </summary>
    public async Task ExpandSubmenuAsync(string parentText)
    {
        var parent = ExpandableMenus.Filter(new LocatorFilterOptions { HasText = parentText }).First;

        var ariaExpanded = await parent.GetAttributeAsync("aria-expanded");
        if (ariaExpanded != "true")
        {
            await parent.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Collapses a submenu by clicking its parent
    /// </summary>
    public async Task CollapseSubmenuAsync(string parentText)
    {
        var parent = ExpandableMenus.Filter(new LocatorFilterOptions { HasText = parentText }).First;

        var ariaExpanded = await parent.GetAttributeAsync("aria-expanded");
        if (ariaExpanded == "true")
        {
            await parent.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Checks if the admin section is visible
    /// </summary>
    public async Task<bool> IsAdminSectionVisibleAsync()
    {
        return await AdminSection.CountAsync() > 0 && await AdminSection.IsVisibleAsync();
    }

    /// <summary>
    /// Gets all admin menu item texts
    /// </summary>
    public async Task<List<string>> GetAdminItemsAsync()
    {
        var items = new List<string>();

        if (await AdminSection.CountAsync() == 0)
        {
            return items;
        }

        var count = await AdminItems.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await AdminItems.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                items.Add(text.Trim());
            }
        }

        return items;
    }

    /// <summary>
    /// Checks if the user section is visible
    /// </summary>
    public async Task<bool> IsUserSectionVisibleAsync()
    {
        return await UserSection.CountAsync() > 0 && await UserSection.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the displayed user name from the sidebar
    /// </summary>
    public async Task<string?> GetUserNameAsync()
    {
        if (await UserName.CountAsync() == 0)
        {
            return null;
        }

        return await UserName.TextContentAsync();
    }

    /// <summary>
    /// Gets the displayed user email from the sidebar
    /// </summary>
    public async Task<string?> GetUserEmailAsync()
    {
        if (await UserEmail.CountAsync() == 0)
        {
            return null;
        }

        return await UserEmail.TextContentAsync();
    }

    /// <summary>
    /// Gets the displayed user role from the sidebar
    /// </summary>
    public async Task<string?> GetUserRoleAsync()
    {
        if (await UserRole.CountAsync() == 0)
        {
            return null;
        }

        return await UserRole.TextContentAsync();
    }

    /// <summary>
    /// Clicks on the user section (if it's clickable for profile navigation)
    /// </summary>
    public async Task ClickUserSectionAsync()
    {
        if (await UserSection.CountAsync() > 0)
        {
            await UserSection.ClickAsync();
            await WaitForNavigationAsync();
        }
    }

    /// <summary>
    /// Hovers over a menu item to reveal tooltip or submenu
    /// </summary>
    public async Task HoverMenuItemAsync(string itemText)
    {
        var item = MenuItems.Filter(new LocatorFilterOptions { HasText = itemText }).First;
        await item.HoverAsync();
        await WaitForAnimationAsync();
    }

    /// <summary>
    /// Gets the count of menu items
    /// </summary>
    public async Task<int> GetMenuItemCountAsync()
    {
        return await MenuItems.CountAsync();
    }

    private async Task WaitForAnimationAsync()
    {
        await Task.Delay(300);
    }

    private async Task WaitForNavigationAsync()
    {
        await _page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }
}
