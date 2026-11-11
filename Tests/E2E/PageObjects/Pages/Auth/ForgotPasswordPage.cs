using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the forgot password page (/forgot-password).
/// Allows users to request a password reset email.
/// </summary>
public class ForgotPasswordPage : BasePage
{
    public override string Path => "/forgot-password";

    public ForgotPasswordPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Form elements
    private ILocator Form => Page.Locator("[data-testid='forgot-password-form']");
    private ILocator EmailInput => Page.Locator("[data-testid='forgot-password-email']");
    private ILocator SubmitButton => Page.Locator("[data-testid='forgot-password-submit']");
    private ILocator BackLink => Page.Locator("[data-testid='forgot-password-back-link']");

    // Success state elements
    private ILocator SuccessContainer => Page.Locator("[data-testid='forgot-password-success']");
    private ILocator EmailDisplay => Page.Locator("[data-testid='forgot-password-email-display']");
    private ILocator TryAgainButton => Page.Locator("[data-testid='forgot-password-try-again']");

    public async Task EnterEmailAsync(string email)
    {
        await EmailInput.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        await EmailInput.FillAsync(email);
        await WaitForSvelteAsync();
    }

    public async Task ClickSendResetAsync()
    {
        await SubmitButton.ClickAsync();
        await WaitForSvelteAsync();
    }

    public async Task<bool> IsSuccessVisibleAsync()
    {
        return await IsVisibleAsync(SuccessContainer, timeout: 10000);
    }

    public async Task<string?> GetDisplayedEmailAsync()
    {
        return await GetTextContentAsync(EmailDisplay);
    }

    public async Task ClickTryAgainAsync()
    {
        await TryAgainButton.ClickAsync();
        await WaitForSvelteAsync();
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

    public async Task ClickBackToLoginAsync()
    {
        await BackLink.ClickAsync();
        await WaitForPageLoadAsync();
    }
}
