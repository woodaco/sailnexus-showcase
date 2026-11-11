using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Infrastructure → Containers page
/// (/admin/infra/containers). Backend: GET /api/admin/system/containers.
/// </summary>
[Binding]
public class ContainersSteps
{
    private readonly ScenarioContext _scenarioContext;

    public ContainersSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the containers heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Containers" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='containers-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 20000 });
    }

    [Then(@"the containers list should show at least one row")]
    public async Task ThenAtLeastOneRow()
    {
        // The E2E stack always has at least the backend + sqlserver + redis
        // containers running, so this should never be empty in the test
        // environment. Be tolerant of the row's name suffix by anchoring on
        // the testid prefix.
        var anyRow = Page.Locator("[data-testid^='container-row-']");
        var count = await anyRow.CountAsync();
        Assert.True(count > 0, $"Expected at least one container row but found {count}");
    }
}
