# SailNexus E2E Test Suite

End-to-end testing for the SailNexus sailboat marketplace platform using Reqnroll (BDD), Playwright, and xUnit.

## Overview

This E2E test suite validates critical user journeys through the SailNexus application by automating browser interactions. Tests are written in Gherkin syntax (feature files) with Reqnroll step definitions, executed via Playwright for browser automation.

### Purpose

- Validate complete user flows from frontend to backend
- Ensure authentication, navigation, and core features work correctly
- Catch regressions before deployment
- Provide living documentation of expected behavior

## Technology Stack

| Technology | Purpose |
|------------|---------|
| **Reqnroll** | BDD framework (SpecFlow successor for .NET 8+) |
| **Playwright** | Cross-browser automation |
| **xUnit** | Test runner |
| **Page Object Model** | Maintainable UI abstractions |

## Project Structure

```
Tests/E2E/
├── Configuration/
│   ├── appsettings.e2e.json       # Local development settings
│   ├── appsettings.e2e.ci.json    # CI/CD settings
│   └── E2EConfiguration.cs        # Configuration classes
├── Features/                       # Gherkin feature files
│   ├── Auth/
│   │   └── Login.feature
│   ├── User/
│   │   ├── Dashboard.feature
│   │   ├── SavedSearches.feature
│   │   ├── PriceAlerts.feature
│   │   └── Profile.feature
│   ├── Admin/
│   │   ├── ScraperManagement.feature
│   │   ├── UserManagement.feature
│   │   └── Monitoring.feature
│   └── Boats/
│       └── Favorites.feature
├── Fixtures/
│   ├── PlaywrightFixture.cs       # Browser lifecycle management
│   └── E2ETestServerFixture.cs    # Test server and data seeding
├── Helpers/
│   ├── AuthenticationHelper.cs    # Login/logout utilities
│   ├── WaitHelper.cs              # Waiting strategies
│   ├── ScreenshotHelper.cs        # Screenshot capture
│   └── ApiTestDataHelper.cs       # Test data via API
├── Hooks/
│   ├── FeatureHooks.cs            # Feature-level setup/teardown
│   └── ScenarioHooks.cs           # Scenario-level setup/teardown
├── PageObjects/
│   ├── Base/
│   │   └── BasePage.cs            # Common page functionality
│   ├── Pages/
│   │   ├── Auth/
│   │   │   ├── LoginPage.cs
│   │   │   └── RegisterPage.cs
│   │   └── App/
│   │       ├── BoatListingsPage.cs
│   │       ├── BoatDetailPage.cs
│   │       └── DashboardPage.cs
│   └── Components/
│       ├── BoatCardComponent.cs
│       ├── FilterPanelComponent.cs
│       ├── ComparisonBarComponent.cs
│       └── NotificationToastComponent.cs
└── Steps/
    ├── Common/
    │   ├── NavigationSteps.cs
    │   ├── AuthenticationSteps.cs
    │   └── AssertionSteps.cs
    ├── Auth/
    │   ├── LoginSteps.cs
    │   └── RegistrationSteps.cs
    └── Boats/
        ├── SearchSteps.cs
        └── ComparisonSteps.cs
```

## Prerequisites

Before running E2E tests, ensure you have:

1. **Node.js** (v18 or later) - Required for frontend
2. **.NET 9 SDK** - Required for test execution
3. **Docker** (optional) - For running dependent services
4. **Playwright browsers** - Installed via the command below

### Install Playwright Browsers

```powershell
# Install Playwright browsers (required once)
pwsh bin/Debug/net9.0/playwright.ps1 install

# Or if you're using a different output directory
dotnet build
pwsh bin/Debug/net9.0/playwright.ps1 install
```

## Setup Instructions

### 1. Build the Test Project

```powershell
# From repository root
dotnet build

# Or build only E2E tests
dotnet build Tests/E2E/
```

### 2. Start Required Services

E2E tests require the full application stack:

```powershell
# Terminal 1: Start backend
dotnet run

# Terminal 2: Start frontend (if not auto-started)
cd frontend && npm run dev

# Terminal 3: Start Python scraper service (optional for some tests)
cd scraper_service && python main.py
```

Alternatively, use Docker Compose:

```powershell
docker compose up -d
```

### 3. Configure Test Settings

Edit `Tests/E2E/Configuration/appsettings.e2e.json` if needed:

```json
{
  "E2E": {
    "BaseUrl": "http://localhost:5000",
    "FrontendUrl": "http://localhost:3456",
    "Headless": true,
    "Browser": "chromium"
  }
}
```

## Running Tests

### Run All E2E Tests

```powershell
dotnet test --filter "Category=E2E"
```

### Run Smoke Tests Only

