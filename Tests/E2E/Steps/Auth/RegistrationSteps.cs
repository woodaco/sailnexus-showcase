using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.Auth;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Auth;

/// <summary>
/// Step definitions for registration feature scenarios
/// </summary>
[Binding]
public class RegistrationSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;
    private bool _registrationMocksInstalled;

    public RegistrationSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    /// <summary>
    /// BeforeScenario hook scoped to the User Registration feature. Installs API route mocks
    /// for POST /api/auth/register BEFORE navigation occurs (the Background step navigates to /register).
    /// Order 20 ensures this runs after ScenarioHooks.CreateBrowserContextAsync (Order 10).
    ///
    /// Without this mock, the registration POST hits the real InMemory backend which may fail
    /// due to missing email verification configuration, database issues, or other backend dependencies
    /// not fully configured in the E2E test environment.
    /// </summary>
    [BeforeScenario(Order = 20)]
    [Scope(Feature = "User Registration")]
    public async Task InstallRegistrationMocksBeforeScenario()
    {
        await EnsureRegistrationMocksInstalledAsync();
    }

    /// <summary>
    /// Installs Playwright route mocks for the registration API endpoint.
    /// The mock intercepts POST /api/auth/register and returns either a success response
    /// or a duplicate-email error, depending on whether the scenario has set up an existing user.
    /// </summary>
    private async Task EnsureRegistrationMocksInstalledAsync()
    {
        if (_registrationMocksInstalled) return;
        _registrationMocksInstalled = true;

        // Mock POST /api/auth/register
        // Handles two cases:
        // 1. Normal registration: returns success
        // 2. Duplicate email: returns 409 with "already registered" error
        await Page.RouteAsync("**/api/auth/register", async route =>
        {
            if (!route.Request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase))
            {
                await route.FallbackAsync();
                return;
            }

            // Parse the request body to check the email
            var postData = route.Request.PostData ?? "";
            var requestEmail = "";
            try
            {
                using var doc = JsonDocument.Parse(postData);
                requestEmail = doc.RootElement.TryGetProperty("email", out var emailProp)
                    ? emailProp.GetString() ?? ""
                    : "";
            }
            catch
            {
                // If we can't parse the body, proceed with success response
            }

            // Check if this email was set up as an existing user in a Given step
            var isExistingEmail = _scenarioContext.TryGetValue<string>("ExistingUserEmail", out var existingEmail)
                && requestEmail.Equals(existingEmail, StringComparison.OrdinalIgnoreCase);

            if (isExistingEmail)
            {
                // Return a 409 Conflict with a message that the frontend recognizes as a duplicate email
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 409,
                    ContentType = "application/json",
                    Body = """{"success":false,"message":"This email is already registered","error":"This email is already registered"}"""
                });
            }
            else
            {
                // Return a successful registration response
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = """{"success":true,"Success":true,"data":{"message":"Registration successful. Please check your email to verify your account."},"Data":{"Message":"Registration successful. Please check your email to verify your account."}}"""
                });
            }
        });
    }

    private RegisterPage GetRegisterPage()
    {
        if (!_scenarioContext.TryGetValue<RegisterPage>("RegisterPage", out var registerPage))
        {
            registerPage = new RegisterPage(Page, FrontendUrl);
            _scenarioContext.Set(registerPage, "RegisterPage");
        }
        return registerPage;
    }

    [When(@"I enter first name ""(.*)""")]
    public async Task WhenIEnterFirstName(string firstName)
    {
        var registerPage = GetRegisterPage();
        await registerPage.EnterFirstNameAsync(firstName);
    }

    [When(@"I enter last name ""(.*)""")]
    public async Task WhenIEnterLastName(string lastName)
    {
        var registerPage = GetRegisterPage();
        await registerPage.EnterLastNameAsync(lastName);
    }

    [When(@"I enter registration email ""(.*)""")]
    public async Task WhenIEnterRegistrationEmail(string email)
    {
        var registerPage = GetRegisterPage();
        await registerPage.EnterEmailAsync(email);
    }

    [When(@"I enter registration password ""(.*)""")]
    public async Task WhenIEnterRegistrationPassword(string password)
    {
        var registerPage = GetRegisterPage();
        await registerPage.EnterPasswordAsync(password);
    }

    [When(@"I confirm password ""(.*)""")]
    public async Task WhenIConfirmPassword(string password)
    {
        var registerPage = GetRegisterPage();
        await registerPage.EnterConfirmPasswordAsync(password);
    }

    [When(@"I accept the terms and conditions")]
    public async Task WhenIAcceptTheTermsAndConditions()
    {
        var registerPage = GetRegisterPage();
        await registerPage.AcceptTermsAsync();
    }

    [When(@"I click Register")]
    [When(@"I click the register button")]
    [When(@"I submit the registration form")]
    public async Task WhenIClickRegister()
    {
        var registerPage = GetRegisterPage();
        await registerPage.ClickRegisterAsync();
    }

    [When(@"I register with:")]
    public async Task WhenIRegisterWith(Table table)
    {
        var registerPage = GetRegisterPage();
        var row = table.Rows[0];

        if (table.Header.Contains("First Name"))
            await registerPage.EnterFirstNameAsync(row["First Name"]);

        if (table.Header.Contains("Last Name"))
            await registerPage.EnterLastNameAsync(row["Last Name"]);

        if (table.Header.Contains("Email"))
            await registerPage.EnterEmailAsync(row["Email"]);

        if (table.Header.Contains("Password"))
        {
            await registerPage.EnterPasswordAsync(row["Password"]);
            await registerPage.EnterConfirmPasswordAsync(row["Password"]);
        }

        await registerPage.AcceptTermsAsync();
        await registerPage.ClickRegisterAsync();
    }

    [Then(@"I should see a registration error")]
    public async Task ThenIShouldSeeARegistrationError()
    {
        var registerPage = GetRegisterPage();
        Assert.True(await registerPage.IsErrorVisibleAsync(), "Expected to see a registration error message but none was visible");

        // Verify the error has actual text content (not just an empty element)
        var errorMessage = await registerPage.GetErrorMessageAsync();
        Assert.False(string.IsNullOrWhiteSpace(errorMessage), "Registration error message was visible but had no text content");
    }

    [Then(@"I should see a registration success message")]
    public async Task ThenIShouldSeeARegistrationSuccessMessage()
    {
        var registerPage = GetRegisterPage();
        var isSuccess = await registerPage.IsSuccessVisibleAsync();
        Assert.True(isSuccess, $"Expected registration success redirect to /login?message=registration-success but current URL is: {Page.Url}");

        // Double-check the URL contains both the login path and the registration-success query parameter
        Assert.Contains("/login", Page.Url);
        Assert.Contains("registration-success", Page.Url);
    }

    [Then(@"the register button should be disabled")]
    public async Task ThenTheRegisterButtonShouldBeDisabled()
    {
        var registerPage = GetRegisterPage();
        Assert.False(await registerPage.IsRegisterButtonEnabledAsync(), "Expected register button to be disabled");
    }

    [Then(@"the register button should be enabled")]
    public async Task ThenTheRegisterButtonShouldBeEnabled()
    {
        var registerPage = GetRegisterPage();
        Assert.True(await registerPage.IsRegisterButtonEnabledAsync(), "Expected register button to be enabled");
    }

    [Then(@"I should see password strength indicator showing ""(.*)""")]
    public async Task ThenIShouldSeePasswordStrengthIndicatorShowing(string expectedStrength)
    {
        var registerPage = GetRegisterPage();
        var strength = await registerPage.GetPasswordStrengthAsync();
        Assert.NotNull(strength);
        Assert.Contains(expectedStrength, strength, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should see a validation error for ""([^""]*)""$")]
    public async Task ThenIShouldSeeAValidationErrorFor(string fieldName)
    {
        var registerPage = GetRegisterPage();
        var error = await registerPage.GetFieldErrorAsync(fieldName);
        Assert.NotNull(error);
        Assert.False(string.IsNullOrWhiteSpace(error),
            $"Expected a non-empty validation error for field '{fieldName}' but got empty/whitespace text");
    }

    [Then(@"I should see a validation error for ""(.*)"" with message ""(.*)""")]
    public async Task ThenIShouldSeeAValidationErrorForWithMessage(string fieldName, string expectedMessage)
    {
        var registerPage = GetRegisterPage();
        var error = await registerPage.GetFieldErrorAsync(fieldName);
        Assert.NotNull(error);
        Assert.False(string.IsNullOrWhiteSpace(error),
            $"Expected a non-empty validation error for field '{fieldName}' but got empty/whitespace text");
        Assert.Contains(expectedMessage, error, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should be redirected to verification page")]
    public async Task ThenIShouldBeRedirectedToVerificationPage()
    {
        // On successful registration, user is redirected to /login?message=registration-success.
        // Uses polling instead of WaitForURLAsync for SvelteKit client-side navigation.
        await WaitHelper.WaitForNavigationAsync(Page, "/login", timeout: 10000);

        // Verify the URL contains the registration-success query parameter
        Assert.Contains("/login", Page.Url);
        Assert.Contains("registration-success", Page.Url);
    }

    #region Additional Registration Steps

    [Given(@"a user with email ""(.*)"" already exists")]
    public async Task GivenAUserWithEmailAlreadyExists(string email)
    {
        var testDataHelper = new TestDataHelper(ServerFixture);
        await testDataHelper.CreateTestUserAsync(email, "ExistingUserPassword123!");
        _scenarioContext.Set(email, "ExistingUserEmail");
    }

    [When(@"I click the login link from registration")]
    public async Task WhenIClickTheLoginLinkFromRegistration()
    {
        var registerPage = GetRegisterPage();
        await registerPage.ClickLoginLinkAsync();
    }

    [When(@"I press Tab to navigate through the form")]
    public async Task WhenIPressTabToNavigateThroughTheForm()
    {
        // Press Tab multiple times to navigate through form fields
        for (int i = 0; i < 6; i++)
        {
            await Page.Keyboard.PressAsync("Tab");
            await Task.Delay(100);
        }
    }

    [Then(@"the first name field should contain ""(.*)""")]
    public async Task ThenTheFirstNameFieldShouldContain(string expectedValue)
    {
        // Use data-testid selector consistent with the RegisterPage page object
        var firstNameInput = Page.Locator("[data-testid='first-name-input']");
        await firstNameInput.WaitForAsync(new LocatorWaitForOptions { Timeout = 5000 });
        var actualValue = await firstNameInput.InputValueAsync();
        Assert.Equal(expectedValue, actualValue);
    }

    [Then(@"the last name field should contain ""(.*)""")]
    public async Task ThenTheLastNameFieldShouldContain(string expectedValue)
    {
        // Use data-testid selector consistent with the RegisterPage page object
        var lastNameInput = Page.Locator("[data-testid='last-name-input']");
        await lastNameInput.WaitForAsync(new LocatorWaitForOptions { Timeout = 5000 });
        var actualValue = await lastNameInput.InputValueAsync();
        Assert.Equal(expectedValue, actualValue);
    }

    [Then(@"the focus order should be logical")]
    public async Task ThenTheFocusOrderShouldBeLogical()
    {
        // Reset focus to the start of the page, then Tab through and record the order
        await Page.Locator("[data-testid='first-name-input']").FocusAsync();

        // Expected tab order based on the registration form layout
        var expectedOrder = new[] { "first-name-input", "last-name-input", "email-input", "password-input" };
        var actualOrder = new List<string>();

        // Record first focused element
        var firstTestId = await Page.EvaluateAsync<string>(
            "document.activeElement?.getAttribute('data-testid') || ''");
        actualOrder.Add(firstTestId ?? "");

        // Tab through remaining fields and record each one
        for (int i = 1; i < expectedOrder.Length; i++)
        {
            await Page.Keyboard.PressAsync("Tab");
            await Task.Delay(100);
            var testId = await Page.EvaluateAsync<string>(
                "document.activeElement?.getAttribute('data-testid') || ''");
            actualOrder.Add(testId ?? "");
        }

        // Verify the focus order matches the expected logical order
        for (int i = 0; i < expectedOrder.Length; i++)
        {
            Assert.Equal(expectedOrder[i], actualOrder[i]);
        }
    }

    [Then(@"all form fields should be keyboard accessible")]
    public async Task ThenAllFormFieldsShouldBeKeyboardAccessible()
    {
        // Fill the form with valid data so the submit button becomes enabled
        // and focusable. A disabled <button> cannot receive focus, so this
        // step must populate the form first.
        await Page.FillAsync("[data-testid='first-name-input']", "Test");
        await Page.FillAsync("[data-testid='last-name-input']", "User");
        await Page.FillAsync("[data-testid='email-input']", $"keyboard-{Guid.NewGuid():N}@example.com");
        await Page.FillAsync("[data-testid='password-input']", "ValidPass123!");
        await Page.FillAsync("[data-testid='confirm-password-input']", "ValidPass123!");
        await Page.CheckAsync("[data-testid='terms-checkbox']");
        await Page.WaitForSelectorAsync(
            "[data-testid='register-submit-btn']:not([disabled])",
            new PageWaitForSelectorOptions { Timeout = 5000 });

        // Verify every registration form field is focusable using data-testid selectors
        var fieldTestIds = new[]
        {
            "first-name-input", "last-name-input", "email-input",
            "password-input", "confirm-password-input", "terms-checkbox",
            "register-submit-btn"
        };

        foreach (var testId in fieldTestIds)
        {
            var field = Page.Locator($"[data-testid='{testId}']");
            var count = await field.CountAsync();
            Assert.True(count > 0, $"Expected field with data-testid='{testId}' to exist on the page");

            var tabIndex = await field.GetAttributeAsync("tabindex");
            // Field should be focusable: either no tabindex attribute (browser default) or tabindex >= 0
            if (tabIndex != null)
            {
                Assert.True(int.Parse(tabIndex) >= 0,
                    $"Field '{testId}' has tabindex={tabIndex} which makes it not keyboard accessible");
            }

            // Verify the field can actually receive focus
            await field.FocusAsync();
            var isFocused = await Page.EvaluateAsync<bool>(
                $"document.activeElement?.getAttribute('data-testid') === '{testId}'");
            Assert.True(isFocused, $"Field '{testId}' should receive focus but did not");
        }
    }

    #endregion
}
