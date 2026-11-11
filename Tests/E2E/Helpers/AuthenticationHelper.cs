using Microsoft.Playwright;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;

namespace SailNexus.Tests.E2E.Helpers;

/// <summary>
/// Authentication for E2E browser tests.
///
/// Every browser-side login goes through the real <c>/login</c> form: navigate,
/// fill the email + password inputs, click submit, wait for the redirect off
/// <c>/login</c>. The frontend's <c>POST /api/auth/login</c> validates against
/// the seeded ASP.NET Identity hash and <c>authStore.finalizeLogin</c> writes
/// <c>auth_token</c> / <c>refresh_token</c> / <c>user_data</c> to localStorage.
///
/// No JWT minting, no <c>SetExtraHTTPHeadersAsync</c> Authorization injection,
/// no <c>AddInitScriptAsync</c> localStorage seeding. The browser behaves
/// exactly like a real user. Non-browser integration paths (raw HttpClient,
/// SignalR HubConnection in <c>SignalRTestHelper</c>) still mint JWTs via
/// <c>E2ETestServerFixture.GenerateJwtToken</c> — those aren't browser
/// interactions and don't have a UI to drive.
/// </summary>
public class AuthenticationHelper
{
    private readonly E2ETestServerFixture _serverFixture;
    private readonly string _frontendUrl;

    public AuthenticationHelper(E2ETestServerFixture serverFixture, string frontendUrl)
    {
        _serverFixture = serverFixture;
        _frontendUrl = frontendUrl;
    }

    /// <summary>
    /// Authenticates by driving the real <c>/login</c> form.
    ///
    /// The <paramref name="userId"/>, <paramref name="roles"/>,
    /// <paramref name="subscription"/>, and <paramref name="paymentMethod"/>
    /// parameters are advisory only and exist for backwards-compatible call
    /// sites — the real identity is whatever the seeded user matched by
    /// <paramref name="email"/> resolves to in the ASP.NET Identity DB.
    /// </summary>
    public Task LoginViaTokenAsync(
        IPage page,
        string userId,
        string email,
        string[] roles,
        SubscriptionData? subscription = null,
        PaymentMethodData? paymentMethod = null)
    {
        return LoginViaUIAsync(page, email, ResolvePassword(email));
    }

    /// <summary>
    /// Resolves a seeded user's password by email. Every seeded persona uses
    /// the same shared password — <see cref="E2ETestFixtureConstants.DefaultPassword"/>
    /// — so this is a single switch-point if that ever needs to vary.
    /// </summary>
    private static string ResolvePassword(string email)
        => E2ETestFixtureConstants.DefaultPassword;

    /// <summary>
    /// Authenticates as the standard test user via the real /login form.
    /// </summary>
    public Task LoginAsStandardUserAsync(IPage page)
        => LoginViaUIAsync(page, E2ETestFixtureConstants.StandardUserEmail, E2ETestFixtureConstants.DefaultPassword);

    /// <summary>
    /// Authenticates as the admin test user via the real /login form.
    /// </summary>
    public Task LoginAsAdminAsync(IPage page)
        => LoginViaUIAsync(page, E2ETestFixtureConstants.AdminUserEmail, E2ETestFixtureConstants.DefaultPassword);

    /// <summary>
    /// Authenticates as the pro test user via the real /login form.
    /// Pro subscription state surfaces via the <c>/api/subscription/status</c>
    /// route mocks installed by ScenarioHooks / SubscriptionSteps — the
    /// helper no longer needs to seed subscription localStorage.
    /// </summary>
    public Task LoginAsProUserAsync(IPage page)
        => LoginViaUIAsync(page, E2ETestFixtureConstants.ProUserEmail, E2ETestFixtureConstants.DefaultPassword);

    /// <summary>
    /// Authenticates as the basic-tier test user via the real /login form.
    /// (There is no separate "free" persona in the seed; Basic is the
    /// closest equivalent and the route-mocked subscription status defines
    /// the plan label the UI displays.)
    /// </summary>
    public Task LoginAsFreeUserAsync(IPage page)
        => LoginViaUIAsync(page, E2ETestFixtureConstants.BasicUserEmail, E2ETestFixtureConstants.DefaultPassword);

