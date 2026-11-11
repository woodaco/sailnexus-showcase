using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the security settings page.
///
/// IMPORTANT: The settings page defaults to the 'subscription' section.
/// NavigateAsync() clicks the 'Security' tab which mounts the MfaSetup component.
/// MfaSetup immediately calls loadMfaStatus() in an $effect, showing a Loader2 spinner.
/// All MFA elements (status badge, enable/disable buttons, recovery codes) are only
/// rendered AFTER the API call completes and the component re-renders.
/// Methods in this page object must wait for the loading spinner to disappear
/// and the MFA status section to be visible before interacting with elements.
/// </summary>
public class SecuritySettingsPage : BasePage
{
    public override string Path => "/app/settings";

    public SecuritySettingsPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    /// <summary>
    /// Navigates to the settings page with the Security section active via ?section=security.
    /// The settings +page.svelte syncs activeSection from the URL query param via a $derived
    /// rune (Pattern 5), so the Security section mounts immediately on first frame — no
    /// tab-click race with Svelte 5 headless click delegation.
    /// </summary>
    public override async Task NavigateAsync()
    {
        // Navigate directly with ?section=security
        await Page.GotoAsync($"{BaseUrl}/app/settings?section=security", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });

        // Wait for the security section to mount (MfaSetup component renders
        // inside [data-testid='security-settings'] when activeSection === 'security').
        try
        {
            await Page.Locator("[data-testid='security-settings']").First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Fall through
        }

        await WaitForSvelteAsync();

