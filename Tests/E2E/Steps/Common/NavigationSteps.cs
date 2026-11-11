using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using SailNexus.Tests.E2E.PageObjects.Pages.Auth;
using SailNexus.Tests.E2E.PageObjects.Pages.Subscription;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Common;

/// <summary>
/// Common navigation step definitions used across multiple features
/// </summary>
[Binding]
public class NavigationSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public NavigationSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    [Given(@"I am on the login page")]
    public async Task GivenIAmOnTheLoginPage()
    {
        var loginPage = new LoginPage(Page, FrontendUrl);
        await loginPage.NavigateAsync();
        _scenarioContext.Set(loginPage, "CurrentPage");
    }

    [Given(@"I am on the registration page")]
    public async Task GivenIAmOnTheRegistrationPage()
    {
        var registerPage = new RegisterPage(Page, FrontendUrl);
        await registerPage.NavigateAsync();
        _scenarioContext.Set(registerPage, "CurrentPage");
    }

    [Given(@"I am on the boat listings page")]
    [When(@"I navigate to the boat listings page")]
    public async Task GivenIAmOnTheBoatListingsPage()
    {
        var boatListingsPage = new BoatListingsPage(Page, FrontendUrl);
        await boatListingsPage.NavigateAsync();
        _scenarioContext.Set(boatListingsPage, "CurrentPage");
    }

    [Given(@"I am on the dashboard")]
    [When(@"I navigate to the dashboard")]
    [When(@"I am on the dashboard")]
    public async Task GivenIAmOnTheDashboard()
    {
        var dashboardPage = new DashboardPage(Page, FrontendUrl);
        await dashboardPage.NavigateAsync();
        _scenarioContext.Set(dashboardPage, "CurrentPage");
    }

    [Given(@"I am on the comparison page")]
    [When(@"I navigate to the comparison page")]
    public async Task GivenIAmOnTheComparisonPage()
    {
        var comparisonPage = new ComparisonPage(Page, FrontendUrl);
        await comparisonPage.NavigateAsync();
        _scenarioContext.Set(comparisonPage, "CurrentPage");
    }

    [When(@"I navigate to the profile page")]
    public async Task WhenINavigateToTheProfilePage()
    {
        var profilePage = new ProfilePage(Page, FrontendUrl);
        await profilePage.NavigateAsync();
        _scenarioContext.Set(profilePage, "CurrentPage");
    }

    // Price alerts page navigation removed — the legacy /app/alerts page
    // was torn down with the PriceAlert table and will be rebuilt as part of
    // the new AlertSubscriptions UI in the frontend phase of the rebuild.

    [When(@"I navigate to the pricing page")]
    public async Task WhenINavigateToThePricingPage()
    {
        var pricingPage = new PricingPage(Page, FrontendUrl);
        await pricingPage.NavigateAsync();
        _scenarioContext.Set(pricingPage, "CurrentPage");
    }

    [Given(@"I am on the forgot password page")]
    public async Task GivenIAmOnTheForgotPasswordPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/forgot-password", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the reset password page")]
    [Given(@"I am on the reset password page with token ""(.*)""")]
    public async Task GivenIAmOnTheResetPasswordPage(string token = "valid-test-token")
    {
        // Mirror the link the reset e-mail carries: the SPA needs the
        // e-mail alongside the token and otherwise shows the invalid-link state.
        await new ResetPasswordPage(Page, FrontendUrl).NavigateWithTokenAsync(token);
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the deals page")]
    [When(@"I navigate to the deals page")]
    public async Task GivenIAmOnTheDealsPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/deals", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the notifications page")]
    [When(@"I navigate to the notifications page")]
    public async Task GivenIAmOnTheNotificationsPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/notifications", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the recommendations page")]
    [When(@"I navigate to the recommendations page")]
    public async Task GivenIAmOnTheRecommendationsPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/recommendations", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the submit listing page")]
    [When(@"I navigate to the submit listing page")]
    public async Task GivenIAmOnTheSubmitListingPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/submit-listing", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the market analysis page")]
    [When(@"I navigate to the market analysis page")]
    public async Task GivenIAmOnTheMarketAnalysisPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/market-analysis", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the analytics page")]
    [When(@"I navigate to the analytics page")]
    public async Task GivenIAmOnTheAnalyticsPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/analytics", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the billing page")]
    [When(@"I navigate to the billing page")]
    public async Task GivenIAmOnTheBillingPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/billing", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Given(@"I am on the settings page")]
    [When(@"I navigate to the settings page")]
    public async Task GivenIAmOnTheSettingsPage()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/settings", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        // Wait for the settings page container to be visible in the DOM.
        // WaitForLoadingSpinnersAsync only checks for spinner absence, which
        // passes immediately if no spinners were rendered yet (e.g., when Svelte
        // hasn't mounted the component). Explicitly waiting for the settings-page
        // container ensures the page has mounted and rendered its initial content
        // before subsequent steps try to interact with nav buttons or sections.
        await Page.Locator("[data-testid='settings-page']").WaitForAsync(
            new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 30000
            });

        // Wait for the settings nav container and at least one nav button to
        // be visible, confirming Svelte has hydrated the sidebar navigation.
        // Without this, the next step may try to click a nav button that hasn't
        // been rendered yet, even though the page container div is visible.
        await Page.Locator("[data-testid='settings-nav']").WaitForAsync(
            new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        await Page.Locator("[data-testid='settings-nav'] button").First.WaitForAsync(
            new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000
            });

        // Allow Svelte reactivity to settle. The settings page has multiple
        // $effect blocks that fire on mount (subscription loading, preference
        // loading, URL section sync). A brief pause prevents race conditions
        // where the next step interacts with elements that are about to be
        // re-rendered by an in-flight $effect.
        await WaitHelper.WaitForSvelteAsync(Page);
    }

    [When(@"I navigate to ""(.*)""")]
    public async Task WhenINavigateTo(string path)
    {
        // Map legacy paths to actual frontend paths
        var actualPath = path switch
        {
            "/compare" => "/app/comparison",
            _ => path
        };

        await Page.GotoAsync($"{FrontendUrl}{actualPath}", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I go back")]
    public async Task WhenIGoBack()
    {
        await Page.GoBackAsync();
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I refresh the page")]
    public async Task WhenIRefreshThePage()
    {
        await WaitHelper.ReloadPageAsync(Page, "NavigationSteps: I refresh the page");
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [Then(@"I should be on the ""(.*)"" page")]
    public async Task ThenIShouldBeOnThePage(string expectedPage)
    {
        var expectedPath = expectedPage.ToLowerInvariant() switch
        {
            "login" => "/login",
            "register" or "registration" => "/register",
            "dashboard" => "/app/dashboard",
            "boats" or "listings" or "boat listings" or "browse boats" => "/app/boat",
            "favorites" => "/app/favorites",
            "comparison" or "compare" => "/app/comparison",
            "profile" => "/app/profile",
            "settings" => "/app/settings",
            "alerts" or "price alerts" => "/app/alerts",
            "price-alerts" => "/app/dashboard",  // Dashboard alerts tab (no separate page navigation)
            "saved searches" or "saved-searches" => "/app/dashboard",  // Dashboard searches tab
            "billing" or "subscription" => "/app/billing",
            "pricing" => "/pricing",
            "checkout" => "/checkout",
            "admin" => "/admin",
            "admin users" => "/admin/users",
            "admin scrapers" => "/admin/scrapers",
            "admin monitoring" or "admin system" => "/admin/system",
            "admin analytics" => "/admin/analytics",
            "globe" or "globe explorer" => "/app/globe",
            "analytics" => "/app/analytics",
            "deals" or "deal finder" => "/app/deals",
            "notifications" or "notifications center" => "/app/notifications",
            "recommendations" or "ai recommendations" => "/app/recommendations",
            "submit listing" or "submit-listing" => "/app/submit-listing",
            "market analysis" or "market-analysis" => "/app/market-analysis",
            "forgot password" or "forgot-password" => "/forgot-password",
            "reset password" or "reset-password" => "/reset-password",
            _ => $"/{expectedPage.ToLowerInvariant().Replace(" ", "-")}"
        };

        await WaitHelper.WaitForNavigationAsync(Page, expectedPath);
    }

    [Then(@"I should be redirected to the dashboard")]
    public async Task ThenIShouldBeRedirectedToTheDashboard()
    {
        // Frontend redirects: login → /app → /app/dashboard
        await WaitHelper.WaitForNavigationAsync(Page, "/app");
    }

    [Then(@"I should be redirected to the login page")]
    public async Task ThenIShouldBeRedirectedToTheLoginPage()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/login");
    }

    [Then(@"the URL should contain ""(.*)""")]
    public async Task ThenTheUrlShouldContain(string expected)
    {
        // Use polling instead of WaitForURLAsync for SvelteKit client-side navigation.
        await WaitHelper.WaitForNavigationAsync(Page, expected);
    }

    [Then(@"the URL query parameter ""(.*)"" should be ""(.*)""")]
    public async Task ThenTheUrlQueryParameterShouldBe(string param, string value)
    {
        // Poll for the query parameter to match, since SvelteKit client-side navigation
        // updates the URL asynchronously via history.pushState()/replaceState().
        var deadline = DateTime.UtcNow.AddMilliseconds(5000);
        string? actualValue = null;
        while (DateTime.UtcNow < deadline)
        {
            var uri = new Uri(Page.Url);
            var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
            actualValue = query[param];
            if (actualValue == value)
            {
                return;
            }
            await Task.Delay(100);
        }

        Assert.Equal(value, actualValue);
    }
}
