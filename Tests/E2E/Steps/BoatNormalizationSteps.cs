using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Boat Normalization page (/admin/boat-normalization).
///
/// Verifies the page renders preview tiles and the apply flow requires the
/// "NORMALIZE" verify-text confirmation before the destructive button enables.
/// </summary>
[Binding]
public class BoatNormalizationSteps
{
    private readonly ScenarioContext _scenarioContext;

    public BoatNormalizationSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the boat normalization heading")]
    public async Task ThenIShouldSeeTheHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Boat normalization" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
    }

    [Then(@"I should see the boat normalization preview tiles")]
    public async Task ThenIShouldSeePreviewTiles()
    {
        await Page.Locator("[data-testid='listings-updated']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='boats-updated']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }

    [Given(@"the boat normalization preview reports pending changes")]
    public async Task GivenPendingChanges()
    {
        // Wait until preview is loaded.
        await Page.Locator("[data-testid='listings-updated']").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });

        // The apply button only appears when totalPending > 0. If the test
        // fixture has no rows needing normalization, mark the scenario
        // inconclusive rather than failing — the UI is behaving correctly.
        var applyButton = Page.Locator("[data-testid='apply-button']");
        var visible = false;
        for (var i = 0; i < 6 && !visible; i++)
        {
            if (await applyButton.IsVisibleAsync()) { visible = true; break; }
            await Page.WaitForTimeoutAsync(250);
        }
        Assert.True(visible,
            "Test data has no rows pending normalization — apply button correctly hidden, " +
            "but this scenario requires pending data. Seed boats with non-canonical Make/Model.");
    }

    [When(@"I click the boat normalization apply button")]
    public async Task WhenIClickApply()
    {
        await Page.Locator("[data-testid='apply-button']").ClickAsync(new LocatorClickOptions
        {
            Timeout = 10000,
        });
    }

    [Then(@"the boat normalization confirm dialog should be visible")]
    public async Task ThenConfirmDialogVisible()
    {
        await Page.Locator("[data-testid='normalize-confirm-dialog']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
    }

    [Then(@"the boat normalization confirm button should be disabled")]
    public async Task ThenConfirmButtonDisabled()
    {
        var btn = Page.Locator("[data-testid='normalize-confirm-button']");
        await Assertions.Expect(btn).ToBeDisabledAsync(
            new LocatorAssertionsToBeDisabledOptions { Timeout = 5000 });
    }

    [Then(@"the boat normalization confirm button should be enabled")]
    public async Task ThenConfirmButtonEnabled()
    {
        var btn = Page.Locator("[data-testid='normalize-confirm-button']");
        await Assertions.Expect(btn).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });
    }

    [When(@"I type ""(.*)"" into the boat normalization verify input")]
    public async Task WhenITypeIntoVerify(string value)
    {
        var input = Page.Locator("[data-testid='normalize-verify-input']");
        await input.FillAsync(value);
    }

    [When(@"I clear and type ""(.*)"" into the boat normalization verify input")]
    public async Task WhenIClearAndType(string value)
    {
        var input = Page.Locator("[data-testid='normalize-verify-input']");
        await input.FillAsync("");
        await input.FillAsync(value);
    }
}
