using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the reset password page (/reset-password?token=...).
/// Allows users to set a new password using a reset token.
/// </summary>
public class ResetPasswordPage : BasePage
{
    public override string Path => "/reset-password";

    public ResetPasswordPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Form elements
    private ILocator Form => Page.Locator("[data-testid='reset-password-form']");
    private ILocator PasswordInput => Page.Locator("[data-testid='reset-password-input']");
    private ILocator ConfirmPasswordInput => Page.Locator("[data-testid='reset-password-confirm-input']");
    private ILocator SubmitButton => Page.Locator("[data-testid='reset-password-submit']");
    private ILocator StrengthLabel => Page.Locator("[data-testid='reset-password-strength-label']");
    private ILocator MatchIndicator => Page.Locator("[data-testid='reset-password-match-indicator']");
    private ILocator Requirements => Page.Locator("[data-testid='reset-password-requirements']");

    // State containers
    private ILocator InvalidTokenContainer => Page.Locator("[data-testid='reset-password-invalid-token']");
    private ILocator SuccessContainer => Page.Locator("[data-testid='reset-password-success']");

    /// <summary>
    /// Address the page the way the reset e-mail does (EmailService /
    /// UserRolesController build <c>/reset-password?token=…&amp;email=…</c>).
    /// The SPA needs both to resolve the account the token was issued for
    /// and shows the invalid-link state when either is missing.
    /// </summary>
    public async Task NavigateWithTokenAsync(string token, string email = "e2e-user@test.com")
    {
        var url = $"{BaseUrl}/reset-password?token={Uri.EscapeDataString(token)}&email={Uri.EscapeDataString(email)}";
        await Page.GotoAsync(url, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = DefaultTimeout
        });
        await WaitForPageLoadAsync();
    }

    public async Task EnterPasswordAsync(string password)
    {
        await PasswordInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        // FillAsync clears the field, sets the value, and dispatches input+change events.
        // The reset-password page uses an explicit oninput handler (handlePasswordInput)
        // that reads input.value and assigns it to the $state variable, ensuring reliable
        // reactivity propagation even with Playwright's synthetic events.
        await PasswordInput.FillAsync(password);
        // Wait for Svelte 5 $derived reactivity to propagate:
        // oninput fires -> password $state updates -> passwordStrength $derived.by recomputes
        // -> {#if password.length > 0} block re-renders strength label.
        // Use a generous wait to account for microtask scheduling + DOM update batching.
        await WaitForSvelteAsync();
        await Task.Delay(500);
    }

    public async Task EnterConfirmPasswordAsync(string password)
    {
        await ConfirmPasswordInput.FillAsync(password);
        await WaitForSvelteAsync();
    }

    public async Task<string?> GetStrengthLabelAsync()
    {
        // Use a generous timeout to allow Svelte 5 $derived reactivity to propagate:
        // password $state change -> $derived.by passwordStrength recomputes ->
        // {#if password.length > 0} conditional block re-renders the label.
        if (!await IsVisibleAsync(StrengthLabel, timeout: 10000)) return null;
        return await GetTextContentAsync(StrengthLabel);
    }

    public async Task<bool> IsMatchIndicatorVisibleAsync()
    {
        return await IsVisibleAsync(MatchIndicator, timeout: 3000);
    }

    public async Task ClickResetAsync()
    {
        await SubmitButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsSuccessVisibleAsync()
    {
        return await IsVisibleAsync(SuccessContainer, timeout: 10000);
    }

    public async Task<bool> IsInvalidTokenVisibleAsync()
    {
        return await IsVisibleAsync(InvalidTokenContainer, timeout: 10000);
    }

    public async Task<bool> IsFormVisibleAsync()
    {
        return await IsVisibleAsync(Form, timeout: 10000);
    }

    public async Task<bool> IsSubmitDisabledAsync()
    {
        var isDisabled = await SubmitButton.GetAttributeAsync("disabled");
        return isDisabled != null;
    }

    public async Task<bool> IsRequirementsVisibleAsync()
    {
        return await IsVisibleAsync(Requirements, timeout: 3000);
    }
}
