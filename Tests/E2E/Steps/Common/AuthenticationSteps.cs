using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Common;

/// <summary>
/// Common authentication step definitions
/// </summary>
[Binding]
public class AuthenticationSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public AuthenticationSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    [Given(@"I am logged in")]
    [Given(@"I am logged in as a standard user")]
    [Given(@"I am logged in as a user")]
    public async Task GivenIAmLoggedIn()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsStandardUserAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.StandardUserId, E2ETestServerFixture.StandardUserEmail);
    }

    [Given(@"I am logged in as an admin")]
    [Given(@"I am logged in as admin")]
    public async Task GivenIAmLoggedInAsAdmin()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsAdminAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.AdminUserId, E2ETestServerFixture.AdminUserEmail);
    }

    [Given(@"I am logged in as a pro user")]
    public async Task GivenIAmLoggedInAsProUser()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsProUserAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.ProUserId, E2ETestServerFixture.ProUserEmail);
    }

    [Given(@"I am not logged in")]
    [Given(@"I am logged out")]
    public async Task GivenIAmNotLoggedIn()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.ClearAuthenticationAsync(Page);
    }

    [When(@"I log out")]
    public async Task WhenILogOut()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LogoutAsync(Page);
    }

    [Given(@"I am logged in as ""(.*)""")]
    public async Task GivenIAmLoggedInAs(string email)
    {
        // Map known seeded emails to the canonical AspNetUserId the seeder
        // produces. Without this mapping, e.g. "e2e-user@test.com" would
        // resolve to a synthetic id ("e2e-e2e-user-at-test.com") that has no
        // seeded User row, so favorites/saved-searches/alerts queries return
        // empty even though the seeder populated them for the standard user.
        string userId = email switch
        {
            SailNexus.Services.Testing.E2ETestFixtureConstants.StandardUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.StandardUserId,
            SailNexus.Services.Testing.E2ETestFixtureConstants.AdminUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.AdminUserId,
            SailNexus.Services.Testing.E2ETestFixtureConstants.ProUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.ProUserId,
            SailNexus.Services.Testing.E2ETestFixtureConstants.BasicUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.BasicUserId,
            SailNexus.Services.Testing.E2ETestFixtureConstants.DisabledUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.DisabledUserId,
            SailNexus.Services.Testing.E2ETestFixtureConstants.UnverifiedUserEmail => SailNexus.Services.Testing.E2ETestFixtureConstants.UnverifiedUserId,
            _ => $"e2e-{email.Replace("@", "-at-")}"
        };
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginViaTokenAsync(Page, userId, email, new[] { "User" });
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, userId, email);
    }

    [Then(@"I should be logged in")]
    public async Task ThenIShouldBeLoggedIn()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        var isAuthenticated = await authHelper.IsAuthenticatedAsync(Page);
        Assert.True(isAuthenticated, "User should be authenticated");
    }

    [Then(@"I should be logged out")]
    [Then(@"I should not be logged in")]
    public async Task ThenIShouldBeLoggedOut()
    {
        // Sign-out finishes asynchronously (logout call, then client-side
        // navigation), so wait for it rather than sampling once.
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        var isAuthenticated = await authHelper.WaitForSignedOutAsync(Page);
        Assert.False(isAuthenticated, "User should not be authenticated");
    }

    [Then(@"I should be logged in as ""(.*)""")]
    public async Task ThenIShouldBeLoggedInAs(string email)
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        var currentEmail = await authHelper.GetCurrentUserEmailAsync(Page);
        Assert.Equal(email, currentEmail);
    }
}
