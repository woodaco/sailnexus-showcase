using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.PageObjects.Pages.Auth;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Auth;

/// <summary>
/// Step definitions for login feature scenarios
/// </summary>
[Binding]
public class LoginSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public LoginSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private LoginPage GetLoginPage()
    {
        if (!_scenarioContext.TryGetValue<LoginPage>("LoginPage", out var loginPage))
        {
            loginPage = new LoginPage(Page, FrontendUrl);
            _scenarioContext.Set(loginPage, "LoginPage");
        }
        return loginPage;
    }

    [When(@"I enter email ""(.*)""")]
    public async Task WhenIEnterEmail(string email)
    {
        var loginPage = GetLoginPage();
        await loginPage.EnterEmailAsync(email);
    }

    [When(@"I enter password ""(.*)""")]
    public async Task WhenIEnterPassword(string password)
    {
        var loginPage = GetLoginPage();
        await loginPage.EnterPasswordAsync(password);
    }

    [When(@"I click Sign in")]
    [When(@"I click the sign in button")]
    [When(@"I submit the login form")]
    public async Task WhenIClickSignIn()
    {
        var loginPage = GetLoginPage();
        await loginPage.ClickSignInAsync();
    }

    [When(@"I check Remember me")]
    public async Task WhenICheckRememberMe()
    {
        var loginPage = GetLoginPage();
        await loginPage.CheckRememberMeAsync();
    }

    [When(@"I click Forgot password")]
    public async Task WhenIClickForgotPassword()
    {
        var loginPage = GetLoginPage();
        await loginPage.ClickForgotPasswordAsync();
    }

    [When(@"I click the register link")]
    public async Task WhenIClickTheRegisterLink()
    {
        var loginPage = GetLoginPage();
        await loginPage.ClickRegisterAsync();
    }

    [When(@"I login with email ""(.*)"" and password ""(.*)""")]
    public async Task WhenILoginWithEmailAndPassword(string email, string password)
    {
        var loginPage = GetLoginPage();
        await loginPage.LoginAsync(email, password);
    }

    [Then(@"I should see a login error")]
    [Then(@"I should see an authentication error")]
    public async Task ThenIShouldSeeALoginError()
    {
        // Use Playwright Expect for auto-waiting and rich failure diagnostics.
        // The error-message element has role="alert" in the frontend (Login +page.svelte).
        var errorLocator = Page.Locator("[data-testid='error-message']");
        await Assertions.Expect(errorLocator).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see the error ""(.*)""")]
    public async Task ThenIShouldSeeTheError(string expectedError)
    {
        // Use Playwright Expect for auto-waiting text assertion with proper diagnostics.
        var errorLocator = Page.Locator("[data-testid='error-message']");
        await Assertions.Expect(errorLocator).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
        await Assertions.Expect(errorLocator).ToContainTextAsync(expectedError, new LocatorAssertionsToContainTextOptions
        {
            IgnoreCase = true,
            Timeout = 3000
        });
    }

    [Then(@"I should still be on the login page")]
    public async Task ThenIShouldStillBeOnTheLoginPage()
    {
        // Assert the URL still contains /login. Use Playwright Expect for auto-retry.
        await Assertions.Expect(Page).ToHaveURLAsync(new System.Text.RegularExpressions.Regex(@"/login"), new PageAssertionsToHaveURLOptions
        {
            Timeout = 3000
        });

        // Also verify the login form is still present on the page.
        var loginButton = Page.Locator("[data-testid='login-button']");
        await Assertions.Expect(loginButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 3000
        });
    }

    [Then(@"the email field should show a validation error")]
    public async Task ThenTheEmailFieldShouldShowAValidationError()
    {
        // The login form has THREE valid signals of client-side email validation:
        //   1. The dedicated <FormError> element with data-testid='email-validation-error'
        //      (only set after handleLogin() runs validateForm()).
        //   2. The 'border-red-500' class on the email input (same trigger).
        //   3. The submit button being disabled because formValid is false
        //      (this is the *primary* gate — the form refuses to submit at all
        //      when email is empty or malformed, so handleLogin never runs and
        //      the inline error never appears).
        // Any of the three is sufficient evidence of client-side validation.
        var validationError = Page.Locator("[data-testid='email-validation-error']");
        var emailInput = Page.Locator("[data-testid='email-input']");
        var submitButton = Page.Locator("[data-testid='login-button']");

        if (await validationError.IsVisibleAsync())
        {
            await Assertions.Expect(validationError).Not.ToBeEmptyAsync();
            return;
        }

        var classAttr = await emailInput.GetAttributeAsync("class") ?? string.Empty;
        if (classAttr.Contains("border-red-500"))
        {
            return;
        }

        // The submit button is disabled by `formValid` whenever the email is
        // empty or fails the regex — that disabled state is the canonical
        // validation signal in this UX.
        Assert.True(
            await submitButton.IsDisabledAsync(),
            "Expected email validation feedback: either an inline error, the red-border class on the input, or the submit button to be disabled. None were observed.");
    }

    [Then(@"the password field should show a validation error")]
    public async Task ThenThePasswordFieldShouldShowAValidationError()
    {
        // See note on the email step: three valid signals of client-side
        // password validation. Any one of them is sufficient.
        var validationError = Page.Locator("[data-testid='password-validation-error']");
        var passwordInput = Page.Locator("[data-testid='password-input']");
        var submitButton = Page.Locator("[data-testid='login-button']");

        if (await validationError.IsVisibleAsync())
        {
            await Assertions.Expect(validationError).Not.ToBeEmptyAsync();
            return;
        }

        var classAttr = await passwordInput.GetAttributeAsync("class") ?? string.Empty;
        if (classAttr.Contains("border-red-500"))
        {
            return;
        }

        Assert.True(
            await submitButton.IsDisabledAsync(),
            "Expected password validation feedback: either an inline error, the red-border class on the input, or the submit button to be disabled. None were observed.");
    }

    [Then(@"I should see a Google sign-in option")]
    public async Task ThenIShouldSeeAGoogleSignInOption()
    {
        // Google sign-in is rendered by OAuthButtons.svelte when the
        // provider is configured. The locator matches the button's
        // data-testid plus visible text fallbacks.
        var googleButton = Page.Locator(
            "[data-testid='oauth-google-button'], " +
            "button:has-text('Continue with Google'), " +
            "a:has-text('Continue with Google')");
        await Assertions.Expect(googleButton.First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
    }
}