```powershell
dotnet test --filter "Category=E2E&TestCategory=smoke"
```

### Run by Priority Level

```powershell
# P0 (Critical) tests
dotnet test --filter "Category=E2E&TestCategory=p0"

# P1 (High priority) tests
dotnet test --filter "Category=E2E&TestCategory=p1"

# P2 (Medium priority) tests
dotnet test --filter "Category=E2E&TestCategory=p2"
```

### Run Specific Feature

```powershell
# Run login tests
dotnet test --filter "FullyQualifiedName~Login"

# Run admin tests
dotnet test --filter "Category=E2E&TestCategory=admin"

# Run authenticated user tests
dotnet test --filter "Category=E2E&TestCategory=authenticated"
```

### Run Tests in Headed Mode (See Browser)

```powershell
# Set environment variable to see browser
$env:E2E_HEADLESS = "false"
dotnet test --filter "Category=E2E"

# Or run a specific test in headed mode
$env:E2E_HEADLESS = "false"
dotnet test --filter "FullyQualifiedName~Successful_login"
```

### Run Tests with Specific Browser

```powershell
# Firefox
$env:E2E_BROWSER = "firefox"
dotnet test --filter "Category=E2E"

# WebKit (Safari)
$env:E2E_BROWSER = "webkit"
dotnet test --filter "Category=E2E"
```

## Running in CI/CD

The E2E tests are configured for GitHub Actions. Key differences in CI:

- Uses `appsettings.e2e.ci.json` automatically (detected via `CI` environment variable)
- Video recording disabled to save storage
- Longer timeouts (60s vs 30s)
- Reduced seed data for faster execution

### CI Configuration

```yaml
# Example GitHub Actions step
- name: Run E2E Tests
  run: dotnet test --filter "Category=E2E&TestCategory=smoke"
  env:
    CI: true
    ASPNETCORE_ENVIRONMENT: Testing
```

### Artifacts

Test artifacts are saved to `TestResults/E2E/{timestamp}/`:
- `screenshots/` - Failure screenshots
- `videos/` - Test recordings (local only)
- `traces/` - Playwright traces for debugging

## Flaky-Test Quarantine Policy (T-0312)

Some E2E scenarios pass cleanly in isolation but exhibit stochastic
failures when run as part of the full suite. The root cause is
structural — the full suite serializes ~500 scenarios against a
single shared e2e backend container, and contention between the
recommendations engine, scraper hub, auth gate, and per-scenario DB
reset produces intermittent ≥30s stalls mid-suite. Fixing this means
sharding the suite or isolating the offending features, not patching
individual tests with longer timeouts.

Until that structural fix lands, known-stochastic scenarios are
**quarantined** rather than allowed to randomly red the required CI
job.

### How quarantine works

1. The scenario (or, if the whole feature is stochastic, the
   feature) is tagged `@flaky` in its `.feature` file.
2. Reqnroll's source generator emits `[Trait("Category", "flaky")]`
   for that scenario in the generated `.feature.cs`.
3. CI's required `e2e-tests` job runs with
   `--filter "Category=e2e&Category!=flaky"` — quarantined scenarios
   never block a merge.
4. A separate `e2e-flaky` job runs with
   `--filter "Category=e2e&Category=flaky"` and
   `continue-on-error: true`. It's not a dependency of
   `ci-complete`, so red runs there do not block deployment but the
   trx artifacts are still uploaded for inspection.

### Running quarantined tests locally

```bash
# Run only the quarantined-flaky scenarios:
dotnet test --filter "Category=e2e&Category=flaky"

# Run everything except the quarantined scenarios (matches required CI):
dotnet test --filter "Category=e2e&Category!=flaky"
```

### Adding a scenario to quarantine

Quarantine is a load-bearing signal — only add scenarios that have
demonstrably failed stochastically in the full suite while passing
in isolation. Per `feedback_no_test_bandaids_user_flow`, do **not**
quarantine to dodge a real product bug or to "make CI green". The
sequence is:

1. Reproduce the scenario manually with Playwright against a running
   stack. Confirm the user flow works for a real user.
