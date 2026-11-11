using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.Auth;

/// <summary>
/// Page object for the registration page
/// </summary>
public class RegisterPage : BasePage
{
    public override string Path => "/register";

    public RegisterPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    // Element locators based on actual Svelte implementation
    private ILocator FirstNameInput => Page.Locator("[data-testid='first-name-input']");
    private ILocator LastNameInput => Page.Locator("[data-testid='last-name-input']");
    private ILocator EmailInput => Page.Locator("[data-testid='email-input']");
    private ILocator PasswordInput => Page.Locator("[data-testid='password-input']");
    private ILocator ConfirmPasswordInput => Page.Locator("[data-testid='confirm-password-input']");
    private ILocator TermsCheckbox => Page.Locator("[data-testid='terms-checkbox']");
    private ILocator RegisterButton => Page.Locator("[data-testid='register-submit-btn']");
    private ILocator LoginLink => Page.Locator("[data-testid='login-link']");

    // Error and success message selectors
    // General error uses data-testid with CSS fallback
    private ILocator GeneralErrorMessage => Page.Locator("[data-testid='register-error']");
    // Field-specific errors using data-testid
    private ILocator FirstNameError => Page.Locator("[data-testid='first-name-error']");
    private ILocator LastNameError => Page.Locator("[data-testid='last-name-error']");
    private ILocator EmailError => Page.Locator("[data-testid='email-error']");
    private ILocator PasswordError => Page.Locator("[data-testid='password-error']");
    private ILocator ConfirmPasswordError => Page.Locator("[data-testid='confirm-password-error']");
    // Terms error
    private ILocator TermsError => Page.Locator("[data-testid='terms-error']");

    // Password strength indicator (only visible when password has value)
    private ILocator PasswordStrengthBar => Page.Locator("[data-testid='password-strength-bar']");
    private ILocator PasswordStrengthText => Page.Locator("[data-testid='password-strength-text']");

    /// <summary>
    /// Enters first name
    /// </summary>
    public async Task EnterFirstNameAsync(string firstName)
    {
        await WaitForSvelteAsync();
        await FirstNameInput.FillAsync(firstName);
    }

    /// <summary>
    /// Enters last name
    /// </summary>
    public async Task EnterLastNameAsync(string lastName)
    {
        await WaitForSvelteAsync();
        await LastNameInput.FillAsync(lastName);
    }

    /// <summary>
    /// Enters email
    /// </summary>
    public async Task EnterEmailAsync(string email)
    {
        await WaitForSvelteAsync();
        await EmailInput.FillAsync(email);
    }

    /// <summary>
    /// Enters password
    /// </summary>
    public async Task EnterPasswordAsync(string password)
    {
        await WaitForSvelteAsync();
        await PasswordInput.FillAsync(password);
        // Wait for password strength calculation to complete
        await Task.Delay(200);
    }

    /// <summary>
    /// Enters confirm password
    /// </summary>
    public async Task EnterConfirmPasswordAsync(string password)
    {
        await WaitForSvelteAsync();
        await ConfirmPasswordInput.FillAsync(password);
    }

    /// <summary>
    /// Checks the terms and conditions checkbox
    /// </summary>
    public async Task AcceptTermsAsync()
    {
        await WaitForSvelteAsync();
        var isChecked = await TermsCheckbox.IsCheckedAsync();
        if (!isChecked)
        {
            await TermsCheckbox.CheckAsync();
        }
        await WaitForSvelteAsync();
    }

    /// <summary>
    /// Submits the registration form and waits for the result.
    ///
    /// The submit button is gated by a Svelte $derived `formValid` predicate that mirrors
    /// the synchronous validation in `validateForm()`. When the form is invalid, the button
    /// is `disabled` and a normal Playwright click would either time out (auto-wait for
    /// `enabled`) or be a no-op — and crucially, no validation errors get rendered because
    /// `handleRegister()` (which calls `validateForm()` and populates the `errors` rune) is
    /// only invoked from the button's submit path.
    ///
    /// To exercise the validation surface uniformly we use the form's `keypress` handler:
    /// pressing Enter on any field calls `handleRegister()` directly, which runs
    /// `validateForm()` and renders per-field error messages even when the button is disabled.
    /// This mirrors what a real keyboard user would experience and bypasses the disabled-button
    /// dead end without touching production code.
    /// </summary>
    public async Task ClickRegisterAsync()
    {
        await WaitForSvelteAsync();

        var isDisabled = await RegisterButton.IsDisabledAsync();
        if (isDisabled)
        {
            // Form is invalid client-side. Trigger handleRegister() via the Enter-key
            // path so validateForm() runs and populates per-field error messages.
            // Focus the first available field so Enter dispatches a keypress on the form.
            var focusTarget = Page.Locator(
                "[data-testid='first-name-input'], [data-testid='last-name-input'], " +
                "[data-testid='email-input'], [data-testid='password-input'], " +
                "[data-testid='confirm-password-input']").First;
            await focusTarget.FocusAsync();
            await Page.Keyboard.PressAsync("Enter");
        }
        else
        {
            await RegisterButton.ClickAsync();
        }

        // After submission, the form either:
        // 1. Shows client-side validation errors immediately (stays on /register)
        // 2. Makes an API call, then shows server-side errors (stays on /register)
        // 3. Submits successfully and navigates to /login
        try
        {
            // Poll for validation errors or navigation away from /register.
            // 5s is plenty — client-side validation is synchronous and the mocked
            // API call resolves on the next microtask.
            var deadline = DateTime.UtcNow.AddMilliseconds(5000);
            while (DateTime.UtcNow < deadline)
            {
                var errorLocator = Page.Locator(
                    "[data-testid='email-error'], [data-testid='first-name-error'], " +
                    "[data-testid='last-name-error'], [data-testid='password-error'], " +
                    "[data-testid='confirm-password-error'], [data-testid='terms-error'], " +
                    "[data-testid='register-error']");
                if (await errorLocator.CountAsync() > 0) break;
                if (!Page.Url.Contains("/register")) break;
                await Task.Delay(100);
            }

            if (Page.Url.Contains("/register"))
            {
                await WaitForSvelteAsync();
            }
        }
        catch (PlaywrightException)
        {
            // Page may have navigated during wait - expected on successful registration.
        }
    }