    /// <summary>
    /// Authenticates by driving the real /login UI: navigate, fill, submit,
    /// wait for the SvelteKit-driven redirect off /login.
    /// </summary>
    public async Task LoginViaUIAsync(IPage page, string email, string password)
    {
        // Idempotent: features tagged @admin / @authenticated trigger a
        // BeforeScenario hook that pre-logs the persona, then their Background
        // step ("Given I am logged in as an admin") would re-drive /login. The
        // second navigation races with the post-login SvelteKit redirect and
        // the submit button gets repeatedly detached → 90s timeout. Detect
        // existing auth via localStorage.auth_token and short-circuit — but
        // only when that session belongs to the SAME user. A scenario that
        // switches persona ("Given I am logged in as a basic user" after a
        // Background standard-user login) must get a fresh session, or the
        // page keeps the previous user's JWT and every subscription-gate
        // assertion runs as the wrong plan.
        var existingToken = await page.EvaluateAsync<string?>(
            "() => { try { return localStorage.getItem('auth_token'); } catch { return null; } }");
        if (!string.IsNullOrEmpty(existingToken) && !page.Url.Contains("/login"))
        {
            var existingEmail = await ReadStoredUserEmailAsync(page) ?? ReadEmailFromJwt(existingToken);
            if (string.Equals(existingEmail, email, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }
            // Drop the other user's session in place. Not ClearAuthenticationAsync:
            // that installs a context-wide init script which would keep wiping
            // auth_token on every later full navigation of THIS scenario, logging
            // the new persona out again the moment a step calls page.GotoAsync.
            await page.EvaluateAsync(@"() => {
                try {
                    localStorage.removeItem('auth_token');
                    localStorage.removeItem('refresh_token');
                    localStorage.removeItem('user_data');
                    sessionStorage.clear();
                } catch { }
            }");
        }

        await page.GotoAsync($"{_frontendUrl}/login", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });

        var emailInput = page.Locator("[data-testid='email-input'], input[type='email'], input[name='email']");
        var passwordInput = page.Locator("[data-testid='password-input'], input[type='password'], input[name='password']");
        var submitButton = page.Locator("[data-testid='login-button'], button[type='submit']:has-text('Sign in'), button[type='submit']:has-text('Log in')");

        await emailInput.FillAsync(email);
        await passwordInput.FillAsync(password);
        await submitButton.ClickAsync();

        // Wait for redirect away from the login page. SvelteKit navigates via
        // history.pushState/goto, which never fires the browser "Load" event,
        // so we poll the URL instead of using WaitForURLAsync.
        // 90s ceiling, not 30s: the e2e backend container handles every
        // scenario's /api/auth/login serially. Mid-suite under sustained load
        // (concurrent ResetTestData, recommendation engine, scraper hub
        // broadcasts) a single login round-trip can stall ~45s. Same env
        // tolerance pattern as the 8-fps floor on the journey-scrubber test.
        var deadline = DateTime.UtcNow.AddMilliseconds(90000);
        while (DateTime.UtcNow < deadline)
        {
            if (!page.Url.Contains("/login"))
            {
                // Brief settle delay so the post-login auth-bootstrapping that
                // SvelteKit's onMount fires has a moment to write its localStorage
                // before the test reads it.
                await Task.Delay(200);
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException($"Timeout waiting for navigation away from /login. Current URL: {page.Url}");
    }

    private static Task<string?> ReadStoredUserEmailAsync(IPage page)
        => page.EvaluateAsync<string?>(@"() => {
            try {
                const raw = localStorage.getItem('user_data');
                if (!raw) return null;
                const user = JSON.parse(raw);
                return typeof user?.email === 'string' ? user.email : null;
            } catch { return null; }
        }");

    /// <summary>
    /// The frontend writes <c>user_data</c> a beat after <c>auth_token</c>;
    /// when it is not there yet, the JWT's own email claim identifies the
    /// session. Returns null for anything that is not a readable JWT.
    /// </summary>
    private static string? ReadEmailFromJwt(string token)
    {
        try
        {
            var parts = token.Split('.');
            if (parts.Length < 2) return null;
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
            using var doc = System.Text.Json.JsonDocument.Parse(Convert.FromBase64String(payload));
            foreach (var claim in new[] { "email", "http://schemas.xmlsoap.org/ws/2005/05/identity/claims/emailaddress" })
            {
                if (doc.RootElement.TryGetProperty(claim, out var value) && value.ValueKind == System.Text.Json.JsonValueKind.String)
                    return value.GetString();
            }
            return null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Logs out the current user via the real UI logout button. Falls back to
    /// clearing localStorage + reload if no logout control is present.
    /// </summary>
    public async Task LogoutAsync(IPage page)
    {
        // The only sign-out control the SPA renders lives inside the
        // header user menu (UserMenu.svelte): the dropdown is not in the DOM
        // until its trigger is clicked, so probing for a bare logout button
        // never found anything and every "logout" silently took the
        // storage-wipe fallback — which is not a logout: no /api/auth/logout
        // call, no refresh-token revocation, no store teardown.
        var trigger = page.Locator("[data-testid='header-user-menu-button']");
        if (await trigger.CountAsync() > 0 && await trigger.First.IsVisibleAsync())
        {
            await trigger.First.ClickAsync();
            var logoutItem = page.Locator("[data-testid='user-dropdown'] [data-testid='menu-logout']");
            await logoutItem.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5_000
            });
            await logoutItem.ClickAsync();

            // authStore.logout() tears the session down in place; the route
            // guard then bounces protected pages to /login. Public pages stay
            // put, so "signed out" means the user menu is gone, not a URL.
            await page.Locator("[data-testid='user-menu']").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Detached,
                Timeout = 15_000
            });
            return;
        }

        await ClearAuthenticationAsync(page);
    }

