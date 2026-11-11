using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.PageObjects.Components;

/// <summary>
/// Component page object for alert/confirmation dialogs
/// </summary>
public class AlertDialogComponent
{
    private readonly IPage _page;

    public AlertDialogComponent(IPage page)
    {
        _page = page;
    }

    // Root element (modal/dialog container)
    private ILocator Root => _page.Locator("[data-testid='alert-dialog'], [role='alertdialog'], [role='dialog'], .modal, .dialog, [class*='dialog'], [class*='modal']").First;

    // Dialog backdrop/overlay
    private ILocator Backdrop => _page.Locator("[data-testid='dialog-backdrop'], .modal-backdrop, .dialog-backdrop, [class*='overlay'], [class*='backdrop']");

    // Dialog content wrapper
    private ILocator Content => Root.Locator("[data-testid='dialog-content'], .modal-content, .dialog-content, [class*='content']").First;

    // Header elements
    private ILocator Header => Root.Locator("[data-testid='dialog-header'], .modal-header, .dialog-header, [class*='header']").First;
    private ILocator Title => Root.Locator("[data-testid='dialog-title'], h1, h2, h3, .modal-title, .dialog-title, [class*='title']").First;
    private ILocator CloseButton => Root.Locator("[data-testid='dialog-close'], button[aria-label*='Close'], button[aria-label*='Dismiss'], .close, .modal-close, button:has([class*='close']), button:has([class*='x-mark'])");

    // Body elements
    private ILocator Body => Root.Locator("[data-testid='dialog-body'], .modal-body, .dialog-body, [class*='body'], [class*='description']").First;
    private ILocator Message => Root.Locator("[data-testid='dialog-message'], p, .message, [class*='message'], [class*='description']").First;

    // Footer/Action buttons
    private ILocator Footer => Root.Locator("[data-testid='dialog-footer'], .modal-footer, .dialog-footer, [class*='footer'], [class*='actions']").First;
    private ILocator ConfirmButton => Root.Locator("[data-testid='confirm-button'], button:has-text('Confirm'), button:has-text('OK'), button:has-text('Yes'), button:has-text('Delete'), button:has-text('Submit'), button[class*='primary'], button[class*='danger']").First;
    private ILocator CancelButton => Root.Locator("[data-testid='cancel-button'], button:has-text('Cancel'), button:has-text('No'), button:has-text('Close'), button[class*='secondary'], button[class*='cancel']").First;

    // Additional action buttons
    private ILocator ActionButtons => Root.Locator("[data-testid='action-button'], .modal-footer button, .dialog-footer button, [class*='actions'] button");

    // Form elements within dialog
    private ILocator FormInputs => Root.Locator("input, textarea, select");

    // Icon (warning, error, info, etc.)
    private ILocator Icon => Root.Locator("[data-testid='dialog-icon'], .dialog-icon, [class*='icon'] svg, svg[class*='icon']").First;

