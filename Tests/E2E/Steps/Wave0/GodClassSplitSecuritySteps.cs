using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Wave0;

/// <summary>
/// Bindings for Features/Wave-0/T-0688-god-class-split-security.feature.
/// The scenario drives the REAL login form so the request goes through
/// AuthController → ISecurityGeographyService (the narrow service split
/// out of SecurityMonitoringService). A DI wiring regression surfaces as
/// a 500 on /api/auth/login, which the UI shows as a login error and the
/// "redirected to the dashboard" step catches.
/// </summary>
[Binding]
public sealed class GodClassSplitSecuritySteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public GodClassSplitSecuritySteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    [Given(@"there is a verified user with email ""(.*)"" and password ""(.*)""")]
    public void GivenThereIsAVerifiedUser(string email, string password)
    {
        // The E2E identity seeder creates the fixture users with
        // EmailConfirmed = true and one shared password. The feature must
        // name one of them — anything else would be a spec drift, not a
        // product failure, so fail loudly here rather than at the login form.
        var seeded = new[]
        {
            E2ETestFixtureConstants.StandardUserEmail,
            E2ETestFixtureConstants.AdminUserEmail,
            E2ETestFixtureConstants.ProUserEmail,
            E2ETestFixtureConstants.BasicUserEmail,
        };
        Assert.Contains(email, seeded);
        Assert.Equal(E2ETestFixtureConstants.DefaultPassword, password);
    }

    [When(@"I log in with email ""(.*)"" and password ""(.*)""")]
    public async Task WhenILogInWithEmailAndPassword(string email, string password)
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.ClearAuthenticationAsync(Page);
        await authHelper.LoginViaUIAsync(Page, email, password);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, null, email);
    }

    [Then(@"I should see the authenticated header")]
    public async Task ThenIShouldSeeTheAuthenticatedHeader()
    {
        // The app shell renders the user avatar only for an authenticated
        // session (the public header has a "Sign in" link instead).
        var avatar = Page.Locator("[data-testid='user-avatar']").First;
        await avatar.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15_000,
        });
        Assert.True(await avatar.IsVisibleAsync(), "authenticated header (user avatar) not visible after login");
    }
}
