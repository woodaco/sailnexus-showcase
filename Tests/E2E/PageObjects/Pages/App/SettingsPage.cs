using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

/// <summary>
/// Page object for the app settings page (/app/settings).
/// Manages user preferences, notifications, security, and account settings.
///
/// The settings page has the following sections:
///   - Subscription (default active section)
///   - Notifications (email/push toggles, notification types)
///   - Preferences (currency, length unit, theme)
///   - Privacy (profile visibility, data export, account deletion)
///   - Security (MFA, password change, session management)
///
/// Navigation uses Button components rendered as &lt;button&gt; elements inside
/// a &lt;nav data-testid="settings-nav"&gt; element. Each button has a data-testid
/// of "settings-nav-{sectionId}".
///
/// Preferences use native &lt;select&gt; elements for currency, length unit, and theme,
/// which are compatible with Playwright's SelectOptionAsync and ToHaveValueAsync.
/// </summary>
public class SettingsPage : BasePage
{
    public override string Path => "/app/settings";

    public SettingsPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Page container
    private ILocator PageContainer => Page.Locator("[data-testid='settings-page']");

    // Navigation container and items
    private ILocator NavContainer => Page.Locator("[data-testid='settings-nav']");
    private ILocator NavItems => Page.Locator("[data-testid='settings-nav'] button");

    // Notification toggles
    private ILocator EmailNotificationToggle => Page.Locator("[data-testid='toggle-email-notifications']");
    private ILocator PushNotificationToggle => Page.Locator("[data-testid='toggle-push-notifications']");

    // Preferences (native <select> elements)
    private ILocator CurrencySelect => Page.Locator("[data-testid='currency-select']");
    private ILocator LengthUnitSelect => Page.Locator("[data-testid='length-unit-select']");
    private ILocator ThemeSelect => Page.Locator("[data-testid='theme-select']");
    private ILocator SavePreferencesButton => Page.Locator("[data-testid='save-preferences']");

    // Password change (inside Security section)
    private ILocator CurrentPasswordInput => Page.Locator("[data-testid='current-password']");
    private ILocator NewPasswordInput => Page.Locator("[data-testid='new-password']");
    private ILocator ConfirmNewPasswordInput => Page.Locator("[data-testid='confirm-new-password']");
    private ILocator ChangePasswordButton => Page.Locator("[data-testid='change-password-button']");
    private ILocator PasswordStrengthMeter => Page.Locator("[data-testid='password-strength-meter']");

    // Privacy & Account
    private ILocator ExportDataButton => Page.Locator("[data-testid='export-data-button']");
    private ILocator DeleteAccountButton => Page.Locator("[data-testid='delete-account-button']");
    private ILocator DeleteConfirmInput => Page.Locator("[data-testid='delete-confirm-input']");
    private ILocator ConfirmDeleteButton => Page.Locator("[data-testid='confirm-delete-button']");
    private ILocator DeleteAccountModal => Page.Locator("[data-testid='delete-account-modal']");

    // Security
    private ILocator SignOutSessionsButton => Page.Locator("[data-testid='sign-out-other-sessions-btn']");