    /// <summary>
    /// Waits for the dialog to appear
    /// </summary>
    public async Task<AlertDialogComponent> WaitForDialogAsync(int timeout = 5000)
    {
        await Root.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeout
        });

        return this;
    }

    /// <summary>
    /// Waits for the dialog to disappear
    /// </summary>
    public async Task WaitForDialogToCloseAsync(int timeout = 5000)
    {
        await Root.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = timeout
        });
    }

    /// <summary>
    /// Checks if the dialog is visible
    /// </summary>
    public async Task<bool> IsVisibleAsync()
    {
        return await Root.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the dialog title text
    /// </summary>
    public async Task<string?> GetTitleAsync()
    {
        if (await Title.CountAsync() == 0)
        {
            return null;
        }

        return await Title.TextContentAsync();
    }

    /// <summary>
    /// Gets the dialog message/body text
    /// </summary>
    public async Task<string?> GetMessageAsync()
    {
        if (await Message.CountAsync() > 0)
        {
            return await Message.TextContentAsync();
        }

        if (await Body.CountAsync() > 0)
        {
            return await Body.TextContentAsync();
        }

        return null;
    }

    /// <summary>
    /// Clicks the confirm/OK button
    /// </summary>
    public async Task ConfirmAsync()
    {
        await ConfirmButton.ClickAsync();
        await WaitForDialogToCloseAsync();
    }

    /// <summary>
    /// Clicks the cancel button
    /// </summary>
    public async Task CancelAsync()
    {
        await CancelButton.ClickAsync();
        await WaitForDialogToCloseAsync();
    }

    /// <summary>
    /// Clicks the close (X) button
    /// </summary>
    public async Task CloseAsync()
    {
        if (await CloseButton.CountAsync() > 0)
        {
            await CloseButton.First.ClickAsync();
            await WaitForDialogToCloseAsync();
        }
        else
        {
            // Try pressing Escape
            await _page.Keyboard.PressAsync("Escape");
            await WaitForDialogToCloseAsync();
        }
    }

    /// <summary>
    /// Dismisses the dialog by clicking the backdrop
    /// </summary>
    public async Task DismissByBackdropAsync()
    {
        if (await Backdrop.CountAsync() > 0)
        {
            await Backdrop.ClickAsync(new LocatorClickOptions
            {
                Position = new Position { X = 10, Y = 10 }
            });
            await WaitForDialogToCloseAsync();
        }
    }

    /// <summary>
    /// Dismisses the dialog by pressing Escape
    /// </summary>
    public async Task DismissByEscapeAsync()
    {
        await _page.Keyboard.PressAsync("Escape");
        await WaitForDialogToCloseAsync();
    }

    /// <summary>
    /// Checks if the confirm button is visible
    /// </summary>
    public async Task<bool> HasConfirmButtonAsync()
    {
        return await ConfirmButton.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if the cancel button is visible
    /// </summary>
    public async Task<bool> HasCancelButtonAsync()
    {
        return await CancelButton.IsVisibleAsync();
    }

    /// <summary>
    /// Checks if the close button is visible
    /// </summary>
    public async Task<bool> HasCloseButtonAsync()
    {
        return await CloseButton.CountAsync() > 0 && await CloseButton.First.IsVisibleAsync();
    }

    /// <summary>
    /// Gets the text of the confirm button
    /// </summary>
    public async Task<string?> GetConfirmButtonTextAsync()
    {
        return await ConfirmButton.TextContentAsync();
    }

    /// <summary>
    /// Gets the text of the cancel button
    /// </summary>
    public async Task<string?> GetCancelButtonTextAsync()
    {
        return await CancelButton.TextContentAsync();
    }

    /// <summary>
    /// Clicks a specific action button by its text
    /// </summary>
    public async Task ClickButtonAsync(string buttonText)
    {
        var button = ActionButtons.Filter(new LocatorFilterOptions { HasText = buttonText }).First;
        await button.ClickAsync();
    }

    /// <summary>
    /// Gets all action button texts
    /// </summary>
    public async Task<List<string>> GetActionButtonsAsync()
    {
        var buttons = new List<string>();
        var count = await ActionButtons.CountAsync();

        for (var i = 0; i < count; i++)
        {
            var text = await ActionButtons.Nth(i).TextContentAsync();
            if (!string.IsNullOrEmpty(text))
            {
                buttons.Add(text.Trim());
            }
        }

        return buttons;
    }

    /// <summary>
    /// Checks if the dialog is a destructive/danger dialog (e.g., delete confirmation)
    /// </summary>
    public async Task<bool> IsDestructiveAsync()
    {
        var confirmClass = await ConfirmButton.GetAttributeAsync("class");
        var iconClass = await Icon.GetAttributeAsync("class");
        var rootClass = await Root.GetAttributeAsync("class");

        return confirmClass?.Contains("danger") == true ||
               confirmClass?.Contains("destructive") == true ||
               confirmClass?.Contains("error") == true ||
               iconClass?.Contains("warning") == true ||
               iconClass?.Contains("danger") == true ||
               rootClass?.Contains("destructive") == true;
    }

    /// <summary>
    /// Gets the dialog type from data attributes or styling
    /// </summary>
    public async Task<string?> GetDialogTypeAsync()
    {
        var dataType = await Root.GetAttributeAsync("data-type");
        if (!string.IsNullOrEmpty(dataType))
        {
            return dataType;
        }

        var className = await Root.GetAttributeAsync("class") ?? "";

        if (className.Contains("error") || className.Contains("danger"))
        {
            return "error";
        }
        if (className.Contains("warning"))
        {
            return "warning";
        }
        if (className.Contains("success"))
        {
            return "success";
        }
        if (className.Contains("info"))
        {
            return "info";
        }

        return "default";
    }

    /// <summary>
    /// Fills a form field within the dialog
    /// </summary>
    public async Task FillInputAsync(string labelOrPlaceholder, string value)
    {
        var input = Root.Locator($"input[placeholder*='{labelOrPlaceholder}'], input[aria-label*='{labelOrPlaceholder}'], textarea[placeholder*='{labelOrPlaceholder}']").First;

        if (await input.CountAsync() == 0)
        {
            // Try finding by associated label
            input = Root.Locator($"label:has-text('{labelOrPlaceholder}') + input, label:has-text('{labelOrPlaceholder}') + textarea").First;
        }

        await input.FillAsync(value);
    }

    /// <summary>
    /// Gets the value of a form input within the dialog
    /// </summary>
    public async Task<string?> GetInputValueAsync(string labelOrPlaceholder)
    {
        var input = Root.Locator($"input[placeholder*='{labelOrPlaceholder}'], input[aria-label*='{labelOrPlaceholder}']").First;

        if (await input.CountAsync() == 0)
        {
            input = Root.Locator($"label:has-text('{labelOrPlaceholder}') + input").First;
        }

        return await input.InputValueAsync();
    }

    /// <summary>
    /// Checks if the confirm button is enabled
    /// </summary>
    public async Task<bool> IsConfirmEnabledAsync()
    {
        return await ConfirmButton.IsEnabledAsync();
    }

    /// <summary>
    /// Waits for the confirm button to become enabled
    /// </summary>
    public async Task WaitForConfirmEnabledAsync(int timeout = 5000)
    {
        await Assertions.Expect(ConfirmButton).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = timeout });
    }

    /// <summary>
    /// Takes a screenshot of just the dialog
    /// </summary>
    public async Task<byte[]> TakeScreenshotAsync()
    {
        return await Root.ScreenshotAsync();
    }

    /// <summary>
    /// Gets the dialog's aria-describedby element content (for screen reader description)
    /// </summary>
    public async Task<string?> GetAccessibleDescriptionAsync()
    {
        var describedBy = await Root.GetAttributeAsync("aria-describedby");
        if (!string.IsNullOrEmpty(describedBy))
        {
            var description = _page.Locator($"#{describedBy}");
            if (await description.CountAsync() > 0)
            {
                return await description.TextContentAsync();
            }
        }

        return await GetMessageAsync();
    }
}
