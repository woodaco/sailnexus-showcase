using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Base;

/// <summary>
/// Base class for all page objects providing common functionality.
/// Implements waiting strategies for Svelte reactivity and loading states.
/// </summary>
public abstract class BasePage
{
    protected readonly IPage Page;
    protected readonly string BaseUrl;

    // Default timeout for element interactions
    protected const int DefaultTimeout = 30000;

    // Selectors for common loading indicators.
    // Includes .animate-spin for Lucide icon spinners (Loader2) used in Svelte components.
    protected const string LoadingSpinnerSelector = "[data-testid='loading-spinner'], .loading-spinner, [aria-busy='true'], .animate-spin";
    protected const string SkeletonSelector = "[data-testid='skeleton'], .skeleton";
    protected const string LoadingOverlaySelector = "[data-testid='loading-overlay'], .loading-overlay";

    protected BasePage(IPage page, string baseUrl)
    {
        Page = page;
        BaseUrl = baseUrl;
    }

    /// <summary>
    /// Abstract property for the page path (e.g., "/login", "/boats")
    /// </summary>
    public abstract string Path { get; }

    /// <summary>
    /// Full URL for the page
    /// </summary>
    public string Url => $"{BaseUrl}{Path}";

    /// <summary>
    /// Navigates to this page
    /// </summary>
    /// <remarks>
    /// Firefox under Playwright occasionally never reports DOMContentLoaded
    /// for a navigation even though the server answered: CI run 36529288901
    /// (shard-1, "Account lockout after multiple failed MFA attempts") timed
    /// out after 30s on the first goto of a fresh page to /login, while the
    /// next scenario on the same browser and stack navigated in under a
    /// second (runner load ~25 on 16 cores). It is the same wedge
    /// <see cref="Helpers.WaitHelper.OpenPageAsync"/> and
    /// <see cref="Helpers.WaitHelper.ReloadPageAsync"/> guard against, so a
    /// timed-out navigation is issued once more before the step fails. A GET
    /// of a page URL is idempotent, and a second timeout still fails loudly.
    /// </remarks>
    public virtual async Task NavigateAsync()
    {
        var options = new PageGotoOptions
        {
            // Use Load instead of NetworkIdle: Vite dev server keeps an HMR WebSocket
            // permanently open, so NetworkIdle never fires in dev mode.
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        };
        try
        {
            await Page.GotoAsync(Url, options);
        }
        catch (System.TimeoutException ex)
        {
            Console.WriteLine($"[E2E] Navigation to {Url} wedged ({ex.Message.Split('\n')[0]}); retrying once");
            await Page.GotoAsync(Url, options);
        }
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Waits for the page to fully load (no spinners, skeletons, or loading states)
    /// </summary>
    public virtual async Task WaitForPageLoadAsync()
    {
        // Wait for DOM content to be loaded (not NetworkIdle - Vite HMR WebSocket prevents it)
        await Page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);

        // Wait for any loading spinners to disappear
        await WaitForLoadingToCompleteAsync();

        // Wait for Svelte hydration to complete
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Waits for Svelte to complete hydration and reactivity updates
    /// </summary>
    protected async Task WaitForSvelteAsync()
    {
        // Local Task.Delay — page.WaitForTimeoutAsync is a Playwright
        // RPC roundtrip, and a wedged Firefox content process makes
        // that call hang indefinitely with no client-side timeout. The
        // 150ms pause is purely wall-clock to let Svelte's RAF
        // reactivity settle; no browser interaction needed.
        await Task.Delay(150);
    }

    /// <summary>
    /// Waits for all loading indicators to disappear
    /// </summary>
    protected async Task WaitForLoadingToCompleteAsync()
    {
        var selectors = new[] { LoadingSpinnerSelector, SkeletonSelector, LoadingOverlaySelector };

        foreach (var selector in selectors)
        {
            try
            {
                await Page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions
                {
                    State = WaitForSelectorState.Hidden,
                    Timeout = 5000
                });
            }
            catch (TimeoutException)
            {
                // Loading indicator wasn't present, continue
            }
        }
    }

    /// <summary>
    /// Finds an element using multiple selector strategies with fallback
    /// Priority: data-testid > aria-label > role > CSS selector
    /// </summary>
    protected async Task<ILocator> FindElementAsync(string testId, string? ariaLabel = null, string? role = null, string? fallbackSelector = null)
    {
        // Try data-testid first
        var testIdSelector = Page.Locator($"[data-testid='{testId}']");
        if (await testIdSelector.CountAsync() > 0)
        {
            return testIdSelector;
        }

        // Try aria-label
        if (!string.IsNullOrEmpty(ariaLabel))
        {
            var ariaSelector = Page.GetByLabel(ariaLabel);
            if (await ariaSelector.CountAsync() > 0)
            {
                return ariaSelector;
            }
        }

        // Try role
        if (!string.IsNullOrEmpty(role))
        {
            var roleSelector = Page.GetByRole(ParseRole(role));
            if (await roleSelector.CountAsync() > 0)
            {
                return roleSelector;
            }
        }

        // Fall back to CSS selector
        if (!string.IsNullOrEmpty(fallbackSelector))
        {
            return Page.Locator(fallbackSelector);
        }

        // Return the test ID selector (will fail if element doesn't exist)
        return testIdSelector;
    }