2. Run the scenario's feature cluster in isolation (`dotnet test
   --filter "FullyQualifiedName~<ClassName>"`) several times.
   Confirm it's reliable in isolation.
3. Run the full suite. Confirm the scenario fails stochastically
   under load, not deterministically.
4. Only then add the `@flaky` tag to the scenario (or feature, if
   the cluster is uniformly affected) and reference T-0312 + the
   full-suite-pollution memory in the commit body.

### Removing a scenario from quarantine

When the structural fix lands (suite sharding / dedicated
recommendations runner / etc.) — or if you simply observe that a
quarantined scenario has run green in the non-blocking `e2e-flaky`
job for several consecutive runs — drop the `@flaky` tag and the
scenario automatically rejoins the required suite.

### Currently quarantined scenarios

Source of truth is the `.feature` files; this list is for orientation:

- **AI Recommendations** (`User/Recommendations.feature`) — full
  feature, recommendations engine contention.
- **Atlas pillar drill-in** (`Atlas/AtlasContent.feature`) — slow
  pillar-page hydration under load.
- **MFA recovery codes** (`Auth/MFA.feature`, all `@mfa-recovery`
  scenarios) — the "Recovery code becomes invalid after use"
  scenario triggers a reproducible between-scenario hang in
  Reqnroll/xunit teardown under accumulated load (see
  `project_e2e_full_suite_pollution`); the rest of the cluster
  contends similarly.
- **Scraper admin start/stop**
  (`Admin/ScraperManagement.feature`) — SignalR status fan-out
  vs DB reset contention.
- **Favorites limit notify** + **Remove favorite from detail
  page** (`Boats/Favorites.feature`,
  `Boats/BoatDetails.feature`) — toast-vs-state-update timing
  under load.

## Writing New Tests

### 1. Create a Feature File

Create a `.feature` file in the appropriate `Features/` subdirectory:

```gherkin
@boats @p1
Feature: Boat Search
  As a potential boat buyer
  I want to search for sailboats
  So that I can find boats matching my criteria

  Background:
    Given I am on the boat listings page

  @smoke @p0
  Scenario: Basic search by make
    When I search for "Beneteau"
    Then I should see boat listings
    And all visible boats should be made by "Beneteau"

  @authenticated @p1
  Scenario: Save a search
    Given I am logged in as a standard user
    When I search for "Catalina"
    And I click Save Search
    Then I should see a success notification
    And the search should appear in my saved searches
```

### 2. Create Step Definitions

Create step definition classes in `Steps/`:

```csharp
using Reqnroll;
using Microsoft.Playwright;

namespace SailNexus.Tests.E2E.Steps.Boats;

[Binding]
public class SearchSteps
{
    private readonly ScenarioContext _scenarioContext;
    private IPage Page => _scenarioContext.Get<IPage>("Page");

    public SearchSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    [When(@"I search for ""(.*)""")]
    public async Task WhenISearchFor(string searchTerm)
    {
        var searchInput = Page.Locator("[data-testid='search-input']");
        await searchInput.FillAsync(searchTerm);
        await searchInput.PressAsync("Enter");
        await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
    }

    [Then(@"I should see boat listings")]
    public async Task ThenIShouldSeeBoatListings()
    {
        var listings = Page.Locator("[data-testid='boat-card']");
        var count = await listings.CountAsync();
        Assert.True(count > 0, "Expected to see boat listings");
    }
}
```

### 3. Create Page Objects (if needed)

For complex pages, create a page object in `PageObjects/Pages/`:

```csharp
using Microsoft.Playwright;
using SailNexus.Tests.E2E.PageObjects.Base;

namespace SailNexus.Tests.E2E.PageObjects.Pages.App;

public class SearchPage : BasePage
{
    public override string Path => "/boats";

    public SearchPage(IPage page, string baseUrl) : base(page, baseUrl)
    {
    }

    private ILocator SearchInput => Page.Locator("[data-testid='search-input']");
    private ILocator SearchButton => Page.Locator("[data-testid='search-button']");
    private ILocator BoatCards => Page.Locator("[data-testid='boat-card']");

    public async Task SearchAsync(string term)
    {
        await SearchInput.FillAsync(term);
        await SearchButton.ClickAsync();
        await WaitForLoadingToCompleteAsync();
    }

