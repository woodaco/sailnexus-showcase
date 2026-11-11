using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for toast/notification messages.
/// Matches NotificationToast.svelte which renders with:
///   data-testid="notification-toast"
///   data-type="success|error|warning|info|boat"
///   role="alert"
/// </summary>
public class NotificationToastComponent
{
    private readonly IPage _page;

    public NotificationToastComponent(IPage page)
    {
        _page = page;
    }

    // All toasts rendered by NotificationToast.svelte (uses data-testid attribute)
    private ILocator Toasts => _page.Locator("[data-testid='notification-toast']");

    // Toast types - based on data-type attribute set by NotificationToast.svelte
    private ILocator SuccessToasts => _page.Locator("[data-testid='notification-toast'][data-type='success']");
    private ILocator ErrorToasts => _page.Locator("[data-testid='notification-toast'][data-type='error']");
    private ILocator WarningToasts => _page.Locator("[data-testid='notification-toast'][data-type='warning']");
    private ILocator InfoToasts => _page.Locator("[data-testid='notification-toast'][data-type='info']");

    /// <summary>
    /// Waits for any toast to appear
    /// </summary>
    public async Task<ILocator> WaitForToastAsync(int timeout = 10000)
    {
        await Toasts.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });

        return Toasts.First;
    }

    /// <summary>
    /// Waits for a toast with specific text
    /// </summary>
    public async Task<ILocator> WaitForToastWithTextAsync(string text, int timeout = 10000)
    {
        var toast = Toasts.Filter(new LocatorFilterOptions { HasText = text });

        await toast.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });

        return toast.First;
    }

    /// <summary>
    /// Waits for a success toast to appear
    /// </summary>
    public async Task<ILocator> WaitForSuccessToastAsync(int timeout = 10000)
    {
        await SuccessToasts.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });

        return SuccessToasts.First;
    }

    /// <summary>
    /// Waits for an error toast to appear
    /// </summary>
    public async Task<ILocator> WaitForErrorToastAsync(int timeout = 10000)
    {
        await ErrorToasts.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });

        return ErrorToasts.First;
    }

    /// <summary>
    /// Gets the text content of the current toast
    /// </summary>
    public async Task<string?> GetToastTextAsync()
    {
        if (await Toasts.CountAsync() > 0)
        {
            return await Toasts.First.TextContentAsync();
        }
        return null;
    }

    /// <summary>
    /// Gets all current toast messages
    /// </summary>
    public async Task<List<string>> GetAllToastMessagesAsync()
    {
        var messages = new List<string>();
        var count = await Toasts.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await Toasts.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                messages.Add(text.Trim());
            }
        }

        return messages;
    }

    /// <summary>
    /// Dismisses the current toast
    /// </summary>
    public async Task DismissToastAsync()
    {
        var closeButton = Toasts.First.Locator("button[aria-label='Dismiss notification']");

        if (await closeButton.CountAsync() > 0)
        {
            await closeButton.ClickAsync();
        }
        else
        {
            // Fallback: try any button in the toast
            var anyButton = Toasts.First.Locator("button").Last;
            if (await anyButton.CountAsync() > 0)
            {
                await anyButton.ClickAsync();
            }
        }
    }

    /// <summary>
    /// Dismisses all visible toasts
    /// </summary>
    public async Task DismissAllToastsAsync()
    {
        var count = await Toasts.CountAsync();

        for (var i = count - 1; i >= 0; i--)
        {
            var closeButton = Toasts.Nth(i).Locator("button[aria-label='Dismiss notification']");

            if (await closeButton.CountAsync() > 0)
            {
                await closeButton.ClickAsync();
            }
        }
    }

    /// <summary>
    /// Waits for all toasts to disappear
    /// </summary>
    public async Task WaitForToastsToClearAsync(int timeout = 10000)
    {
        try
        {
            var toastLocator = _page.Locator("[data-testid='notification-toast']");
            var deadline = DateTime.UtcNow.AddMilliseconds(timeout);
            while (DateTime.UtcNow < deadline)
            {
                var count = await toastLocator.CountAsync();
                if (count == 0) break;
                await Task.Delay(200);
            }
        }
        catch
        {
            // Toasts might already be cleared
        }
    }

    /// <summary>
    /// Checks if any toast is currently visible
    /// </summary>
    public async Task<bool> IsToastVisibleAsync()
    {
        return await Toasts.CountAsync() > 0;
    }

    /// <summary>
    /// Checks if a success toast is visible
    /// </summary>
    public async Task<bool> IsSuccessToastVisibleAsync()
    {
        return await SuccessToasts.CountAsync() > 0 && await SuccessToasts.First.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if an error toast is visible
    /// </summary>
    public async Task<bool> IsErrorToastVisibleAsync()
    {
        return await ErrorToasts.CountAsync() > 0 && await ErrorToasts.First.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the type of the current toast (success, error, warning, info, boat)
    /// </summary>
    public async Task<string?> GetToastTypeAsync()
    {
        if (await Toasts.CountAsync() == 0) return null;

        var toast = Toasts.First;
        var dataType = await toast.GetAttributeAsync("data-type");

        if (!string.IsNullOrEmpty(dataType)) return dataType;

        return "default";
    }

    /// <summary>
    /// Clicks an action button within the toast (e.g., "Undo", "View")
    /// </summary>
    public async Task ClickToastActionAsync(string actionText)
    {
        var actionButton = Toasts.First.Locator($"button:has-text('{actionText}'), a:has-text('{actionText}')");
        await actionButton.ClickAsync();
    }
}