    /// <summary>
    /// Clears auth state (cookies + the SPA's localStorage/sessionStorage
    /// session) and lands the page on the app root as a guest. Used as the
    /// fallback when there's no visible logout control (or in tests that
    /// want to start from a clean unauthenticated slate without going
    /// through the UI).
    ///
    /// Deliberately NOT a context-wide init script + reload: the init
    /// script kept wiping auth_token on every later navigation of the same
    /// scenario (logging out any persona a later step logged in), and
    /// reloading an authenticated admin page whose token was just removed
    /// raced the SPA's client-side redirect to /login — Playwright's reload
    /// then never resolved (the "I am a guest visitor" background hung for
    /// minutes). Storage is cleared in place and a fresh navigation boots
    /// the app as a guest.
    ///
    /// No <c>SetExtraHTTPHeadersAsync</c> call: we never injected an
    /// Authorization header at the context level, so there's none to
    /// clear.
    ///
    /// Cookies are left alone. The session is the bearer token in web
    /// storage; the only cookies the backend sets are the CSRF token, the
    /// session-tracking id and the MFA <c>trusted_device</c> token, and a
    /// real sign-out clears none of them. Wiping the jar here silently
    /// revoked device trust between "remember this device" and the next
    /// login, which is exactly what the MFA scenarios assert on.
    /// </summary>
    public async Task ClearAuthenticationAsync(IPage page)
    {
        const string clearScript = @"() => {
            try {
                localStorage.removeItem('auth_token');
                localStorage.removeItem('refresh_token');
                localStorage.removeItem('user_data');
                sessionStorage.clear();
            } catch { }
        }";

        // Web storage is per-origin: only reachable once the page is on the
        // app. A page still at about:blank has nothing to clear yet.
        var onApp = !string.IsNullOrEmpty(page.Url)
            && page.Url.StartsWith(_frontendUrl, StringComparison.OrdinalIgnoreCase);
        if (onApp)
        {
            await page.EvaluateAsync(clearScript);
        }

