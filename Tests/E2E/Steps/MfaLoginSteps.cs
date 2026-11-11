using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.Auth;
using SailNexus.Tests.E2E.Steps.Auth;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// T-0309: Step definitions for the MFA login happy-path E2E scenario.
///
/// Every Given/When/Then step phrase used by Features/Auth/MfaLogin.feature has a
/// matching binding here. Phrasings are intentionally distinct from the broader
/// MfaSteps / LoginSteps / NavigationSteps catalogues so Reqnroll never sees an
/// ambiguous step match.
///
/// The scenario installs scoped Playwright route mocks for the three auth API
/// endpoints touched by the happy path:
///   1. POST /api/auth/login        - first stage; returns requiresMfa=true + mfaToken
///   2. POST /api/mfa/validate      - second stage; verifies TOTP and returns JWT
///   3. GET  /api/auth/me           - dashboard hydration after MFA success
/// The TOTP secret is generated for this scenario, stored in scenario context, and
/// fed to TotpHelper.GenerateCode() to derive a valid code at submit time.
/// </summary>
[Binding]
public class MfaLoginSteps
{
    // Display name surfaced in the user dropdown after MFA validation.
    private const string SeededDisplayName = "Test User";
    private const string SeededFirstName = "Test";
    private const string SeededLastName = "User";
    private const string SeededPassword = "TestPassword123!";
    // Well-known Base32 TOTP secret (RFC 6238 reference value used by other tests).
    private const string SeededTotpSecret = "JBSWY3DPEHPK3PXP";

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public MfaLoginSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private LoginPage GetLoginPage()
    {
        if (!_scenarioContext.TryGetValue<LoginPage>("MfaHappyPath_LoginPage", out var page))
        {
            page = new LoginPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "MfaHappyPath_LoginPage");
        }
        return page;
    }

    private MfaPage GetMfaPage()
    {
        if (!_scenarioContext.TryGetValue<MfaPage>("MfaHappyPath_MfaPage", out var page))
        {
            page = new MfaPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "MfaHappyPath_MfaPage");
        }
        return page;
    }

    private MfaHappyPathUser SeededUser => _scenarioContext.Get<MfaHappyPathUser>("MfaHappyPath_User");

    [Given(@"a seeded MFA-enabled test user exists for the happy-path login scenario")]
    public Task GivenSeededMfaUserExists()
    {
        var seeded = new MfaHappyPathUser(
            Id: "mfa-happy-path-user-id",
            Email: "mfa-happy-path@test.com",
            Password: SeededPassword,
            TotpSecret: SeededTotpSecret,
            DisplayName: SeededDisplayName,
            FirstName: SeededFirstName,
            LastName: SeededLastName);
        _scenarioContext.Set(seeded, "MfaHappyPath_User");
        return Task.CompletedTask;
    }

    [Given(@"I navigate to the login page for the MFA happy-path scenario")]
    public async Task GivenINavigateToLoginPageForMfaHappyPath()
    {
        // Make sure no prior auth state leaks in (other scenarios in the suite may
        // pre-seed Authorization headers via AuthenticationHelper).
        await Page.Context.SetExtraHTTPHeadersAsync(new Dictionary<string, string>());

        await InstallHappyPathRouteMocksAsync();

        await Page.GotoAsync($"{FrontendUrl}/login", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });

        // Wait for Svelte hydration: the login button is the canonical signal the
        // login form is mounted and interactive. Hydration can take longer than
        // the IsOnLoginPageAsync 2s budget under parallel test load.
        await Page.Locator("[data-testid='login-button']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 20000
        });

        var loginPage = GetLoginPage();
        Assert.True(await loginPage.IsOnLoginPageAsync(),
            $"Expected to be on /login. Current URL: {Page.Url}");
    }

    [When(@"I submit the seeded MFA user email and password on the login form")]
    public async Task WhenISubmitSeededCredentials()
    {
        var loginPage = GetLoginPage();
        await loginPage.LoginAsync(SeededUser.Email, SeededUser.Password);
    }

    [Then(@"the MFA challenge prompt should appear for the seeded MFA user")]
    public async Task ThenMfaChallengeShouldAppear()
    {
        // SvelteKit redirects to /mfa via goto() after the requiresMfa response.
        var deadline = DateTime.UtcNow.AddMilliseconds(15000);
        while (DateTime.UtcNow < deadline)
        {
            if (Page.Url.Contains("/mfa")) break;
            await Task.Delay(100);
        }
        Assert.True(Page.Url.Contains("/mfa"),
            $"Expected to land on /mfa after submitting credentials. Current URL: {Page.Url}");

        var mfaPage = GetMfaPage();
        Assert.True(await mfaPage.IsOnMfaVerificationPageAsync(),
            "Expected the MFA verification form to be visible.");
        Assert.True(await mfaPage.IsTotpInputVisibleAsync(),
            "Expected the TOTP input to be visible on the MFA challenge.");
    }

    [When(@"I submit a valid TOTP code generated from the seeded MFA fixture secret")]
    public async Task WhenISubmitValidTotpFromSeededFixture()
    {
        var code = TotpHelper.GenerateCode(SeededUser.TotpSecret);
        var mfaPage = GetMfaPage();
        await mfaPage.EnterTotpCodeAsync(code);
        // The login form auto-submits on the 6th digit; ClickVerifyAsync is idempotent
        // and tolerates the auto-submit case (returns early if navigation already happened).
        await mfaPage.ClickVerifyAsync();
    }

    [Then(@"I should land on the app dashboard URL after MFA validation")]
    public async Task ThenIShouldLandOnAppDashboard()
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(20000);
        while (DateTime.UtcNow < deadline)
        {
            var url = Page.Url;
            if (url.Contains("/app/dashboard") || url.EndsWith("/app") || url.Contains("/app/"))
            {
                if (!url.Contains("/mfa") && !url.Contains("/login")) break;
            }
            await Task.Delay(150);
        }

        Assert.True(Page.Url.Contains("/app"),
            $"Expected to be navigated under /app after MFA. Current URL: {Page.Url}");
        Assert.False(Page.Url.Contains("/login"),
            $"Should not have bounced back to /login. Current URL: {Page.Url}");
        Assert.False(Page.Url.Contains("/mfa"),
            $"Should have left the /mfa challenge. Current URL: {Page.Url}");
    }

    [Then(@"the dashboard user menu should display the seeded MFA user display name")]
    public async Task ThenUserMenuShowsDisplayName()
    {
        // The user menu trigger sits in the header. UserMenu.svelte renders the user's
        // display name via [data-testid='user-name'] when the dropdown opens, and may
        // also surface the avatar/name on the trigger.
        var userMenuButton = Page.Locator(
            "[data-testid='header-user-menu-button'], [data-testid='user-menu'] button").First;

        await userMenuButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });

        await userMenuButton.ClickAsync();

        var userName = Page.Locator(
            "[data-testid='user-dropdown'] [data-testid='user-name'], [data-testid='user-name']").First;

        await userName.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000
        });

        var text = await userName.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(text),
            "Expected the user-name element to have visible text.");
        Assert.Contains(SeededUser.DisplayName, text!.Trim(),
            StringComparison.OrdinalIgnoreCase);
    }

    private async Task InstallHappyPathRouteMocksAsync()
    {
        var seeded = SeededUser;

        // Stage 1: /api/auth/login → requiresMfa=true with an mfaToken (we reuse the
        // user id, matching the convention in MfaSteps).
        await Page.RouteAsync("**/api/auth/login", async route =>
        {
            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = JsonSerializer.Serialize(new
                {
                    success = true,
                    data = new
                    {
                        token = (string?)null,
                        refreshToken = (string?)null,
                        user = new
                        {
                            id = seeded.Id,
                            email = seeded.Email,
                            firstName = seeded.FirstName,
                            lastName = seeded.LastName,
                            displayName = seeded.DisplayName,
                            roles = new[] { "User" }
                        },
                        requiresMfa = true,
                        mfaToken = seeded.Id
                    }
                })
            });
        });

        // Stage 2: /api/mfa/validate → verify TOTP, return real JWT signed by the
        // test server fixture so backend-protected calls succeed afterward.
        await Page.RouteAsync("**/api/mfa/validate", async route =>
        {
            // Defer to a more specific recovery handler if one exists (none in this
            // file, but match MfaSteps' defensive pattern).
            if (route.Request.Url.Contains("validate-recovery"))
            {
                await route.FallbackAsync();
                return;
            }

            var body = route.Request.PostData ?? "{}";
            var requestData = JsonSerializer.Deserialize<JsonElement>(body);
            var submittedCode = requestData.TryGetProperty("code", out var codeProp)
                ? codeProp.GetString()
                : null;

            // Accept current and previous-window TOTP codes to be robust to clock skew.
            var current = TotpHelper.GenerateCode(seeded.TotpSecret);
            var previous = TotpHelper.GenerateCodeForTime(
                seeded.TotpSecret, DateTime.UtcNow.AddSeconds(-30));
            var isValid = submittedCode != null
                && (submittedCode == current || submittedCode == previous);

            if (!isValid)
            {
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = JsonSerializer.Serialize(new
                    {
                        success = false,
                        data = new { remainingAttempts = 4 },
                        error = "Invalid code. Please try again."
                    })
                });
                return;
            }

            var token = ServerFixture.GenerateJwtToken(
                seeded.Id, seeded.Email, new[] { "User" });

            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = JsonSerializer.Serialize(new
                {
                    success = true,
                    data = new
                    {
                        token,
                        refreshToken = token,
                        user = new
                        {
                            id = seeded.Id,
                            email = seeded.Email,
                            firstName = seeded.FirstName,
                            lastName = seeded.LastName,
                            displayName = seeded.DisplayName,
                            roles = new[] { "User" }
                        },
                        requiresMfa = false
                    }
                })
            });

            // Mirror MfaSteps' approach: ensure subsequent /app navigations carry
            // the auth token in localStorage so the app shell hydrates.
            var escapedToken = token.Replace("'", "\\'");
            var userJson = JsonSerializer.Serialize(new
            {
                id = seeded.Id,
                email = seeded.Email,
                firstName = seeded.FirstName,
                lastName = seeded.LastName,
                displayName = seeded.DisplayName,
                roles = new[] { "User" }
            }).Replace("'", "\\'");

            await Page.Context.AddInitScriptAsync($@"
                if (window.location.pathname.includes('/app') ||
                    window.location.pathname.includes('/dashboard')) {{
                    localStorage.setItem('auth_token', '{escapedToken}');
                    localStorage.setItem('refresh_token', '{escapedToken}');
                    localStorage.setItem('user_data', '{userJson}');
                }}
            ");
        });

        // Stage 3: /api/auth/me hydration after MFA - some shells refetch the user.
        // Return the seeded user so the header renders the right display name.
        await Page.RouteAsync("**/api/auth/me", async route =>
        {
            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = 200,
                ContentType = "application/json",
                Body = JsonSerializer.Serialize(new
                {
                    success = true,
                    data = new
                    {
                        id = seeded.Id,
                        email = seeded.Email,
                        firstName = seeded.FirstName,
                        lastName = seeded.LastName,
                        displayName = seeded.DisplayName,
                        roles = new[] { "User" }
                    }
                })
            });
        });
    }

    /// <summary>
    /// Scoped DTO for the seeded happy-path MFA user. Kept private to this feature
    /// to avoid clashing with TestUser in MfaSteps.cs.
    /// </summary>
    private sealed record MfaHappyPathUser(
        string Id,
        string Email,
        string Password,
        string TotpSecret,
        string DisplayName,
        string FirstName,
        string LastName);
}
