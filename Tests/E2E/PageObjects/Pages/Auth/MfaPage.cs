using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the MFA verification and setup pages
/// </summary>
public class MfaPage : BasePage
{
    public override string Path => "/mfa";

    public MfaPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    #region Element Locators

    // MFA Verification Page Elements - from MfaLoginForm.svelte
    // input#mfa-code is in the login form, input#verification-code is in the setup wizard,
    // input#disable-code is in the disable flow
    private ILocator TotpCodeInput => Page.Locator("input#mfa-code, input#verification-code, input#disable-code").First;
    private ILocator VerifyButton => Page.Locator("[data-testid='verify-button']");
    private ILocator UseRecoveryCodeLink => Page.Locator("[data-testid='toggle-recovery-code']");
    private ILocator RecoveryCodeInput => Page.Locator("input#recovery-code");
    private ILocator RememberDeviceCheckbox => Page.Locator("input#remember-device");
    // Error messages appear as [role='alert'] inside the verification form, setup wizard, or security settings
    // The disable flow renders errors inside the security-settings Card, not inside mfa-verification-form or mfa-setup-wizard
    private ILocator ErrorMessage => Page.Locator(
        "[data-testid='mfa-verification-form'] [role='alert'], " +
        "[data-testid='mfa-setup-wizard'] [role='alert'], " +
        "[data-testid='security-settings'] [role='alert']:not([data-testid='disable-warning'])").First;
    private ILocator RemainingAttemptsText => Page.Locator("[data-testid='remaining-attempts']");
    private ILocator AccountLockedMessage => Page.Locator("[data-testid='account-locked']");
    private ILocator LockoutDurationText => Page.Locator("[data-testid='account-locked']");
    private ILocator CodeValidationError => Page.Locator(
        "[data-testid='mfa-verification-form'] [role='alert'], " +
        "[data-testid='mfa-setup-wizard'] [role='alert'], " +
        "[data-testid='security-settings'] [role='alert']:not([data-testid='disable-warning'])");

    // MFA Setup Wizard Elements - from MfaSetup.svelte
    // The setup wizard has data-testid='mfa-setup-wizard' and is rendered when step='setup'
    private ILocator SetupWizard => Page.Locator("[data-testid='mfa-setup-wizard']");
    private ILocator QrCodeImage => Page.Locator("img[alt='MFA QR Code']");
    // The manual entry key is inside a <code> element within the setup wizard
    private ILocator ManualEntryKey => Page.Locator("[data-testid='mfa-setup-wizard'] code");
    private ILocator CopyManualKeyButton => Page.Locator("[data-testid='copy-manual-key']");
    private ILocator VerifyAndEnableButton => Page.Locator("[data-testid='verify-and-enable']");
    private ILocator CancelSetupButton => Page.Locator("[data-testid='cancel-setup']");
    // MFA enabled confirmation is in step='recovery' with data-testid='mfa-enabled-confirmation'
    private ILocator MfaEnabledConfirmation => Page.Locator("[data-testid='mfa-enabled-confirmation']").Or(Page.GetByText("MFA Enabled")).First;
    // Recovery codes grid
    private ILocator RecoveryCodesDisplay => Page.Locator(".grid.grid-cols-2.gap-2");
    // Save recovery codes prompt contains "Save Your Recovery Codes" text
    private ILocator SaveRecoveryCodesPrompt => Page.GetByText("Save Your Recovery Codes");
    // Setup steps are in a list within data-testid='setup-steps'
    private ILocator SetupSteps => Page.Locator("[data-testid='setup-steps'] li");

    #endregion

    #region MFA Verification Methods

    /// <summary>
    /// Checks if currently on the MFA verification page.
    /// The /mfa page renders MfaLoginForm when authStore.requiresMfa is true.
    /// If requiresMfa is false, it redirects to /login.
    /// </summary>
    public async Task<bool> IsOnMfaVerificationPageAsync()
    {
        var url = Page.Url;
        if (url.Contains("/mfa") || url.Contains("/verify-mfa") || url.Contains("/two-factor"))
        {
            // Wait for the MFA verification form to render.
            // Primary: data-testid='mfa-verification-form' (native div wrapper in MfaLoginForm.svelte)
            // Fallback: the TOTP input (input#mfa-code) or the page container (data-testid='mfa-page')
            // Use only primary testid to avoid strict mode violations from compound selectors
            var form = Page.Locator("[data-testid='mfa-verification-form']");
            return await IsVisibleAsync(form, timeout: 10000);
        }

        // Fallback: check if the TOTP input is visible (might be on a different URL)
        var mfaCodeInput = Page.Locator("input#mfa-code");
        return await IsVisibleAsync(mfaCodeInput, timeout: 3000);
    }