    /// <summary>
    /// Performs complete registration flow
    /// </summary>
    public async Task RegisterAsync(string firstName, string lastName, string email, string password, bool acceptTerms = true)
    {
        await EnterFirstNameAsync(firstName);
        await EnterLastNameAsync(lastName);
        await EnterEmailAsync(email);
        await EnterPasswordAsync(password);
        await EnterConfirmPasswordAsync(password);

        if (acceptTerms)
        {
            await AcceptTermsAsync();
        }

        await ClickRegisterAsync();
    }

    /// <summary>
    /// Clicks the login link
    /// </summary>
    public async Task ClickLoginLinkAsync()
    {
        await LoginLink.ClickAsync();
        await WaitForPageLoadAsync();
    }

    /// <summary>
    /// Checks if error message is visible (general or field-specific)
    /// </summary>
    public async Task<bool> IsErrorVisibleAsync()
    {
        // Check for general error first
        var generalError = await IsVisibleAsync(GeneralErrorMessage, timeout: 5000);
        if (generalError) return true;

        // Check for any field-specific errors using data-testid selectors
        var fieldErrorLocator = Page.Locator(
            "[data-testid='first-name-error'], [data-testid='last-name-error'], " +
            "[data-testid='email-error'], [data-testid='password-error'], " +
            "[data-testid='confirm-password-error'], [data-testid='terms-error']");
        return await fieldErrorLocator.CountAsync() > 0;
    }

    /// <summary>
    /// Gets the error message text
    /// </summary>
    public async Task<string?> GetErrorMessageAsync()
    {
        if (await IsVisibleAsync(GeneralErrorMessage, timeout: 5000))
        {
            return await GeneralErrorMessage.TextContentAsync();
        }

        // Return first field-specific error found using data-testid selectors
        var fieldErrorLocator = Page.Locator(
            "[data-testid='first-name-error'], [data-testid='last-name-error'], " +
            "[data-testid='email-error'], [data-testid='password-error'], " +
            "[data-testid='confirm-password-error'], [data-testid='terms-error']");
        if (await fieldErrorLocator.CountAsync() > 0)
        {
            return await fieldErrorLocator.First.TextContentAsync();
        }

        return null;
    }

    /// <summary>
    /// Checks if success message is visible.
    /// Registration redirects to login page on success, so check for URL change.
    /// </summary>
    public async Task<bool> IsSuccessVisibleAsync()
    {
        // Wait for redirect to login page with success message in URL.
        // Uses polling because SvelteKit navigates via history.pushState().
        try
        {
            var deadline = DateTime.UtcNow.AddMilliseconds(15000);
            while (DateTime.UtcNow < deadline)
            {
                if (Page.Url.Contains("/login") && Page.Url.Contains("registration-success"))
                {
                    await Task.Delay(150);
                    return true;
                }
                await Task.Delay(100);
            }
            // Polling completed without finding the expected URL -- registration did not succeed
            return false;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Gets the password strength indicator level
    /// </summary>
    public async Task<string?> GetPasswordStrengthAsync()
    {
        // Wait for password strength indicator to appear (only visible when password has value)
        if (!await IsVisibleAsync(PasswordStrengthText, timeout: 2000))
        {
            return null;
        }

        // Get the strength text (e.g., "Weak", "Fair", "Good", "Strong")
        var strengthText = await PasswordStrengthText.TextContentAsync();
        return strengthText?.Trim().ToLowerInvariant();
    }

    /// <summary>
    /// Checks if the register button is enabled
    /// </summary>
    public async Task<bool> IsRegisterButtonEnabledAsync()
    {
        await WaitForSvelteAsync();
        // Check for disabled attribute or aria-disabled
        var isDisabled = await RegisterButton.IsDisabledAsync();
        return !isDisabled;
    }

    /// <summary>
    /// Waits for registration success (redirect to login).
    /// Uses polling instead of WaitForURLAsync for SvelteKit client-side navigation.
    /// </summary>
    public async Task WaitForRegistrationSuccessAsync()
    {
        await WaitForSvelteNavigationAsync(30000, "/login");
    }

    /// <summary>
    /// Gets field validation error for a specific field
    /// </summary>
    public async Task<string?> GetFieldErrorAsync(string fieldName)
    {
        ILocator errorElement = fieldName.ToLowerInvariant() switch
        {
            "firstname" or "first name" => FirstNameError,
            "lastname" or "last name" => LastNameError,
            "email" => EmailError,
            "password" => PasswordError,
            "confirmpassword" or "confirm password" => ConfirmPasswordError,
            "terms" or "terms and conditions" => TermsError,
            _ => Page.Locator($"#{fieldName} + p.text-red-600, #{fieldName} ~ p.text-red-600")
        };

        if (await IsVisibleAsync(errorElement, timeout: 5000))
        {
            return await errorElement.First.TextContentAsync();
        }

        return null;
    }
}