        await page.GotoAsync($"{_frontendUrl}/", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30_000
        });

        // Belt and braces for the about:blank case, and in case the app
        // re-persisted anything while booting.
        await page.EvaluateAsync(clearScript);
    }

    /// <summary>
    /// Checks if the user is currently authenticated by inspecting UI
    /// indicators of a logged-in state. Avoids EvaluateAsync to stay
    /// inside the strict CSP applied to the SPA shell.
    /// </summary>
    public async Task<bool> IsAuthenticatedAsync(IPage page)
    {
        var authIndicators = new[]
        {
            "[data-testid='logout-button']",
            "[data-testid='user-menu']",
            "[data-testid='user-avatar']",
            "button:has-text('Log out')",
            "button:has-text('Sign out')",
            "[aria-label='User menu']"
        };

        foreach (var selector in authIndicators)
        {
            var element = page.Locator(selector);
            try
            {
                if (await element.CountAsync() > 0 && await element.First.IsVisibleAsync())
                {
                    return true;
                }
            }
            catch
            {
                // Element may not exist or be detached
            }
        }

        var url = page.Url;
        if ((url.Contains("/app/") || url.EndsWith("/app")) && !url.Contains("/login"))
        {
            return !url.Contains("/login") && !url.Contains("/register");
        }

        return false;
    }

    /// <summary>
    /// Polls <see cref="IsAuthenticatedAsync"/> until the page no longer
    /// shows a signed-in state, or <paramref name="timeoutMs"/> elapses.
    /// Returns the final state (true = still authenticated).
    ///
    /// Sign-out is asynchronous in the SPA: account deletion, for example,
    /// raises its "Account Deleted" toast first and only then awaits
    /// authStore.logout() and goto('/'). A single snapshot taken right
    /// after the toast raced that chain and failed CI run 36521844420
    /// (shard-2, "Delete account") on a runner at load ~26/16 cores.
    /// Polling uses a local Task.Delay, not a Playwright wait, so a wedged
    /// content process cannot stall it.
    /// </summary>
    public async Task<bool> WaitForSignedOutAsync(IPage page, int timeoutMs = 10_000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (true)
        {
            if (!await IsAuthenticatedAsync(page))
            {
                return false;
            }
            if (DateTime.UtcNow >= deadline)
            {
                return true;
            }
            await Task.Delay(200);
        }
    }

    /// <summary>
    /// Returns the current user's email from visible profile UI elements
    /// if any are present; null otherwise.
    /// </summary>
    public async Task<string?> GetCurrentUserEmailAsync(IPage page)
    {
        var emailSelectors = new[]
        {
            "[data-testid='user-email']",
            "[data-testid='user-menu'] [data-testid='user-email']",
            "[data-testid='profile-email']"
        };

        foreach (var selector in emailSelectors)
        {
            var element = page.Locator(selector);
            try
            {
                if (await element.CountAsync() > 0)
                {
                    var text = await element.First.TextContentAsync();
                    if (!string.IsNullOrWhiteSpace(text) && text.Contains('@'))
                    {
                        return text.Trim();
                    }
                }
            }
            catch
            {
                // Element may not exist or be detached
            }
        }

        try
        {
            var profileEmail = page.Locator("[data-testid='profile-email'], [data-testid='user-email']");
            if (await profileEmail.CountAsync() > 0)
            {
                var text = await profileEmail.First.TextContentAsync();
                if (!string.IsNullOrWhiteSpace(text) && text.Contains('@'))
                {
                    return text.Trim();
                }
            }
        }
        catch
        {
            // Profile page may not be loaded
        }

        return null;
    }

    /// <summary>
    /// Switches user by clearing auth state and re-driving the /login form
    /// with the new persona's email.
    /// </summary>
    public async Task SwitchUserAsync(IPage page, string userId, string email, string[] roles)
    {
        await ClearAuthenticationAsync(page);
        await LoginViaUIAsync(page, email, ResolvePassword(email));
    }

    /// <summary>
    /// Creates a browser context and authenticates a fresh page in it via the
    /// real /login form. Returns the authed context.
    /// </summary>
    public async Task<IBrowserContext> CreateAuthenticatedContextAsync(
        IBrowser browser,
        string userId,
        string email,
        string[] roles,
        SubscriptionData? subscription = null,
        PaymentMethodData? paymentMethod = null)
    {
        var context = await browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = _frontendUrl
        });

        var page = await context.NewPageAsync();
        await LoginViaUIAsync(page, email, ResolvePassword(email));
        return context;
    }

    /// <summary>
    /// Authenticates as a free-tier user via the real /login form.
    /// </summary>
    public async Task<bool> TryLoginAsync(IPage page, string email, string password)
    {
        try
        {
            await LoginViaUIAsync(page, email, password);
            return await IsAuthenticatedAsync(page);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Logs in with a specific password (for password-change verification).
    /// </summary>
    public async Task LoginWithPasswordAsync(IPage page, string password)
    {
        await LoginViaUIAsync(page, E2ETestFixtureConstants.StandardUserEmail, password);
    }

    #region Static Helper Methods for Step Definitions

    /// <summary>
    /// Static UI-login as the standard test user, for step definitions that
    /// don't have access to a fixture instance.
    /// </summary>
    public static async Task LoginAsTestUserAsync(IPage page, string frontendUrl)
    {
        await DriveLoginUiAsync(page, frontendUrl,
            E2ETestFixtureConstants.StandardUserEmail,
            E2ETestFixtureConstants.DefaultPassword);
    }

    /// <summary>
    /// Static UI-login as the persona that matches the requested subscriber
    /// plan. Plan name is informational — the active subscription state
    /// surfaces via the <c>/api/subscription/status</c> route mocks installed
    /// by SubscriptionSteps; the underlying identity just needs the right
    /// role set, which the seeded personas provide.
    /// </summary>
    public static async Task LoginAsSubscriberAsync(IPage page, string frontendUrl, string planName)
    {
        var email = planName.ToLowerInvariant() switch
        {
            "free" => E2ETestFixtureConstants.BasicUserEmail,
            "pro" => E2ETestFixtureConstants.ProUserEmail,
            "enterprise" => E2ETestFixtureConstants.ProUserEmail,
            _ => E2ETestFixtureConstants.StandardUserEmail,
        };
        await DriveLoginUiAsync(page, frontendUrl, email, E2ETestFixtureConstants.DefaultPassword);
    }

    /// <summary>
    /// Shared UI-login implementation for the static helpers. Mirrors the
    /// instance method <see cref="LoginViaUIAsync"/>; kept separate so the
    /// static helpers don't need an <see cref="AuthenticationHelper"/>
    /// instance.
    /// </summary>
    private static async Task DriveLoginUiAsync(IPage page, string frontendUrl, string email, string password)
    {
        await page.GotoAsync($"{frontendUrl}/login", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });

        var emailInput = page.Locator("[data-testid='email-input'], input[type='email'], input[name='email']");
        var passwordInput = page.Locator("[data-testid='password-input'], input[type='password'], input[name='password']");
        var submitButton = page.Locator("[data-testid='login-button'], button[type='submit']:has-text('Sign in'), button[type='submit']:has-text('Log in')");

        await emailInput.FillAsync(email);
        await passwordInput.FillAsync(password);
        await submitButton.ClickAsync();

        // 90s mid-suite tolerance — see LoginViaUIAsync above.
        var deadline = DateTime.UtcNow.AddMilliseconds(90000);
        while (DateTime.UtcNow < deadline)
        {
            if (!page.Url.Contains("/login"))
            {
                await Task.Delay(200);
                return;
            }
            await Task.Delay(100);
        }
        throw new TimeoutException($"Timeout waiting for navigation away from /login. Current URL: {page.Url}");
    }

    #endregion
}

/// <summary>
/// Subscription data — kept as a public record for backwards compatibility
/// with optional parameters on <see cref="AuthenticationHelper.LoginViaTokenAsync"/>
/// and <see cref="AuthenticationHelper.CreateAuthenticatedContextAsync"/>.
/// The helper no longer reads these fields (subscription state surfaces via
/// the route-level mocks installed by SubscriptionSteps); the type exists
/// only so existing call sites continue to compile.
/// </summary>
public record SubscriptionData(string Plan, string Status, DateTime NextBillingDate);

/// <summary>
/// Payment method data — same backwards-compat reasoning as
/// <see cref="SubscriptionData"/>. Not consumed by the helper.
/// </summary>
public record PaymentMethodData(string Brand, string Last4, int ExpiryMonth, int ExpiryYear)
{
    /// <summary>Default test payment method (Visa ending 4242)</summary>
    public static readonly PaymentMethodData Default = new("visa", "4242", 12, 2028);
}