    /// <summary>
    /// Checks if the TOTP input is visible
    /// </summary>
    public async Task<bool> IsTotpInputVisibleAsync()
    {
        return await IsVisibleAsync(TotpCodeInput, timeout: 3000);
    }

    /// <summary>
    /// Enters a TOTP code. Waits for the appropriate form to render first.
    /// This handles three contexts:
    /// 1. MFA login verification (MfaLoginForm.svelte) - input#mfa-code
    /// 2. MFA setup verification (MfaSetup.svelte) - input#verification-code
    /// 3. MFA disable verification (MfaSetup.svelte) - input#disable-code
    /// </summary>
    public async Task EnterTotpCodeAsync(string code)
    {
        // Wait for any TOTP/code input to be visible (covers login, setup, and disable flows)
        await TotpCodeInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await TotpCodeInput.FillAsync(code);
    }

    /// <summary>
    /// Attempts to enter a TOTP code (may be filtered by input)
    /// </summary>
    public async Task AttemptEnterTotpCodeAsync(string code)
    {
        await TotpCodeInput.PressSequentiallyAsync(code);
    }

    /// <summary>
    /// Enters TOTP code one digit at a time (for auto-submit testing)
    /// </summary>
    public async Task EnterTotpCodeOneDigitAtATimeAsync(string code)
    {
        foreach (var digit in code)
        {
            await TotpCodeInput.PressAsync(digit.ToString());
            await Task.Delay(100);
        }
    }

    /// <summary>
    /// Gets the current value of the TOTP input
    /// </summary>
    public async Task<string> GetTotpInputValueAsync()
    {
        return await TotpCodeInput.InputValueAsync();
    }

    /// <summary>
    /// Clears the TOTP input
    /// </summary>
    public async Task ClearTotpInputAsync()
    {
        await TotpCodeInput.ClearAsync();
    }