    public async Task<int> GetResultCountAsync()
    {
        return await BoatCards.CountAsync();
    }
}
```

## Debugging Tests

### Run in Headed Mode

See the browser during test execution:

```powershell
$env:E2E_HEADLESS = "false"
dotnet test --filter "FullyQualifiedName~YourTestName"
```

### Add SlowMo

Slow down interactions to see what's happening:

```json
// In appsettings.e2e.json
{
  "E2E": {
    "SlowMo": 500
  }
}
```

### Use Playwright Traces

Traces are automatically captured. View them:

```powershell
# Find the trace file
ls TestResults/E2E/*/traces/

# Open trace in Playwright viewer
npx playwright show-trace TestResults/E2E/2024-01-15_10-30-00/traces/Login_Successful_login.zip
```

### Take Manual Screenshots

In step definitions:

```csharp
[When(@"something happens")]
public async Task WhenSomethingHappens()
{
    // Take a screenshot for debugging
    await Page.ScreenshotAsync(new PageScreenshotOptions
    {
        Path = "debug-screenshot.png",
        FullPage = true
    });
}
```

### View Console Logs

Console logs are captured automatically on failure. For manual debugging:

```csharp
Page.Console += (_, msg) => Console.WriteLine($"[Browser] {msg.Text}");
```

## Tag Strategy

| Tag | Purpose | When to Use |
|-----|---------|-------------|
| `@smoke` | Critical path tests | Must pass before any deployment |
| `@p0` | Highest priority | Core functionality, blockers |
| `@p1` | High priority | Important features |
| `@p2` | Medium priority | Nice-to-have coverage |
| `@auth` | Authentication tests | Login/logout flows |
| `@authenticated` | Requires login | Auto-logs in before scenario |
| `@admin` | Admin-only tests | Auto-logs in as admin |
| `@pro` | Pro user tests | Auto-logs in as pro user |
| `@boats` | Boat-related tests | Search, detail, compare |
| `@wip` | Work in progress | Skip in CI |

### Using Tags for Auto-Login

The hooks automatically handle authentication based on tags:

```gherkin
@authenticated
Scenario: View my saved boats
  # User is already logged in as standard user
  When I navigate to my saved boats
  Then I should see my saved boats list

@admin
Scenario: View admin dashboard
  # User is already logged in as admin
  When I navigate to admin dashboard
  Then I should see admin controls

@pro
Scenario: Access pro features
  # User is already logged in as pro user
  When I access market analysis
  Then I should see pro analytics
```

## Best Practices

### 1. Use data-testid Attributes

Add `data-testid` attributes to frontend components:

```svelte
<button data-testid="login-button">Sign In</button>
<input data-testid="email-input" type="email" />
```

### 2. Use Resilient Selectors

Page objects use multiple selector strategies:

```csharp
// Good - multiple fallbacks
private ILocator LoginButton => Page.Locator(
    "[data-testid='login-button'], " +
    "button[type='submit']:has-text('Sign in'), " +
    "button:has-text('Log in')"
);
```

### 3. Wait for State Changes

Always wait for loading states:

```csharp
await Page.WaitForLoadStateAsync(LoadState.NetworkIdle);
await WaitHelper.WaitForLoadingSpinnersAsync(Page);
await WaitHelper.WaitForSvelteUpdatesAsync(Page);
```

### 4. Keep Scenarios Independent

Each scenario should be self-contained:
- Don't rely on state from previous scenarios
- Use Background for common setup
- Clean up test data in AfterScenario hooks

### 5. Use Meaningful Gherkin

Write scenarios that non-technical stakeholders can understand:

```gherkin
# Good
Scenario: User can add boat to favorites
  Given I am viewing a boat listing
  When I click the heart icon
  Then the boat should be added to my favorites
  And I should see a confirmation message

# Avoid
Scenario: Test favorites
  When I click button with id xyz
  Then element abc should exist
```

## Troubleshooting

### "Browser not found" Error

Install Playwright browsers:

```powershell
pwsh bin/Debug/net9.0/playwright.ps1 install
```

### Tests Timeout Waiting for Elements

1. Check if the element selector is correct
2. Verify the application is running
3. Check if the page loaded successfully
4. Use headed mode to see what's happening:
   ```powershell
   $env:E2E_HEADLESS = "false"
   ```

### "Connection refused" Errors

Ensure services are running:
- Backend: `http://localhost:5000`
- Frontend: `http://localhost:3456`

### Screenshots Not Captured

Check that the `TestResults` directory is writable:

```powershell
$env:E2E_ARTIFACTS_PATH = "C:\path\to\artifacts"
```

### Tests Pass Locally but Fail in CI

1. Check CI-specific configuration in `appsettings.e2e.ci.json`
2. Ensure all services start before tests run
3. Increase timeouts for CI environment
4. Check for timing-dependent assertions

### Authentication Issues

1. Verify test users exist in seeded data
2. Check JWT token generation
3. Ensure localStorage is being set correctly

```csharp
// Debug authentication state
var isAuthenticated = await Page.EvaluateAsync<bool>(
    "() => localStorage.getItem('authToken') !== null"
);
Console.WriteLine($"Authenticated: {isAuthenticated}");
```

### Flaky Tests

For intermittent failures:

1. Add explicit waits instead of relying on implicit timing
2. Use `WaitHelper.RetryAsync()` for flaky conditions
3. Check for race conditions in async operations
4. Review test independence - ensure no shared state

## Additional Resources

- [Playwright .NET Documentation](https://playwright.dev/dotnet/docs/intro)
- [Reqnroll Documentation](https://docs.reqnroll.net/)
- [Gherkin Reference](https://cucumber.io/docs/gherkin/reference/)
- [Page Object Pattern](https://playwright.dev/dotnet/docs/pom)