    /// <summary>
    /// Clicks an element and waits for any resulting navigation or loading
    /// </summary>
    protected async Task ClickAndWaitAsync(ILocator locator)
    {
        await locator.ClickAsync();
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Fills a form field and waits for any validation
    /// </summary>
    protected async Task FillAndValidateAsync(ILocator locator, string value)
    {
        await locator.FillAsync(value);
        await locator.BlurAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if the current URL matches this page
    /// </summary>
    public Task<bool> IsCurrentPageAsync()
    {
        var currentUrl = Page.Url;
        return Task.FromResult(currentUrl.Contains(Path));
    }

    /// <summary>
    /// Polls Page.Url until it contains any of the specified fragments.
    /// SvelteKit uses history.pushState() for client-side navigation, which does NOT
    /// trigger browser "Load" events. Playwright's WaitForURLAsync defaults to
    /// WaitUntilState.Load, so it hangs forever. Simple polling is the reliable approach.
    /// </summary>
    public async Task WaitForSvelteNavigationAsync(int timeout, params string[] urlFragments)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (urlFragments.Any(f => Page.Url.Contains(f)))
            {
                await WaitForSvelteAsync();
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException(
            $"Timeout {timeout}ms exceeded waiting for URL to contain any of: [{string.Join(", ", urlFragments)}]. Current URL: {Page.Url}");
    }

    /// <summary>
    /// Polls Page.Url until it does NOT contain any of the specified fragments.
    /// Uses polling for SvelteKit client-side navigation compatibility.
    /// </summary>
    public async Task WaitForSvelteNavigationAwayAsync(int timeout, params string[] urlFragments)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
        while (DateTime.UtcNow < deadline)
        {
            if (urlFragments.All(f => !Page.Url.Contains(f)))
            {
                await WaitForSvelteAsync();
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException(
            $"Timeout {timeout}ms exceeded waiting for URL to NOT contain: [{string.Join(", ", urlFragments)}]. Current URL: {Page.Url}");
    }

    /// <summary>
    /// Gets text content from an element, with optional waiting
    /// </summary>
    protected async Task<string?> GetTextContentAsync(ILocator locator, int timeout = DefaultTimeout)
    {
        await locator.WaitForAsync(new LocatorWaitForOptions { Timeout = timeout });
        return await locator.TextContentAsync();
    }

    /// <summary>
    /// Checks if an element is visible on the page
    /// </summary>
    protected async Task<bool> IsVisibleAsync(ILocator locator, int timeout = 5000)
    {
        try
        {
            await locator.WaitForAsync(new LocatorWaitForOptions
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

    /// <summary>
    /// Waits for a specific text to appear on the page
    /// </summary>
    protected async Task WaitForTextAsync(string text, int timeout = DefaultTimeout)
    {
        await Page.GetByText(text).WaitForAsync(new LocatorWaitForOptions { Timeout = timeout });
    }

    /// <summary>
    /// Takes a screenshot of the current page state
    /// </summary>
    public async Task<byte[]> TakeScreenshotAsync()
    {
        return await Page.ScreenshotAsync(new PageScreenshotOptions { FullPage = true });
    }

    /// <summary>
    /// Scrolls an element into view
    /// </summary>
    protected async Task ScrollIntoViewAsync(ILocator locator)
    {
        await locator.ScrollIntoViewIfNeededAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Helper to parse string role to AriaRole enum
    /// </summary>
    private static AriaRole ParseRole(string role)
    {
        return role.ToLowerInvariant() switch
        {
            "button" => AriaRole.Button,
            "link" => AriaRole.Link,
            "textbox" => AriaRole.Textbox,
            "checkbox" => AriaRole.Checkbox,
            "radio" => AriaRole.Radio,
            "combobox" => AriaRole.Combobox,
            "dialog" => AriaRole.Dialog,
            "heading" => AriaRole.Heading,
            "img" => AriaRole.Img,
            "list" => AriaRole.List,
            "listitem" => AriaRole.Listitem,
            "menu" => AriaRole.Menu,
            "menuitem" => AriaRole.Menuitem,
            "navigation" => AriaRole.Navigation,
            "progressbar" => AriaRole.Progressbar,
            "searchbox" => AriaRole.Searchbox,
            "tab" => AriaRole.Tab,
            "tablist" => AriaRole.Tablist,
            "tabpanel" => AriaRole.Tabpanel,
            "table" => AriaRole.Table,
            "row" => AriaRole.Row,
            "cell" => AriaRole.Cell,
            "alert" => AriaRole.Alert,
            "alertdialog" => AriaRole.Alertdialog,
            "form" => AriaRole.Form,
            "main" => AriaRole.Main,
            "region" => AriaRole.Region,
            "article" => AriaRole.Article,
            "banner" => AriaRole.Banner,
            "contentinfo" => AriaRole.Contentinfo,
            _ => throw new ArgumentException($"Unknown role: {role}")
        };
    }
}
