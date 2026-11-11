using Microsoft.Playwright;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the login page
/// </summary>
public class LoginPage : BasePage
{
    public override string Path => "/login";

    public LoginPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Element locators using data-testid attributes from the Svelte page
    private ILocator EmailInput => Page.Locator("[data-testid='email-input']");
    private ILocator PasswordInput => Page.Locator("[data-testid='password-input']");
    private ILocator SignInButton => Page.Locator("[data-testid='login-button']");
    private ILocator RememberMeCheckbox => Page.Locator("[data-testid='remember-me']");
    private ILocator ForgotPasswordLink => Page.Locator("[data-testid='forgot-password-link']");
    private ILocator RegisterLink => Page.Locator("[data-testid='register-link']");
    private ILocator ErrorMessage => Page.Locator("[data-testid='error-message']");
    private ILocator EmailValidationError => Page.Locator("[data-testid='email-validation-error']");
    private ILocator PasswordValidationError => Page.Locator("[data-testid='password-validation-error']");

    /// <summary>
    /// Enters email in the email input field
    /// </summary>
    public async Task EnterEmailAsync(string email)
    {
        await WaitForSvelteAsync();
        await EmailInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await EmailInput.FillAsync(email);
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Enters password in the password input field
    /// </summary>
    public async Task EnterPasswordAsync(string password)
    {
        await WaitForSvelteAsync();
        await PasswordInput.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible });
        await PasswordInput.FillAsync(password);
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the sign in button and waits for the form to be processed.
    /// After clicking, either validation errors appear (staying on login page)
    /// or the login API call starts and potentially navigates away.
    /// </summary>
    public async Task ClickSignInAsync()
    {
        await WaitForSvelteAsync();

        // The submit button is disabled (via `disabled={!formValid || ...}`)
        // until the email is well-formed and the password meets the minimum
        // length. Clicking a disabled <button type="submit"> does nothing
        // and would force Playwright to wait until its actionability timeout
        // expires. For invalid-input scenarios the disabled state IS the
        // client-side validation signal, so don't attempt the click.
        if (await SignInButton.IsDisabledAsync())
        {
            return;
        }

        await SignInButton.ClickAsync();

        // Wait for Svelte reactivity to process the form submission.
        await WaitForSvelteAsync();

        // Either an error toast/inline error appears (we stay on /login) or
        // SvelteKit navigates away. WaitForNavigationAsync handles the success
        // path; on failure it times out and we observe the still-/login URL.
        try
        {
            await WaitHelper.WaitForNavigationAsync(Page);
        }
        catch (TimeoutException)
        {
            // Stayed on /login — caller's assertions on error visibility / URL
            // will surface the actual outcome.
        }

        if (Page.Url.Contains("/login"))
        {
            await WaitForSvelteAsync();
        }
    }

    /// <summary>
    /// Performs complete login flow
    /// </summary>
    public async Task LoginAsync(string email, string password)
    {
        await EnterEmailAsync(email);
        await EnterPasswordAsync(password);
        await ClickSignInAsync();
    }

