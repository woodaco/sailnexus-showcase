using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for the application header/navigation bar
/// </summary>
public class HeaderComponent
{
    private readonly IPage _page;

    public HeaderComponent(IPage page)
    {
        _page = page;
    }

    // Root element - matches the nav element in +layout.svelte
    private ILocator Root => _page.Locator("nav.sticky, nav").First;

    // Logo and branding
    private ILocator Logo => Root.Locator("a[href='/app']").First;
    private ILocator HomeLink => Logo;

    // Navigation links - these are the desktop nav items
    private ILocator NavLinks => Root.Locator("nav.hidden.lg\\:flex a, nav a[href^='/app']");
    private ILocator DashboardLink => Root.Locator("a[href='/app/dashboard']");
    private ILocator BoatsLink => Root.Locator("a[href='/app/boats'], a[href='/app/boat-listings']");
    private ILocator SearchLink => Root.Locator("a[href='/app/boats'], a[href='/app/boat-listings']"); // Same as boats
    private ILocator AlertsLink => Root.Locator("a[href='/app/alerts']");
    private ILocator FavoritesLink => Root.Locator("a[href='/app/favorites']");
    private ILocator CompareLink => Root.Locator("a[href='/app/comparison']");
    private ILocator AdminLink => Root.Locator("a[href='/admin']");

    // Search bar in header - there's a search button but not a full search bar
    private ILocator SearchButton => Root.Locator("button:has-text('Ctrl+K')");

    // User menu - matches UserMenu.svelte structure
    private ILocator UserMenuButton => Root.Locator("[data-testid='header-user-menu-button'], [data-testid='user-menu'] button").First;
    private ILocator UserMenuDropdown => _page.Locator("[data-testid='user-dropdown']");
    private ILocator UserAvatar => Root.Locator("[data-testid='user-avatar']");
    private ILocator UserName => UserMenuDropdown.Locator("[data-testid='user-name']");

    // User menu items - matches UserMenu.svelte dropdown items
    private ILocator ProfileMenuItem => UserMenuDropdown.Locator("button:has-text('Dashboard')");
    private ILocator SettingsMenuItem => UserMenuDropdown.Locator("[data-testid='menu-settings'], button:has-text('Settings')");
    private ILocator LogoutMenuItem => UserMenuDropdown.Locator("[data-testid='menu-logout'], button:has-text('Sign Out')");

    // Authentication buttons (when not logged in) - not present in app header
    private ILocator LoginButton => _page.Locator("a[href*='login'], button:has-text('Login')");
    private ILocator RegisterButton => _page.Locator("a[href*='register'], button:has-text('Register')");

    // Notifications - NotificationDropdown component
    private ILocator NotificationBell => Root.Locator("button[aria-label*='notification']");
    private ILocator NotificationBadge => NotificationBell.Locator(".badge, [class*='badge']");
    private ILocator NotificationDropdown => _page.Locator("[data-testid='notification-dropdown']");

    // Mobile menu - uses Menu/X icons from lucide-svelte
    private ILocator MobileMenuButton => Root.Locator("button.lg\\:hidden");
    private ILocator MobileMenu => _page.Locator("div.xlp\\:hidden, div[class*='grid grid-cols-2']");

