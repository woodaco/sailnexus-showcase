using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Identity & access → Roles page (/admin/roles).
/// Backend: GET /api/admin/roles + GET /api/admin/roles/permissions-matrix.
/// </summary>
[Binding]
public class RolesSteps
{
    private readonly ScenarioContext _scenarioContext;

    public RolesSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the roles heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Roles & permissions" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='roles-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
    }

    [Then(@"the role card for ""(.*)"" should be visible")]
    public async Task ThenRoleCardVisible(string role)
    {
        var card = Page.Locator($"[data-testid='role-card-{role}']");
        await Assertions.Expect(card).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
    }

    [When(@"I filter the permissions matrix by ""(.*)""")]
    public async Task WhenIFilter(string text)
    {
        var input = Page.Locator("[data-testid='roles-filter-input']");
        await input.FillAsync(text);
        // The matrix derives synchronously from the bound state; give Svelte a tick.
        await Page.WaitForTimeoutAsync(100);
    }

    [Then(@"the permissions matrix should show fewer rows than the total")]
    public async Task ThenFewerRows()
    {
        var label = Page.Locator("[data-testid='roles-filter-count']");
        await label.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        var text = (await label.InnerTextAsync()).Trim();
        // Format: "<filtered> / <total>"
        var parts = text.Split('/', StringSplitOptions.TrimEntries);
        Assert.Equal(2, parts.Length);
        var filtered = int.Parse(parts[0]);
        var total = int.Parse(parts[1]);
        Assert.True(filtered < total, $"Expected filtered ({filtered}) < total ({total})");
        Assert.True(filtered > 0, "Filter should still surface at least one Admin-gated endpoint");
    }
}
