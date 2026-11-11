using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.PageObjects.Pages.Auth;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Auth;

/// <summary>
/// Step definitions for password reset feature scenarios.
///
/// Covers the forgot password flow (/forgot-password):
///   - Email submission, success state, try again, back to login
///
/// And the reset password flow (/reset-password?token=...):
///   - Token validation, password entry, strength meter, match indicator,
///     successful reset, submit disabled when passwords don't match
///
/// Each step uses ForgotPasswordPage and ResetPasswordPage page objects.
/// API route mocks are installed via BeforeScenario to ensure predictable responses.
/// </summary>
[Binding]
public class PasswordResetSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public PasswordResetSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private bool _resetMocksInstalled;

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    /// <summary>
    /// BeforeScenario hook scoped to the Password Reset feature. Installs API route mocks
    /// for password reset endpoints that may fail in the E2E test environment.
    /// Order 20 ensures this runs after ScenarioHooks.CreateBrowserContextAsync (Order 10).
    /// </summary>
    [BeforeScenario(Order = 20)]
    [Scope(Feature = "Password Reset")]
    public async Task InstallPasswordResetMocksBeforeScenario()
    {
        await EnsureResetMocksInstalledAsync();
    }

    /// <summary>
    /// Installs Playwright route mocks for password reset API endpoints.
    /// The forgot password page calls /api/auth/forgot-password to send a reset link.
    /// The reset password page calls /api/auth/reset-password to submit the new password.
    /// These may fail in the InMemory test environment due to missing email/identity
    /// provider dependencies. Mocking ensures predictable behavior.
    /// </summary>
    private async Task EnsureResetMocksInstalledAsync()
    {
        if (_resetMocksInstalled) return;
        _resetMocksInstalled = true;

        // POST /api/auth/forgot-password - sends reset email
        await Page.RouteAsync("**/api/auth/forgot-password", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Message":"Reset email sent","message":"Reset email sent","Data":null,"data":null}"""
        }));

        // POST /api/auth/reset-password - resets password with token
        await Page.RouteAsync("**/api/auth/reset-password", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Message":"Password reset successful","message":"Password reset successful","Data":null,"data":null}"""
        }));

        // POST /api/auth/validate-reset-token - validates the reset token
        await Page.RouteAsync("**/api/auth/validate-reset-token", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = """{"Success":true,"success":true,"Data":{"isValid":true},"data":{"isValid":true}}"""
        }));
    }

    #region Page Object Helpers

    private ForgotPasswordPage GetForgotPasswordPage()
    {
        if (!_scenarioContext.TryGetValue<ForgotPasswordPage>("ForgotPasswordPage", out var page))
        {
            page = new ForgotPasswordPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "ForgotPasswordPage");
        }
        return page;
    }

    private ResetPasswordPage GetResetPasswordPage()
    {
        if (!_scenarioContext.TryGetValue<ResetPasswordPage>("ResetPasswordPage", out var page))
        {
            page = new ResetPasswordPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "ResetPasswordPage");
        }
        return page;
    }

    #endregion

    #region Given Steps

    // NOTE: "I am on the forgot password page" is defined in NavigationSteps.cs (shared).
    // Do NOT re-define it here to avoid ambiguous step definition errors.

    [Given(@"I am on the reset password page with a valid token")]
    public async Task GivenIAmOnTheResetPasswordPageWithAValidToken()
    {
        var resetPage = GetResetPasswordPage();
        await resetPage.NavigateWithTokenAsync("valid-test-token-12345");
    }

    [Given(@"I am on the reset password page without a token")]
    public async Task GivenIAmOnTheResetPasswordPageWithoutAToken()
    {
        var resetPage = GetResetPasswordPage();
        // Navigate to the reset password page without providing a token parameter.
        // The page should detect the missing token and show an error/invalid token state.
        await Page.GotoAsync($"{FrontendUrl}/reset-password", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });
        await resetPage.WaitForPageLoadAsync();
    }

    #endregion

    #region When Steps

    [When(@"I enter forgot password email ""(.*)""")]
    public async Task WhenIEnterForgotPasswordEmail(string email)
    {
        var forgotPage = GetForgotPasswordPage();
        await forgotPage.EnterEmailAsync(email);
        _scenarioContext.Set(email, "SubmittedEmail");
    }

    [When(@"I click send reset link")]
    public async Task WhenIClickSendResetLink()
    {
        var forgotPage = GetForgotPasswordPage();
        await forgotPage.ClickSendResetAsync();
    }

    [When(@"I click try again")]
    public async Task WhenIClickTryAgain()
    {
        var forgotPage = GetForgotPasswordPage();
        await forgotPage.ClickTryAgainAsync();
    }

    [When(@"I click back to login")]
    public async Task WhenIClickBackToLogin()
    {
        var forgotPage = GetForgotPasswordPage();
        await forgotPage.ClickBackToLoginAsync();
    }

    [When(@"I enter reset password ""(.*)""")]
    public async Task WhenIEnterResetPassword(string password)
    {
        var resetPage = GetResetPasswordPage();
        await resetPage.EnterPasswordAsync(password);
    }

    [When(@"I enter reset confirm password ""(.*)""")]
    public async Task WhenIEnterResetConfirmPassword(string password)
    {
        var resetPage = GetResetPasswordPage();
        await resetPage.EnterConfirmPasswordAsync(password);
    }

    [When(@"I click reset password submit")]
    public async Task WhenIClickResetPasswordSubmit()
    {
        var resetPage = GetResetPasswordPage();
        await resetPage.ClickResetAsync();
    }

    #endregion

    #region Then Steps

    [Then(@"I should see the forgot password form")]
    public async Task ThenIShouldSeeTheForgotPasswordForm()
    {
        var forgotPage = GetForgotPasswordPage();
        Assert.True(await forgotPage.IsFormVisibleAsync(),
            "Expected the forgot password form to be visible");
    }

    [Then(@"I should see the email input on forgot password")]
    public async Task ThenIShouldSeeTheEmailInputOnForgotPassword()
    {
        var emailInput = Page.Locator("[data-testid='forgot-password-email']");
        await Assertions.Expect(emailInput).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see the submit button on forgot password")]
    public async Task ThenIShouldSeeTheSubmitButtonOnForgotPassword()
    {
        var submitButton = Page.Locator("[data-testid='forgot-password-submit']");
        await Assertions.Expect(submitButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"I should see the forgot password success state")]
    public async Task ThenIShouldSeeTheForgotPasswordSuccessState()
    {
        var forgotPage = GetForgotPasswordPage();
        Assert.True(await forgotPage.IsSuccessVisibleAsync(),
            "Expected the forgot password success state to be visible");
    }

    [Then(@"I should see the submitted email displayed")]
    public async Task ThenIShouldSeeTheSubmittedEmailDisplayed()
    {
        var forgotPage = GetForgotPasswordPage();
        var displayedEmail = await forgotPage.GetDisplayedEmailAsync();
        Assert.NotNull(displayedEmail);
        Assert.NotEmpty(displayedEmail);
    }

    [Then(@"the displayed email should be ""(.*)""")]
    public async Task ThenTheDisplayedEmailShouldBe(string expectedEmail)
    {
        var forgotPage = GetForgotPasswordPage();
        var displayedEmail = await forgotPage.GetDisplayedEmailAsync();
        Assert.NotNull(displayedEmail);
        Assert.Contains(expectedEmail, displayedEmail, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"the forgot password submit button should be disabled")]
    public async Task ThenTheForgotPasswordSubmitButtonShouldBeDisabled()
    {
        var forgotPage = GetForgotPasswordPage();
        Assert.True(await forgotPage.IsSubmitDisabledAsync(),
            "Expected the forgot password submit button to be disabled for invalid email");
    }

    [Then(@"I should be on the ""(.*)"" page")]
    [Scope(Feature = "Password Reset")]
    public async Task ThenIShouldBeOnThePage(string pageName)
    {
        await Assertions.Expect(Page).ToHaveURLAsync(
            new System.Text.RegularExpressions.Regex($"/{pageName}", System.Text.RegularExpressions.RegexOptions.IgnoreCase),
            new PageAssertionsToHaveURLOptions { Timeout = 10000 });
    }

    [Then(@"I should see the reset password form")]
    public async Task ThenIShouldSeeTheResetPasswordForm()
    {
        var resetPage = GetResetPasswordPage();
        Assert.True(await resetPage.IsFormVisibleAsync(),
            "Expected the reset password form to be visible");
    }

    [Then(@"I should see the invalid token message")]
    public async Task ThenIShouldSeeTheInvalidTokenMessage()
    {
        var resetPage = GetResetPasswordPage();
        Assert.True(await resetPage.IsInvalidTokenVisibleAsync(),
            "Expected the invalid token message to be visible when no token is provided");
    }

    [Then(@"I should see password strength label ""(.*)""")]
    public async Task ThenIShouldSeePasswordStrengthLabel(string expectedStrength)
    {
        var resetPage = GetResetPasswordPage();
        var strengthLabel = await resetPage.GetStrengthLabelAsync();
        Assert.NotNull(strengthLabel);
        Assert.Contains(expectedStrength, strengthLabel, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should see the password match indicator")]
    public async Task ThenIShouldSeeThePasswordMatchIndicator()
    {
        var resetPage = GetResetPasswordPage();
        Assert.True(await resetPage.IsMatchIndicatorVisibleAsync(),
            "Expected the password match indicator to be visible when passwords match");
    }

    [Then(@"I should see the reset password success state")]
    public async Task ThenIShouldSeeTheResetPasswordSuccessState()
    {
        var resetPage = GetResetPasswordPage();
        Assert.True(await resetPage.IsSuccessVisibleAsync(),
            "Expected the reset password success state to be visible after successful reset");
    }

    [Then(@"the reset password submit button should be disabled")]
    public async Task ThenTheResetPasswordSubmitButtonShouldBeDisabled()
    {
        var resetPage = GetResetPasswordPage();
        Assert.True(await resetPage.IsSubmitDisabledAsync(),
            "Expected the reset password submit button to be disabled when passwords don't match");
    }

    #endregion
}