    /// <summary>
    /// Checks if the header is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Clicks the logo to navigate home
    /// </summary>
    public async Task ClickLogoAsync()
    {
        await Logo.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Clicks the home link
    /// </summary>
    public async Task ClickHomeAsync()
    {
        if (await HomeLink.CountAsync() > 0)
        {
            await HomeLink.ClickAsync();
        }
        else
        {
            await ClickLogoAsync();
        }
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to boats/listings page
    /// </summary>
    public async Task NavigateToBoatsAsync()
    {
        await BoatsLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to search page
    /// </summary>
    public async Task NavigateToSearchAsync()
    {
        await SearchLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to alerts page
    /// </summary>
    public async Task NavigateToAlertsAsync()
    {
        await AlertsLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to favorites page
    /// </summary>
    public async Task NavigateToFavoritesAsync()
    {
        await FavoritesLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to compare page
    /// </summary>
    public async Task NavigateToCompareAsync()
    {
        await CompareLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to admin page
    /// </summary>
    public async Task NavigateToAdminAsync()
    {
        await AdminLink.First.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Clicks a navigation link by text
    /// </summary>
    public async Task ClickNavLinkAsync(string linkText)
    {
        var link = NavLinks.Filter(new LocatorFilterOptions { HasText = linkText }).First;
        await link.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Gets all navigation link texts
    /// </summary>
    public async Task<List<string>> GetNavLinksAsync()
    {
        var links = new List<string>();
        var count = await NavLinks.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await NavLinks.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                links.Add(text.Trim());
            }
        }

        return links;
    }

    /// <summary>
    /// Clicks the search button (Ctrl+K) - actual search happens on boat listings page
    /// </summary>
    public async Task OpenSearchAsync()
    {
        if (await SearchButton.CountAsync() > 0)
        {
            await SearchButton.ClickAsync();
        }
    }

    /// <summary>
    /// Checks if the search button is visible
    /// </summary>
    public async Task<bool> IsSearchButtonVisibleAsync()
    {
        return await SearchButton.IsVisibleAsync();
    }

    /// <summary>
    /// Opens the user menu dropdown
    /// </summary>
    public async Task OpenUserMenuAsync()
    {
        await UserMenuButton.ClickAsync();
        await UserMenuDropdown.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
    }

    /// <summary>
    /// Closes the user menu dropdown
    /// </summary>
    public async Task CloseUserMenuAsync()
    {
        if (await UserMenuDropdown.IsVisibleAsync())
        {
            await _page.Keyboard.PressAsync("Escape");
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Navigates to user profile
    /// </summary>
    public async Task NavigateToProfileAsync()
    {
        await OpenUserMenuAsync();
        await ProfileMenuItem.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Navigates to user settings
    /// </summary>
    public async Task NavigateToSettingsAsync()
    {
        await OpenUserMenuAsync();
        await SettingsMenuItem.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Logs out the current user
    /// </summary>
    public async Task LogoutAsync()
    {
        await OpenUserMenuAsync();
        await LogoutMenuItem.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Clicks the login button
    /// </summary>
    public async Task ClickLoginAsync()
    {
        await LoginButton.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Clicks the register button
    /// </summary>
    public async Task ClickRegisterAsync()
    {
        await RegisterButton.ClickAsync();
        await WaitForNavigationAsync();
    }

    /// <summary>
    /// Checks if the user is logged in (user menu is visible)
    /// </summary>
    public async Task<bool> IsLoggedInAsync()
    {
        return await UserMenuButton.IsVisibleAsync() || await UserAvatar.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if the login button is visible (user is not logged in)
    /// </summary>
    public async Task<bool> IsLoggedOutAsync()
    {
        return await LoginButton.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the displayed user name
    /// </summary>
    public async Task<string?> GetUserNameAsync()
    {
        if (await UserName.CountAsync() > 0)
        {
            return await UserName.TextContentAsync();
        }

        // Try to get from user menu button if it shows the name
        var buttonText = await UserMenuButton.TextContentAsync();
        return !string.IsNullOrEmpty(buttonText) ? buttonText.Trim() : null;
    }

    /// <summary>
    /// Opens the notification dropdown
    /// </summary>
    public async Task OpenNotificationsAsync()
    {
        await NotificationBell.ClickAsync();
        await NotificationDropdown.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
    }

    /// <summary>
    /// Closes the notification dropdown
    /// </summary>
    public async Task CloseNotificationsAsync()
    {
        if (await NotificationDropdown.IsVisibleAsync())
        {
            await _page.Keyboard.PressAsync("Escape");
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Gets the notification count from the badge
    /// </summary>
    public async Task<int> GetNotificationCountAsync()
    {
        if (await NotificationBadge.CountAsync() == 0)
        {
            return 0;
        }

        var badgeText = await NotificationBadge.TextContentAsync();
        if (string.IsNullOrEmpty(badgeText))
        {
            return 0;
        }

        // Handle "9+" or similar
        badgeText = badgeText.Trim().Replace("+", "");

        if (int.TryParse(badgeText, out var count))
        {
            return count;
        }

        return 0;
    }

    /// <summary>
    /// Checks if there are unread notifications
    /// </summary>
    public async Task<bool> HasUnreadNotificationsAsync()
    {
        return await NotificationBadge.IsVisibleAsync() && await GetNotificationCountAsync() > 0;
    }

    /// <summary>
    /// Opens the mobile menu
    /// </summary>
    public async Task OpenMobileMenuAsync()
    {
        if (await MobileMenuButton.IsVisibleAsync())
        {
            await MobileMenuButton.ClickAsync();
            await MobileMenu.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
    }

    /// <summary>
    /// Closes the mobile menu
    /// </summary>
    public async Task CloseMobileMenuAsync()
    {
        if (await MobileMenu.IsVisibleAsync())
        {
            await MobileMenuButton.ClickAsync();
            await WaitForAnimationAsync();
        }
    }

    /// <summary>
    /// Checks if the mobile menu button is visible (indicates mobile viewport)
    /// </summary>
    public async Task<bool> IsMobileViewAsync()
    {
        return await MobileMenuButton.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if the admin link is visible (user has admin access)
    /// </summary>
    public async Task<bool> IsAdminVisibleAsync()
    {
        return await AdminLink.CountAsync() > 0 && await AdminLink.First.IsVisibleAsync();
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