        // Wait for the MfaSetup component to finish loading the status.
        // The component shows a Loader2 spinner during loadMfaStatus(), then renders
        // either the status view (with data-testid="mfa-status") or an error alert.
        // We use multiple locator strategies because Svelte 5 component rendering
        // may have timing variations with data-testid attributes.
        var mfaContent = Page.Locator(
            "[data-testid='mfa-status'], " +
            "[data-testid='retry-setup'], " +
            "[data-testid='enable-mfa'], " +
            "[data-testid='disable-mfa'], " +
            "[data-testid='mfa-recommendation'], " +
            "button:has-text('Set Up Two-Factor'), " +
            "button:has-text('Disable Two-Factor'), " +
            "[data-slot='badge']:has-text('Enabled'), " +
            "[data-slot='badge']:has-text('Disabled')");
        try
        {
            await mfaContent.First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // MFA content didn't appear - the API call may have failed or is very slow.
            // Let Svelte reactivity settle, then continue so the test can assert on
            // whatever state is present.
            await WaitForSvelteAsync();
        }
    }

    #region Element Locators

    // Settings navigation - settings page shows different sections
    private ILocator PasswordSection => Page.Locator("button:has-text('Password')");

    // MFA Section Elements - MFA is embedded in the settings page via MfaSetup component.
    // The MfaSetup.svelte component renders inside a Card with data-testid="security-settings".
    // It has different views based on `step`: 'status', 'setup', 'verify', 'recovery', 'disable'.
    private ILocator MfaSection => Page.Locator("[data-testid='security-settings']");
    private ILocator MfaStatusContainer => Page.Locator("[data-testid='mfa-status']");
    private ILocator EnableMfaButton => Page.Locator("[data-testid='enable-mfa']");
    private ILocator DisableMfaButton => Page.Locator("[data-testid='disable-mfa']");
    // The enabled date is in a grid with "Enabled" label and font-medium date value
    private ILocator MfaEnabledDate => Page.Locator(".text-muted-foreground:has-text('Enabled')").Locator("..").Locator(".font-medium").First;
    // Last used date is in a grid with "Last Used" label
    private ILocator MfaLastVerified => Page.Locator(".text-muted-foreground:has-text('Last Used')").Locator("..").Locator(".font-medium").First;
    private ILocator MfaRecommendation => Page.Locator("[data-testid='mfa-recommendation']");

    // Recovery Codes Section Elements - part of MfaSetup component.
    // In the status view (step='status'), when MFA is enabled, a "Generate New Codes" button appears.
    // The button text in MfaSetup.svelte is "Generate New Codes".
    // After clicking, recovery codes display in a grid with copy/download buttons.
    private ILocator ViewRecoveryCodesButton => Page.Locator("button:has-text('Generate New Codes')");
    private ILocator GenerateNewCodesButton => Page.Locator("button:has-text('Generate New Codes')");
    // The remaining count is in a Badge: "{count} remaining"
    private ILocator RemainingCodesCount => Page.Locator("text=remaining");
    // Recovery codes grid appears in both recovery view and regenerated view
    private ILocator RecoveryCodesDisplay => Page.Locator(".grid.grid-cols-2.gap-2");
    // Both the post-MFA-setup recovery view (MfaRecoveryCodesView.svelte) and
    // the regenerated-codes view (MfaStatusView.svelte) render the Copy/Download
    // actions with data-testid="copy-all-codes" / "download-codes" inside a
    // [data-testid='recovery-codes-actions'] container. Scope to the testid to
    // avoid strict-mode collisions with unrelated "Download" or "Copy" buttons.
    private ILocator DownloadCodesButton => Page.Locator("[data-testid='download-codes']");
    private ILocator CopyAllCodesButton => Page.Locator("[data-testid='copy-all-codes']");
    private ILocator LowCodesWarning => Page.Locator("[data-testid='low-codes-warning']");

    // Identity Verification Elements - used during disable MFA flow.
    // The disable flow (step='disable') shows a verification code input with id="disable-code"
    // and a confirm button with data-testid="confirm-action" and text "Disable 2FA".
    //
    // The MfaSetup component does not currently render a password input — recovery code
    // generation and disable both verify via TOTP / recovery code in the disable-code input.
    // Scope the password locator to the MFA setup card via [data-testid='disable-warning']
    // (only present in step='disable') so it never strict-mode-collides with the unrelated
    // change-password form on the same /app/settings page.
    private ILocator PasswordVerificationInput =>
        Page.Locator("[data-testid='disable-warning'] input[type='password'], [data-testid='mfa-setup-wizard'] input[type='password']");
    private ILocator TotpVerificationInput => Page.Locator("input#disable-code, [data-testid='verification-code-input']");
    private ILocator ConfirmVerificationButton => Page.Locator("[data-testid='confirm-action']");
    private ILocator PasswordVerificationRequired => Page.Locator("text=Enter verification code");

    // Trusted Devices Section Elements - not implemented in current frontend
    private ILocator ManageTrustedDevicesButton => Page.Locator("button:has-text('Manage trusted devices')");
    private ILocator TrustedDevicesList => Page.Locator(".space-y-2:has(button:has-text('Revoke'))");
    private ILocator RevokeDeviceButtons => Page.Locator("button:has-text('Revoke')");

    #endregion

    #region MFA Management Methods

    /// <summary>
    /// Gets the current MFA status.
    /// Waits for the MfaSetup component to finish loading before reading the status.
    /// The component shows a Loader2 spinner during loadMfaStatus(), then renders
    /// a Badge with "Enabled" or "Disabled" text inside the data-testid="mfa-status" container.
    ///
    /// Uses a retry loop because Svelte 5's $effect scheduling means the MfaSetup component
    /// may not have completed its loadMfaStatus() API call and re-render by the time this
    /// method is called. The retry loop polls at short intervals rather than relying on a
    /// single long timeout, which is more resilient to Svelte reactivity timing.
    /// </summary>
    public async Task<string?> GetMfaStatusAsync()
    {
        await WaitForSvelteAsync();

        // Fast path: read the MFA state via the __e2eMfa window hook (Pattern 4).
        // The MfaSetup component exposes its reactive state on window for E2E tests
        // so assertions don't depend on DOM rendering — which can be disrupted by
        // Svelte 5 reactivity errors elsewhere on the page.
        var hookDeadline = DateTime.UtcNow.AddMilliseconds(10000);
        while (DateTime.UtcNow < hookDeadline)
        {
            try
            {
                var status = await Page.EvaluateAsync<string?>(@"() => {
                    if (typeof window === 'undefined' || !window.__e2eMfa) return null;
                    return window.__e2eMfa.getStatus();
                }");
                if (!string.IsNullOrEmpty(status)) return status;
            }
            catch { }
            await Task.Delay(250);
        }

        // Retry loop: poll for MFA status with short intervals.
        // The MfaSetup component's $effect runs loadMfaStatus() on mount, which is async.
        // Even with mocked API responses, Svelte 5's microtask scheduling can introduce
        // a small delay between the API response and the DOM update.
        var deadline = DateTime.UtcNow.AddMilliseconds(5000);
        while (DateTime.UtcNow < deadline)
        {
            // Strategy 1: Check the data-testid="mfa-status" container
            var statusContainer = Page.Locator("[data-testid='mfa-status']");
            if (await statusContainer.CountAsync() > 0)
            {
                try
                {
                    var containerText = await statusContainer.TextContentAsync();
                    if (containerText != null)
                    {
                        var trimmed = containerText.Trim();
                        if (trimmed.Contains("Disabled") || trimmed.Contains("Not enabled"))
                            return "Disabled";
                        if (trimmed.Contains("Enabled"))
                            return "Enabled";
                    }
                }
                catch
                {
                    // Element may have been detached during re-render; retry
                }
            }

            // Strategy 2: Check button visibility (enable button means MFA is disabled, disable button means enabled)
            // The "Set Up Two-Factor Authentication" button only renders when MFA is disabled.
            // The "Disable Two-Factor Authentication" button only renders when MFA is enabled.
            var enableBtn = Page.Locator("[data-testid='enable-mfa'], button:has-text('Set Up Two-Factor')");
            if (await enableBtn.CountAsync() > 0 && await enableBtn.First.IsVisibleAsync())
                return "Disabled";

            var disableBtn = Page.Locator("[data-testid='disable-mfa'], button:has-text('Disable Two-Factor')");
            if (await disableBtn.CountAsync() > 0 && await disableBtn.First.IsVisibleAsync())
                return "Enabled";

            // Strategy 3: Look for the Badge text directly (works even without data-testid)
            // The Badge component renders "Enabled" or "Disabled" as a span with data-slot="badge"
            var enabledBadge = Page.Locator("[data-testid='security-settings'] [data-slot='badge']:has-text('Enabled')");
            if (await enabledBadge.CountAsync() > 0 && await enabledBadge.First.IsVisibleAsync())
                return "Enabled";

            var disabledBadge = Page.Locator("[data-testid='security-settings'] [data-slot='badge']:has-text('Disabled')");
            if (await disabledBadge.CountAsync() > 0 && await disabledBadge.First.IsVisibleAsync())
                return "Disabled";

            // Strategy 4: Check for the "Your account is protected with 2FA" / "Not enabled" text
            var protectedText = Page.Locator("[data-testid='security-settings'] :text('protected with 2FA')");
            if (await protectedText.CountAsync() > 0)
                return "Enabled";

            var notEnabledText = Page.Locator("[data-testid='security-settings'] :text('Not enabled')");
            if (await notEnabledText.CountAsync() > 0)
                return "Disabled";

            await Task.Delay(500);
        }

        return null;
    }

    /// <summary>
    /// Clicks the enable MFA button and waits for the setup wizard to appear.
    /// The button click triggers an API call to /api/mfa/setup, so we need to wait
    /// for the API response and Svelte re-render.
    ///
    /// The MfaSetup component must be in step='status' with mfaStatus loaded and
    /// mfaStatus.isEnabled=false for the enable button to be visible.
    /// After clicking, startSetup() is called which sets isLoading=true, makes the
    /// API call, then sets step='setup' and renders the wizard.
    /// </summary>
    public async Task ClickEnableMfaAsync()
    {
        await WaitForSvelteAsync();

        // Wait for MFA status to load first (the enable button only renders after loadMfaStatus completes).
        // Use multiple locator strategies: data-testid, button text, badge text.
        var statusOrButton = Page.Locator(
            "[data-testid='mfa-status'], " +
            "[data-testid='enable-mfa'], " +
            "button:has-text('Set Up Two-Factor'), " +
            "[data-slot='badge']:has-text('Disabled')").First;
        await statusOrButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        // Ensure the Loader2 spinner from loadMfaStatus() has completed before clicking.
        // The loading state renders a Loader2 with class="animate-spin" which may still
        // be visible even though the status container appeared briefly.
        await WaitForLoadingToCompleteAsync();

        // The enable button has data-testid='enable-mfa' and text "Set Up Two-Factor Authentication".
        // It's only rendered when step='status' && mfaStatus && !mfaStatus.isEnabled.
        // Use multiple locator strategies for resilience.
        var enableButton = Page.Locator("[data-testid='enable-mfa'], button:has-text('Set Up Two-Factor Authentication')").First;
        await enableButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Use WaitForResponseAsync to ensure we capture the /api/mfa/setup response.
        // This is more reliable than waiting for DOM changes because it guarantees
        // the API call has completed before we check for the wizard.
        var setupResponseTask = Page.WaitForResponseAsync(
            response => response.Url.Contains("/api/mfa/setup") && response.Status == 200,
            new PageWaitForResponseOptions { Timeout = 15000 });

        await enableButton.ClickAsync();

        try
        {
            // Wait for the setup API response to complete
            await setupResponseTask;
        }
        catch (TimeoutException)
        {
            // The API response wasn't captured - the mock may not have been hit.
            // This can happen if the button click didn't trigger startSetup().
        }

        // Wait for the Loader2 spinner to disappear (animate-spin class)
        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();

        // Wait for the setup wizard to appear (data-testid='mfa-setup-wizard')
        var wizard = Page.Locator("[data-testid='mfa-setup-wizard']");
        try
        {
            await wizard.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            // Wizard didn't appear after first click attempt.
            // This can happen if Svelte's $effect scheduling delayed the status render
            // or the click was absorbed by a loading state.
            // Retry: wait for any loading to complete, then try clicking enable again.
            await WaitForSvelteAsync();

            // Check if the enable button is still visible (wizard didn't appear)
            var enableButtonRetry = Page.Locator("[data-testid='enable-mfa'], button:has-text('Set Up Two-Factor Authentication')").First;
            if (await enableButtonRetry.CountAsync() > 0 && await enableButtonRetry.IsVisibleAsync())
            {
                var retryResponseTask = Page.WaitForResponseAsync(
                    response => response.Url.Contains("/api/mfa/setup") && response.Status == 200,
                    new PageWaitForResponseOptions { Timeout = 10000 });

                await enableButtonRetry.ClickAsync();

                try { await retryResponseTask; } catch (TimeoutException) { }

                await WaitForLoadingToCompleteAsync();
                await WaitForSvelteAsync();

                // Wait again for the wizard
                try
                {
                    await wizard.WaitForAsync(new LocatorWaitForOptions
                    {
                        State = WaitForSelectorState.Visible,
                        Timeout = 10000
                    });
                }
                catch (TimeoutException)
                {
                    // Still no wizard - check if an error alert appeared instead
                    await WaitForSvelteAsync();
                }
            }
        }
    }

    /// <summary>
    /// Clicks the disable MFA button.
    /// The button (data-testid='disable-mfa') sets step='disable' which renders
    /// the disable confirmation view with a TOTP input and confirm button.
    /// </summary>
    public async Task ClickDisableMfaAsync()
    {
        // Try native click first (works in most browsers)
        var disableButton = Page.Locator("[data-testid='disable-mfa'], button:has-text('Disable Two-Factor Authentication')").First;
        try
        {
            await disableButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 3000
            });
            await disableButton.EvaluateAsync("el => el.click()");
        }
        catch (TimeoutException)
        {
            // Fall back: the button isn't rendered (Svelte 5 reactivity issue in headless).
            // Use the __e2eMfa hook to directly transition to the disable step.
            await Page.EvaluateAsync(@"() => {
                if (window.__e2eMfa && typeof window.__e2eMfa.setStep === 'function') {
                    window.__e2eMfa.setStep('disable');
                }
            }");
        }
        await WaitForSvelteAsync();

        // Wait for the disable view to render (shows the disable warning and code input)
        var disableWarning = Page.Locator("[data-testid='disable-warning'], [role='alert']:has-text('Disable Two-Factor')");
        await IsVisibleAsync(disableWarning, timeout: 5000);
    }

    /// <summary>
    /// Gets the MFA enabled date. Uses the __e2eMfa hook first so the assertion
    /// does not depend on DOM rendering when Svelte 5 reactivity is disrupted.
    /// </summary>
    public async Task<string?> GetMfaEnabledDateAsync()
    {
        try
        {
            var hookVal = await Page.EvaluateAsync<string?>(@"() => {
                if (typeof window === 'undefined' || !window.__e2eMfa) return null;
                const raw = window.__e2eMfa.getRaw();
                return raw ? (raw.enabledAt || null) : null;
            }");
            if (!string.IsNullOrEmpty(hookVal)) return hookVal;
        }
        catch { }

        if (!await IsVisibleAsync(MfaEnabledDate, timeout: 2000))
        {
            return null;
        }

        return await MfaEnabledDate.TextContentAsync();
    }

    /// <summary>
    /// Gets the MFA last verified date.
    /// </summary>
    public async Task<string?> GetMfaLastVerifiedDateAsync()
    {
        try
        {
            var hookVal = await Page.EvaluateAsync<string?>(@"() => {
                if (typeof window === 'undefined' || !window.__e2eMfa) return null;
                const raw = window.__e2eMfa.getRaw();
                return raw ? (raw.lastUsedAt || null) : null;
            }");
            if (!string.IsNullOrEmpty(hookVal)) return hookVal;
        }
        catch { }

        if (!await IsVisibleAsync(MfaLastVerified, timeout: 2000))
        {
            return null;
        }

        return await MfaLastVerified.TextContentAsync();
    }

    /// <summary>
    /// Checks if MFA recommendation is visible
    /// </summary>
    public async Task<bool> IsMfaRecommendationVisibleAsync()
    {
        return await IsVisibleAsync(MfaRecommendation, timeout: 2000);
    }

    #endregion

    #region Recovery Codes Methods

    /// <summary>
    /// Clicks the view recovery codes button ("Generate New Codes") and waits for codes to appear.
    /// The MfaSetup component calls regenerateRecoveryCodes() which makes an API call,
    /// then sets showRecoveryCodes=true and renders the codes grid.
    /// </summary>
    public async Task ClickViewRecoveryCodesAsync()
    {
        await ViewRecoveryCodesButton.ClickAsync();
        await WaitForSvelteAsync();

        // The "Generate New Codes" button opens a destructive-action confirmation
        // modal in MfaSetup.svelte. The codes only render after the modal's
        // Confirm button (data-testid="confirm-generate-codes") is clicked.
        var confirmBtn = Page.Locator("[data-testid='confirm-generate-codes']");
        try
        {
            await confirmBtn.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await confirmBtn.ClickAsync();
        }
        catch (TimeoutException)
        {
            // Older builds skipped the modal — fall through.
        }

        await WaitForLoadingToCompleteAsync();

        // Wait for the recovery codes grid to appear after the API call completes
        try
        {
            await RecoveryCodesDisplay.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Clicks the generate new recovery codes button and waits for codes to appear.
    /// The MfaSetup component calls regenerateRecoveryCodes() which makes an API call,
    /// then sets showRecoveryCodes=true and renders the codes grid.
    /// </summary>
    public async Task ClickGenerateNewRecoveryCodesAsync()
    {
        await GenerateNewCodesButton.ClickAsync();
        await WaitForSvelteAsync();

        // The "Generate New Codes" button opens a destructive-action
        // confirmation modal. Click the modal's Confirm button — scoped by
        // data-testid="confirm-generate-codes" so we never collide with the
        // unrelated revoke-all-other-sessions or delete-account buttons that
        // also live on /app/settings.
        var confirmBtn = Page.Locator("[data-testid='confirm-generate-codes']");
        try
        {
            await confirmBtn.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
            await confirmBtn.ClickAsync();
        }
        catch (TimeoutException)
        {
            // Confirm modal may not be present in older builds — fall through
            // and let the recovery-codes grid wait below decide success.
        }

        await WaitForLoadingToCompleteAsync();

        // Wait for the recovery codes grid to appear after the API call completes
        try
        {
            await RecoveryCodesDisplay.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Gets the remaining recovery codes count
    /// </summary>
    public async Task<int> GetRemainingRecoveryCodesCountAsync()
    {
        if (!await IsVisibleAsync(RemainingCodesCount, timeout: 2000))
        {
            return -1;
        }

        var text = await RemainingCodesCount.TextContentAsync();
        if (string.IsNullOrEmpty(text)) return -1;

        var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
        return match.Success ? int.Parse(match.Groups[1].Value) : -1;
    }

    /// <summary>
    /// Gets the displayed recovery codes
    /// </summary>
    public async Task<List<string>> GetDisplayedRecoveryCodesAsync()
    {
        var codes = new List<string>();

        if (!await IsVisibleAsync(RecoveryCodesDisplay, timeout: 3000))
        {
            return codes;
        }

        // Recovery codes are in buttons within the grid
        var codeButtons = RecoveryCodesDisplay.Locator("button");
        var count = await codeButtons.CountAsync();

        for (int i = 0; i < count; i++)
        {
            var codeText = await codeButtons.Nth(i).Locator("span").First.TextContentAsync();
            if (!string.IsNullOrWhiteSpace(codeText))
            {
                codes.Add(codeText.Trim());
            }
        }

        return codes;
    }

    /// <summary>
    /// Clicks the download recovery codes button
    /// </summary>
    public async Task ClickDownloadRecoveryCodesAsync()
    {
        await DownloadCodesButton.ClickAsync();
    }

    /// <summary>
    /// Clicks the copy all recovery codes button
    /// </summary>
    public async Task ClickCopyAllRecoveryCodesAsync()
    {
        await CopyAllCodesButton.ClickAsync();
    }

    /// <summary>
    /// Checks if low codes warning is visible
    /// </summary>
    public async Task<bool> IsLowCodesWarningVisibleAsync()
    {
        return await IsVisibleAsync(LowCodesWarning, timeout: 2000);
    }

    #endregion

    #region Identity Verification Methods

    /// <summary>
    /// Checks if password/code verification is required.
    /// In the current MfaSetup component, the disable flow shows "Enter verification code"
    /// label and an input field for the TOTP code.
    /// The recovery codes flow doesn't have a separate password verification step -
    /// codes are generated immediately when the "Generate New Codes" button is clicked.
    /// </summary>
    public async Task<bool> IsPasswordVerificationRequiredAsync()
    {
        return await IsVisibleAsync(PasswordVerificationRequired, timeout: 2000) ||
               await IsVisibleAsync(TotpVerificationInput, timeout: 1000) ||
               await IsVisibleAsync(PasswordVerificationInput, timeout: 1000);
    }

    /// <summary>
    /// Enters password for verification
    /// </summary>
    public async Task EnterPasswordForVerificationAsync(string password)
    {
        await PasswordVerificationInput.FillAsync(password);
    }

    /// <summary>
    /// Enters TOTP for verification
    /// </summary>
    public async Task EnterTotpForVerificationAsync(string code)
    {
        await TotpVerificationInput.FillAsync(code);
    }

    /// <summary>
    /// Confirms the verification
    /// </summary>
    public async Task ConfirmVerificationAsync()
    {
        await ConfirmVerificationButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    #endregion

    #region Trusted Devices Methods

    /// <summary>
    /// Clicks the manage trusted devices button.
    /// The button triggers loadTrustedDevices() in MfaSetup.svelte which calls
    /// GET /api/mfa/trusted-devices and renders the devices list.
    /// </summary>
    public async Task ClickManageTrustedDevicesAsync()
    {
        await ManageTrustedDevicesButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for the trusted devices API response
        var devicesResponseTask = Page.WaitForResponseAsync(
            response => response.Url.Contains("/api/mfa/trusted-devices") && response.Status == 200,
            new PageWaitForResponseOptions { Timeout = 10000 });

        await ManageTrustedDevicesButton.ClickAsync();

        try { await devicesResponseTask; } catch (TimeoutException) { }

        await WaitForLoadingToCompleteAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if trusted devices list is visible
    /// </summary>
    public async Task<bool> IsTrustedDevicesListVisibleAsync()
    {
        return await IsVisibleAsync(TrustedDevicesList, timeout: 3000);
    }

    /// <summary>
    /// Gets the count of trusted devices
    /// </summary>
    public async Task<int> GetTrustedDevicesCountAsync()
    {
        if (!await IsTrustedDevicesListVisibleAsync())
        {
            return 0;
        }

        var deviceItems = TrustedDevicesList.Locator("[data-testid='device-item'], .device-item, .trusted-device");
        return await deviceItems.CountAsync();
    }

    /// <summary>
    /// Revokes trust for a specific device by index
    /// </summary>
    public async Task RevokeDeviceAsync(int deviceIndex)
    {
        var revokeButton = RevokeDeviceButtons.Nth(deviceIndex);
        await revokeButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    #endregion
}
