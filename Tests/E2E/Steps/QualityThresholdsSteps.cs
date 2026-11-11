using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Scraper config → Quality thresholds page
/// (/admin/scraper-config/quality).
///
/// Backend: GET / PUT / POST reset against /api/QualityThresholdsConfiguration.
/// The page wraps every numeric input with `data-testid="qt-input-{key}"` and
/// surfaces inline validation errors as `data-testid="qt-error-{key}"`.
/// </summary>
[Binding]
public class QualityThresholdsSteps
{
    private readonly ScenarioContext _scenarioContext;

    public QualityThresholdsSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the quality thresholds heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Quality thresholds" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        // Wait for the page body to render (i.e. the initial GET completed).
        await Page.Locator("[data-testid='quality-thresholds-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
    }

    [Then(@"the quality thresholds save bar should report up to date")]
    public async Task ThenSaveBarUpToDate()
    {
        var bar = Page.Locator("[data-testid='quality-thresholds-savebar']");
        await bar.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        // Either "Up to date" (no UpdatedAt yet) or "Last saved …" — both
        // indicate a clean form. The "Unsaved changes" string must NOT appear.
        await Assertions.Expect(bar).Not.ToContainTextAsync("Unsaved changes",
            new LocatorAssertionsToContainTextOptions { Timeout = 5000 });
    }

    [Then(@"the quality thresholds save bar should report unsaved changes")]
    public async Task ThenSaveBarUnsaved()
    {
        var bar = Page.Locator("[data-testid='quality-thresholds-savebar']");
        await Assertions.Expect(bar).ToContainTextAsync("Unsaved changes",
            new LocatorAssertionsToContainTextOptions { Timeout = 5000 });
    }

    [Then(@"the quality thresholds save button should be enabled")]
    public async Task ThenSaveButtonEnabled()
    {
        var btn = Page.Locator("[data-testid='quality-save-button']");
        await Assertions.Expect(btn).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });
    }

    [When(@"I change the quality threshold ""(.*)"" to ""(.*)""")]
    public async Task WhenIChangeThreshold(string key, string value)
    {
        var input = Page.Locator($"[data-testid='qt-input-{key}']");
        await input.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        await input.FillAsync(value);
        // Trigger oninput → blur to ensure Svelte runes flush before the
        // next step reads the dirty state.
        await input.BlurAsync();
    }

    [When(@"I click the quality thresholds save button")]
    public async Task WhenIClickSave()
    {
        await Page.Locator("[data-testid='quality-save-button']").ClickAsync(
            new LocatorClickOptions { Timeout = 5000 });
    }

    [Then(@"the quality threshold field ""(.*)"" should show an inline error")]
    public async Task ThenInlineError(string key)
    {
        var err = Page.Locator($"[data-testid='qt-error-{key}']");
        await err.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }
}