    /// <summary>
    /// Clicks the verify button on the MFA login form.
    /// The button has data-testid='verify-button' and text "Verify".
    /// Waits for it to be visible and enabled first.
    ///
    /// IMPORTANT: The MfaLoginForm auto-submits when a 6-digit TOTP code is entered
    /// (via the handleCodeInput oninput handler). If FillAsync was used to enter a
    /// 6-digit code, the form may have already been submitted by the time this method
    /// is called, causing the code to be cleared on error and the button to be disabled.
    /// In this case, we detect the already-submitted state (error/lockout visible OR
    /// button disabled with empty input) and skip the button click.
    /// </summary>
    public async Task ClickVerifyAsync()
    {
        // Check if auto-submit already succeeded and navigated away from the MFA page
        if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
        {
            return; // Form was already submitted and navigation occurred
        }

        // Ensure button is visible before clicking
        try
        {
            await VerifyButton.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000
            });
        }
        catch (TimeoutException)
        {
            // Button may have disappeared due to successful auto-submit navigation
            if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
            {
                return;
            }
            throw;
        }

        // Check if the form has already been auto-submitted (6-digit code triggers auto-submit).
        // Signs of auto-submission: error alert visible, account locked visible, or button disabled
        // with an empty code input (error response cleared the code and disabled the button).
        var errorAlert = Page.Locator(
            "[data-testid='mfa-verification-form'] [role='alert'], " +
            "[data-testid='account-locked']");
        if (await errorAlert.CountAsync() > 0)
        {
            try
            {
                if (await errorAlert.First.IsVisibleAsync())
                {
                    // Form was already submitted and an error/lockout is showing.
                    // Wait for loading to complete and return without clicking.
                    await WaitForLoadingToCompleteAsync();
                    return;
                }
            }
            catch
            {
                // Element may not be available, continue to click
            }
        }

        // If the button is disabled because the code was cleared after auto-submit,
        // wait briefly to see if an error appears (the API response may be in-flight).
        bool buttonEnabled;
        try
        {
            buttonEnabled = await VerifyButton.IsEnabledAsync();
        }
        catch
        {
            // Button may have been detached due to navigation
            if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
                return;
            throw;
        }

        if (!buttonEnabled)
        {
            // Wait for either the button to become enabled, an error to appear, or navigation.
            // Use Playwright's auto-retry assertion rather than a manual polling loop.
            try
            {
                await Assertions.Expect(VerifyButton).ToBeEnabledAsync(new LocatorAssertionsToBeEnabledOptions
                {
                    Timeout = 5000
                });
            }
            catch (PlaywrightException)
            {
                // Button didn't become enabled in time.
                // Check the three terminal states: navigation, error alert, or still disabled.
                if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
                    return;

                if (await errorAlert.CountAsync() > 0 && await errorAlert.First.IsVisibleAsync())
                {
                    await WaitForLoadingToCompleteAsync();
                    return;
                }

                // Still disabled — auto-submit already handled the submission
                if (!await VerifyButton.IsEnabledAsync())
                {
                    await WaitForLoadingToCompleteAsync();
                    return;
                }
            }

            // Re-check for navigation or error now that we're out of the wait
            if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
                return;

            if (await errorAlert.CountAsync() > 0 && await errorAlert.First.IsVisibleAsync())
            {
                await WaitForLoadingToCompleteAsync();
                return;
            }
        }

        // Final navigation check before clicking (auto-submit may have succeeded)
        if (!Page.Url.Contains("/mfa") && !Page.Url.Contains("/verify-mfa"))
            return;

        // Re-check for auto-submit errors AFTER the polling loop.
        // The button may have become enabled because isLoading=false (finally block ran)
        // while the error alert from auto-submit is now visible. Clicking again would
        // trigger a second handleSubmit with an empty code, adding confusion.
        if (await errorAlert.CountAsync() > 0)
        {
            try
            {
                if (await errorAlert.First.IsVisibleAsync())
                {
                    // Auto-submit completed with error - don't click again
                    await WaitForLoadingToCompleteAsync();
                    return;
                }
            }
            catch { /* Element may not be available, continue to click */ }
        }

        // Also check if the TOTP input is empty (auto-submit cleared it after error).
        // An empty input + visible button likely means auto-submit already handled it.
        try
        {
            var codeInput = Page.Locator("input#mfa-code, input#recovery-code").First;
            var inputValue = await codeInput.InputValueAsync();
            if (string.IsNullOrEmpty(inputValue))
            {
                // Code was cleared by auto-submit error handler - don't click
                await WaitForLoadingToCompleteAsync();
                return;
            }
        }
        catch { /* Input may not exist or be detached */ }

        await VerifyButton.ClickAsync();

        // Wait for the loading state to complete (the form shows a spinner during API call)
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Clicks to use recovery code instead
    /// </summary>
    public async Task ClickUseRecoveryCodeAsync()
    {
        await UseRecoveryCodeLink.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Enters a recovery code
    /// </summary>
    public async Task EnterRecoveryCodeAsync(string recoveryCode)
    {
        await RecoveryCodeInput.FillAsync(recoveryCode);
    }

    /// <summary>
    /// Checks the remember device checkbox
    /// </summary>
    public async Task CheckRememberDeviceAsync()
    {
        var isChecked = await RememberDeviceCheckbox.IsCheckedAsync();
        if (!isChecked)
        {
            await RememberDeviceCheckbox.CheckAsync();
        }
    }

    /// <summary>
    /// Checks if verification error is visible
    /// </summary>
    public async Task<bool> IsVerificationErrorVisibleAsync()
    {
        return await IsVisibleAsync(ErrorMessage, timeout: 3000);
    }

    /// <summary>
    /// Gets the verification error message
    /// </summary>
    public async Task<string?> GetVerificationErrorAsync()
    {
        if (!await IsVerificationErrorVisibleAsync()) return null;
        return await ErrorMessage.First.TextContentAsync();
    }

    /// <summary>
    /// Gets the code validation error message
    /// </summary>
    public async Task<string?> GetCodeValidationErrorAsync()
    {
        if (!await IsVisibleAsync(CodeValidationError, timeout: 2000)) return null;
        return await CodeValidationError.First.TextContentAsync();
    }

    /// <summary>
    /// Gets the remaining attempts count.
    /// Uses a longer timeout to account for auto-submit timing: when FillAsync triggers
    /// the oninput auto-submit, the API call + Svelte reactivity update may take time.
    /// </summary>
    public async Task<int> GetRemainingAttemptsAsync()
    {
        if (!await IsVisibleAsync(RemainingAttemptsText, timeout: 5000)) return -1;

        var text = await RemainingAttemptsText.TextContentAsync();
        if (string.IsNullOrEmpty(text)) return -1;

        // Extract number from text like "3 attempts remaining"
        var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
        return match.Success ? int.Parse(match.Groups[1].Value) : -1;
    }

    /// <summary>
    /// Checks if account locked message is visible.
    /// Uses a longer timeout because the lockout state appears after the server
    /// responds to the final failed attempt, and Svelte needs to re-render.
    /// </summary>
    public async Task<bool> IsAccountLockedMessageVisibleAsync()
    {
        return await IsVisibleAsync(AccountLockedMessage, timeout: 10000);
    }

    /// <summary>
    /// Gets the lockout duration text.
    /// Uses a longer timeout to account for server response and Svelte re-render time.
    /// </summary>
    public async Task<string?> GetLockoutDurationTextAsync()
    {
        if (!await IsVisibleAsync(LockoutDurationText, timeout: 10000)) return null;
        return await LockoutDurationText.TextContentAsync();
    }

    /// <summary>
    /// Checks if the verify button is enabled
    /// </summary>
    public async Task<bool> IsVerifyButtonEnabledAsync()
    {
        return await VerifyButton.IsEnabledAsync();
    }

    #endregion

    #region MFA Setup Methods

    /// <summary>
    /// Checks if the MFA setup wizard is visible.
    /// Uses a longer timeout because the setup requires an API call to /api/mfa/setup
    /// which must complete before the wizard renders.
    /// </summary>
    public async Task<bool> IsMfaSetupWizardVisibleAsync()
    {
        return await IsVisibleAsync(SetupWizard, timeout: 15000);
    }

    /// <summary>
    /// Checks if the QR code is visible
    /// </summary>
    public async Task<bool> IsQrCodeVisibleAsync()
    {
        return await IsVisibleAsync(QrCodeImage, timeout: 3000);
    }

    /// <summary>
    /// Gets the QR code data (otpauth URI)
    /// </summary>
    public async Task<string?> GetQrCodeDataAsync()
    {
        // The QR code is an image with src attribute containing the QR code data URI
        var src = await QrCodeImage.GetAttributeAsync("src");
        if (!string.IsNullOrEmpty(src))
        {
            if (src.StartsWith("otpauth://")) return src;

            // QR code may be a data URI or from QR generation service
            // The actual TOTP secret is in setupData.qrCodeUri which is used as img src
            return src;
        }

        // Fall back to manual entry key if QR code not available
        var manualKey = await GetManualEntryKeyAsync();
        if (!string.IsNullOrEmpty(manualKey))
        {
            // Construct otpauth URI from manual key
            return $"otpauth://totp/SailboatNexus?secret={manualKey}&issuer=SailboatNexus";
        }

        return null;
    }

    /// <summary>
    /// Gets the manual entry key
    /// </summary>
    public async Task<string?> GetManualEntryKeyAsync()
    {
        if (!await IsVisibleAsync(ManualEntryKey, timeout: 3000)) return null;
        return await ManualEntryKey.TextContentAsync();
    }

    /// <summary>
    /// Clicks the copy manual entry key button
    /// </summary>
    public async Task ClickCopyManualEntryKeyAsync()
    {
        await CopyManualKeyButton.ClickAsync();
    }

    /// <summary>
    /// Clicks verify and enable button
    /// </summary>
    public async Task ClickVerifyAndEnableAsync()
    {
        await VerifyAndEnableButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    /// <summary>
    /// Clicks cancel setup button
    /// </summary>
    public async Task ClickCancelSetupAsync()
    {
        await CancelSetupButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Checks if MFA enabled confirmation is visible
    /// </summary>
    public async Task<bool> IsMfaEnabledConfirmationVisibleAsync()
    {
        return await IsVisibleAsync(MfaEnabledConfirmation, timeout: 5000);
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

        // Recovery codes are in buttons within the grid, first span contains the code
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
    /// Checks if save recovery codes prompt is visible
    /// </summary>
    public async Task<bool> IsSaveRecoveryCodesPromptVisibleAsync()
    {
        return await IsVisibleAsync(SaveRecoveryCodesPrompt, timeout: 3000);
    }

    /// <summary>
    /// Gets the text for a specific setup step.
    /// The steps are <li> elements inside [data-testid='setup-steps'] ul.
    /// Step numbering is 1-based (step 1, step 2, step 3).
    /// </summary>
    public async Task<string?> GetSetupStepTextAsync(int stepNumber)
    {
        // Wait for the setup steps container to be visible
        var stepsContainer = Page.Locator("[data-testid='setup-steps']");
        if (!await IsVisibleAsync(stepsContainer, timeout: 5000))
        {
            return null;
        }

        // The setup steps are <li> elements within the container's <ul>
        var stepLocator = SetupSteps.Nth(stepNumber - 1);
        if (await stepLocator.CountAsync() > 0)
        {
            return await stepLocator.TextContentAsync();
        }

        return null;
    }

    #endregion
}
