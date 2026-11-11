using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Operations → Incidents page (/admin/incidents).
/// Backend: GET /api/admin/incidents.
/// </summary>
[Binding]
public class IncidentsSteps
{
    private readonly ScenarioContext _scenarioContext;

    public IncidentsSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the incidents heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Incidents" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='incidents-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
    }

    [Then(@"the incidents severity tiles should be visible")]
    public async Task ThenTilesVisible()
    {
        foreach (var sev in new[] { "critical", "warning", "info" })
        {
            await Assertions.Expect(Page.Locator($"[data-testid='severity-tile-{sev}']"))
                .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
        }
    }

    [When(@"I click the critical severity tile")]
    public async Task WhenIClickCritical()
    {
        await Page.Locator("[data-testid='severity-tile-critical']").ClickAsync(
            new LocatorClickOptions { Timeout = 5000 });
    }

    [Then(@"the critical severity tile should be filter-active")]
    public async Task ThenCriticalActive()
    {
        var tile = Page.Locator("[data-testid='severity-tile-critical']");
        // Toggle adds bg-rose-500/15 to the active state; assert against the
        // class list rather than the bg-* utility directly so a Tailwind
        // rename doesn't silently fail the test.
        var className = await tile.GetAttributeAsync("class");
        Assert.NotNull(className);
        Assert.Contains("border-rose-400/60", className);
    }
}