    /// <summary>
    /// Checks the remember me checkbox
    /// </summary>
    public async Task CheckRememberMeAsync()
    {
        await WaitForSvelteAsync();
        var isChecked = await RememberMeCheckbox.IsCheckedAsync();
        if (!isChecked)
        {
            await RememberMeCheckbox.CheckAsync();
        }
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Clicks the forgot password link
    /// </summary>
    public async Task ClickForgotPasswordAsync()
    {
        await WaitForSvelteAsync();
        await ForgotPasswordLink.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Clicks the register link
    /// </summary>
    public async Task ClickRegisterAsync()
    {
        await WaitForSvelteAsync();
        await RegisterLink.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Checks if error message is visible
    /// </summary>
    public async Task<bool> IsErrorVisibleAsync()
    {
        await WaitForSvelteAsync();
        return await IsVisibleAsync(ErrorMessage, timeout: 5000);
    }

    /// <summary>
    /// Gets the error message text
    /// </summary>
    public async Task<string?> GetErrorMessageAsync()
    {
        if (!await IsErrorVisibleAsync()) return null;
        return await ErrorMessage.TextContentAsync();
    }

    /// <summary>
    /// Checks if the email input has validation error.
    /// Frontend shows validation errors as inline elements with data-testid='email-validation-error'
    /// and adds 'border-red-500' class to the input.
    /// </summary>
    public async Task<bool> HasEmailValidationErrorAsync()
    {
        await WaitForSvelteAsync();

        // Check for the validation error element via data-testid (most reliable)
        var hasErrorText = await IsVisibleAsync(EmailValidationError, timeout: 3000);
        if (hasErrorText) return true;

        // Fallback: check for red border on input (errors.email adds 'border-red-500' class)
        var hasRedBorder = await EmailInput.EvaluateAsync<bool>(@"el => {
            const classes = el.className || '';
            return classes.includes('border-red-500');
        }");

        return hasRedBorder;
    }

    /// <summary>
    /// Checks if the password input has validation error.
    /// Frontend shows validation errors as inline elements with data-testid='password-validation-error'
    /// and adds 'border-red-500' class to the input.
    /// </summary>
    public async Task<bool> HasPasswordValidationErrorAsync()
    {
        await WaitForSvelteAsync();

        // Check for the validation error element via data-testid (most reliable)
        var hasErrorText = await IsVisibleAsync(PasswordValidationError, timeout: 3000);
        if (hasErrorText) return true;

        // Fallback: check for red border on input (errors.password adds 'border-red-500' class)
        var hasRedBorder = await PasswordInput.EvaluateAsync<bool>(@"el => {
            const classes = el.className || '';
            return classes.includes('border-red-500');
        }");

        return hasRedBorder;
    }

    // OAuth buttons (Google + Apple) only render when the provider is configured
    // in the DB. See OAuthButtons.svelte / /api/auth/oauth/providers.
    private ILocator GoogleSignInButton => Page.Locator("[data-testid='oauth-google-button']");
    private ILocator AppleSignInButton => Page.Locator("[data-testid='oauth-apple-button']");

    /// <summary>
    /// Checks if the Google continue button is rendered. It only renders when
    /// an admin has stored a Google Client ID + Secret.
    /// </summary>
    public async Task<bool> IsGoogleSignInAvailableAsync()
    {
        await WaitForSvelteAsync();
        return await GoogleSignInButton.CountAsync() > 0;
    }

    /// <summary>
    /// Checks if the Apple continue button is rendered. It only renders when
    /// an admin has stored Apple Services ID + team/key ID + .p8 private key.
    /// </summary>
    public async Task<bool> IsAppleSignInAvailableAsync()
    {
        await WaitForSvelteAsync();
        return await AppleSignInButton.CountAsync() > 0;
    }

    /// <summary>
    /// Clicks the Google continue button. Note: this triggers a full-page
    /// redirect to Google's consent screen, which E2E tests typically stop at.
    /// </summary>
    public async Task ClickGoogleSignInAsync()
    {
        await WaitForSvelteAsync();
        await GoogleSignInButton.ClickAsync();
    }

    /// <summary>
    /// Clicks the Apple continue button. Triggers a redirect to Apple's
    /// Sign in with Apple consent screen.
    /// </summary>
    public async Task ClickAppleSignInAsync()
    {
        await WaitForSvelteAsync();
        await AppleSignInButton.ClickAsync();
    }

    /// <summary>
    /// Waits for successful login redirect.
    /// Login success redirects to '/app' which then redirects to '/app/dashboard'.
    /// Uses polling instead of WaitForURLAsync because SvelteKit navigates via
    /// history.pushState()/goto() which never fires the browser "Load" event.
    /// </summary>
    public async Task WaitForLoginSuccessAsync(string expectedPath = "/app")
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(30000);
        while (DateTime.UtcNow < deadline)
        {
            if (!Page.Url.Contains("/login"))
            {
                await Task.Delay(200);
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException($"Timeout waiting for navigation away from /login. Current URL: {Page.Url}");
    }

    /// <summary>
    /// Checks if we're still on the login page by verifying both URL and form presence.
    /// </summary>
    public async Task<bool> IsOnLoginPageAsync()
    {
        // Check the URL contains /login
        if (!Page.Url.Contains("/login")) return false;

        // Also verify the login form is actually rendered (not just a redirect in progress)
        return await IsVisibleAsync(SignInButton, timeout: 2000);
    }
}