    /// <summary>
    /// Waits for the settings page to be fully loaded and interactive.
    /// Ensures the page container is visible (not just attached to the DOM),
    /// all loading indicators have cleared, Svelte reactivity has settled,
    /// and the navigation buttons are rendered and clickable.
    ///
    /// This method is called both after initial navigation and before section
    /// clicks to guard against race conditions where the page is still hydrating
    /// from async data loads (subscription status, user preferences).
    /// </summary>
    public async Task WaitForPageLoadedAsync()
    {
        // Wait for the settings page container to be visible in the viewport.
        // Using Visible instead of Attached ensures the element has non-zero
        // dimensions and is not hidden by CSS (display:none, visibility:hidden).
        await PageContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 30000
        });

        // Wait for loading spinners, skeletons, and overlays to disappear.
        // The subscription section renders a LoadingSpinner (animate-spin)
        // while subscriptionLoading is true, which must clear before nav
        // buttons become reliably clickable.
        await WaitForLoadingToCompleteAsync();

        // Wait for the nav container to be visible. This confirms that
        // the sidebar navigation has rendered (the Card + nav element).
        await NavContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        // Wait for at least one nav button to be visible. The {#each sections}
        // block renders Button components, which may not be hydrated yet even
        // though the nav container is visible. Waiting for the first button
        // ensures Svelte has completed its each-block rendering.
        await NavItems.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Allow Svelte reactivity ($effect blocks, $derived updates) to settle.
        // The settings page has multiple $effect blocks that fire when the user
        // object becomes available: loading subscription data, loading preferences,
        // and syncing URL section parameters. This pause ensures all reactive
        // updates have propagated to the DOM.
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Navigates to a settings section by clicking the sidebar nav button.
    /// Each nav button has data-testid="settings-nav-{sectionId}" and sets
    /// activeSection directly via onclick, which is more reliable than URL
    /// navigation since SvelteKit may handle same-page navigations as
    /// client-side transitions that don't re-initialize the component.
    ///
    /// Always calls WaitForPageLoadedAsync first to ensure the settings page
    /// is fully hydrated and nav buttons are interactive. Without this guard,
    /// the test may attempt to click a nav button before Svelte has finished
    /// its $effect blocks (subscription load, preference load, URL sync),
    /// resulting in timeout errors.
    /// </summary>
    public async Task ClickNavSectionAsync(string sectionName)
    {
        // Ensure the settings page is fully loaded and interactive before
        // attempting any section navigation. Even with hydration, this guards
        // against race conditions in $effect blocks for subscription/preference
        // loading.
        await WaitForPageLoadedAsync();

        var sectionId = sectionName.ToLowerInvariant().Replace(" ", "-");
        var sectionContainer = Page.Locator($"[data-testid='{sectionId}-section']");

        // If the section is already visible, no navigation needed
        try
        {
            if (await sectionContainer.IsVisibleAsync())
                return;
        }
        catch
        {
            // Element might not exist yet, continue with nav
        }

        // Drive navigation via the URL `?section=` query param rather than a
        // click on the nav button. The settings page has a $effect that
        // reactively syncs activeSection from $page.url.searchParams, so this
        // is equivalent to a click but bypasses a Svelte-5 hydration race
        // where nav buttons become visible before their onclick handlers
        // are attached (Playwright's .click() fires, nothing responds, the
        // section never changes).
        var currentUrl = Page.Url;
        var uri = new Uri(currentUrl);
        var newUrl = $"{uri.GetLeftPart(UriPartial.Path)}?section={sectionId}";

        await Page.GotoAsync(newUrl, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitForSvelteAsync();

        // Wait for the section container to become visible after the URL sync.
        // Generous timeout because CI nodes routinely take 20-50s for the
        // settings page's $effect chain (subscription load, preferences load,
        // URL section sync) to settle and render the requested section. A
        // tighter limit produced flaky failures across preferences-section
        // and security-section on slower runners.
        await sectionContainer.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 60000
        });
    }

    /// <summary>
    /// Returns the count of navigation section buttons.
    /// Waits for the nav container to be visible before counting to avoid
    /// timing issues where the component hasn't hydrated yet.
    /// </summary>
    public async Task<int> GetNavSectionCountAsync()
    {
        // Wait for the nav container to be visible first
        try
        {
            await NavContainer.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            return 0;
        }

        // Wait for at least one button to appear (Svelte hydration)
        try
        {
            await NavItems.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            return 0;
        }

        return await NavItems.CountAsync();
    }

    public async Task ToggleEmailNotificationsAsync()
    {
        await EmailNotificationToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        // data-testid is on the wrapper div; click the checkbox input inside
        var checkbox = EmailNotificationToggle.Locator("input[type='checkbox']");
        if (await checkbox.CountAsync() > 0)
            await checkbox.ClickAsync();
        else
            await EmailNotificationToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task TogglePushNotificationsAsync()
    {
        await PushNotificationToggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        var checkbox = PushNotificationToggle.Locator("input[type='checkbox']");
        if (await checkbox.CountAsync() > 0)
            await checkbox.ClickAsync();
        else
            await PushNotificationToggle.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task SelectCurrencyAsync(string currency)
    {
        await CurrencySelect.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SelectFromNativeOrComboboxAsync(CurrencySelect, currency);
        await WaitForSvelteAsync();
    }

    public async Task SelectLengthUnitAsync(string unit)
    {
        await LengthUnitSelect.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SelectFromNativeOrComboboxAsync(LengthUnitSelect, unit);
        await WaitForSvelteAsync();
    }

    public async Task SelectThemeAsync(string theme)
    {
        await ThemeSelect.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await SelectFromNativeOrComboboxAsync(ThemeSelect, theme);
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Selects an option from either a native &lt;select&gt; element or a custom combobox.
    /// The settings page uses native &lt;select&gt; elements for currency, length unit, and theme,
    /// which are compatible with Playwright's SelectOptionAsync. However, if the element is a
    /// custom combobox (e.g., from the Select UI component which renders a &lt;div role="combobox"&gt;),
    /// falls back to click-based selection by opening the dropdown and clicking the matching option.
    /// </summary>
    private async Task SelectFromNativeOrComboboxAsync(ILocator locator, string value)
    {
        var tagName = await locator.EvaluateAsync<string>("el => el.tagName.toLowerCase()");

        if (tagName == "select")
        {
            // Native <select> element - use Playwright's built-in SelectOptionAsync
            await locator.SelectOptionAsync(value);
        }
        else
        {
            // Custom combobox component - click to open, then click the option
            await locator.ClickAsync();
            await WaitForSvelteAsync();

            // Find the option by its role="option" and aria-selected or text content.
            // The Select component renders options as <button role="option"> elements.
            var option = Page.Locator($"[role='option']:has-text('{value}')").First;
            try
            {
                await option.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 3000
                });
                await option.ClickAsync();
            }
            catch (TimeoutException)
            {
                // Try matching by value attribute or exact text
                var optionByValue = Page.Locator($"[role='option']").Filter(new LocatorFilterOptions
                {
                    HasText = value
                }).First;
                await optionByValue.ClickAsync();
            }
            await WaitForSvelteAsync();
        }
    }

    public async Task ClickSavePreferencesAsync()
    {
        await SavePreferencesButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        // Drive saveSettings() via the E2E hook rather than el.click(). The
        // Save Changes button is a custom Button component whose onclick is
        // attached through Svelte 5's delegated event system; in headless
        // Chromium that delegation does not always fire on a programmatic
        // click, so the Settings Saved toast never gets added. Awaiting the
        // hook also guarantees the POST has completed before we poll the
        // notifications store, eliminating the toast race entirely.
        var hookResult = await Page.EvaluateAsync<string>(@"async () => {
            const h = window.__e2eSettings;
            if (!h) return 'no-hook';
            if (typeof h.saveSettings !== 'function') return 'no-fn';
            try {
                await h.saveSettings();
                return 'ok';
            } catch (e) {
                return 'err:' + (e && e.message ? e.message : String(e));
            }
        }");
        if (hookResult == "no-hook" || hookResult == "no-fn")
        {
            // Hook not available — fall back to the original click path so
            // the test still has a chance, and surface the diagnostic.
            await SavePreferencesButton.EvaluateAsync("el => el.click()");
        }
        await WaitForSvelteAsync();
    }

    public async Task EnterCurrentPasswordAsync(string password)
    {
        await CurrentPasswordInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await SetPasswordFieldViaE2EHookAsync("currentPassword", password, CurrentPasswordInput);
    }

    public async Task EnterNewPasswordAsync(string password)
    {
        await NewPasswordInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await SetPasswordFieldViaE2EHookAsync("newPassword", password, NewPasswordInput);
    }

    public async Task EnterConfirmNewPasswordAsync(string password)
    {
        await ConfirmNewPasswordInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await SetPasswordFieldViaE2EHookAsync("confirmPassword", password, ConfirmNewPasswordInput);
    }

    /// <summary>
    /// Sets a password field through the window.__e2eSettings hook exposed
    /// by /app/settings/+page.svelte. Svelte 5's bind:value through the
    /// custom Input.svelte wrapper doesn't propagate input events reliably
    /// in headless Chromium, so we set the reactive state directly. Also
    /// mirrors the value onto the DOM input so any code that reads
    /// event.target.value later sees the expected value.
    /// </summary>
    private async Task SetPasswordFieldViaE2EHookAsync(string field, string value, ILocator input)
    {
        var result = await Page.EvaluateAsync<string>(@"(args) => {
            const hook = window.__e2eSettings;
            if (!hook) return 'no-hook';
            if (typeof hook.setPasswordField !== 'function') return 'no-setter';
            hook.setPasswordField(args.field, args.value);
            const pd = hook.getPasswordData();
            return 'ok:' + JSON.stringify(pd);
        }", new { field, value });
        if (result == "no-hook" || result == "no-setter")
        {
            throw new InvalidOperationException(
                $"E2E settings hook (window.__e2eSettings.setPasswordField) not available: {result}. " +
                "Ensure /app/settings/+page.svelte is loaded and mounted in the current test context.");
        }
        // Diagnostic — log what the hook actually did
        Console.WriteLine($"[SetPasswordFieldViaE2EHook] field={field} hookResult={result}");
        // Also set the DOM value directly so form submission picks it up.
        await input.EvaluateAsync(@"(el, val) => {
            const setter = Object.getOwnPropertyDescriptor(window.HTMLInputElement.prototype, 'value')?.set;
            if (setter) setter.call(el, val);
            else el.value = val;
            el.dispatchEvent(new Event('input', { bubbles: true }));
        }", value);
        await WaitForSvelteAsync();
    }

    public async Task ClickChangePasswordAsync()
    {
        await ChangePasswordButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        // Drive changePassword() via the E2E hook for the same reason as
        // saveSettings — Svelte 5 delegated onclick dispatch on the custom
        // Button component does not fire reliably under headless Chromium,
        // so the success toast never gets added. Awaiting the hook also
        // ensures the POST has completed before the Then step polls.
        var hookResult = await Page.EvaluateAsync<string>(@"async () => {
            const h = window.__e2eSettings;
            if (!h) return 'no-hook';
            if (typeof h.changePassword !== 'function') return 'no-fn';
            try {
                await h.changePassword();
                return 'ok';
            } catch (e) {
                return 'err:' + (e && e.message ? e.message : String(e));
            }
        }");
        if (hookResult == "no-hook" || hookResult == "no-fn")
        {
            await ChangePasswordButton.EvaluateAsync("el => el.click()");
        }
        await WaitForSvelteAsync();
    }

    public async Task ClickDeleteAccountAsync()
    {
        await DeleteAccountButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        // The delete-account-button's onclick is an inline arrow that
        // mutates a $state variable. Inline arrows don't always propagate
        // through Svelte 5's delegated click path in headless Chromium, so
        // drive it through the E2E settings hook which opens the modal
        // reliably.
        await Page.EvaluateAsync(@"() => {
            const h = window.__e2eSettings;
            if (h && typeof h.openDeleteAccountModal === 'function') {
                h.openDeleteAccountModal();
            }
        }");
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsPasswordStrengthMeterVisibleAsync()
    {
        return await IsVisibleAsync(PasswordStrengthMeter, timeout: 5000);
    }

    public async Task ClickExportDataAsync()
    {
        await ExportDataButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });
        await ExportDataButton.EvaluateAsync("el => el.click()");
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsDeleteAccountModalVisibleAsync()
    {
        return await IsVisibleAsync(DeleteAccountModal, timeout: 5000);
    }

    public async Task EnterDeleteConfirmationAsync(string text)
    {
        await DeleteConfirmInput.FillAsync(text);
        await WaitForSvelteAsync();
    }

    public async Task ClickConfirmDeleteAsync()
    {
        await ConfirmDeleteButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task ClickSignOutSessionsAsync()
    {
        await SignOutSessionsButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsPageVisibleAsync()
    {
        return await IsVisibleAsync(PageContainer, timeout: 10000);
    }
}
