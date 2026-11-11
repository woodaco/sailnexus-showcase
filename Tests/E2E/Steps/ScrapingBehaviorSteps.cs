using Microsoft.Playwright;
using Reqnroll;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Scraper config → Scraping behavior page
/// (/admin/scraper-config/behavior).
///
/// Backend: GET / PUT / POST reset against /api/ScrapingBehaviorConfiguration.
/// Numeric inputs are `data-testid="sb-input-{camelCaseKey}"`, errors are
/// `data-testid="sb-error-{camelCaseKey}"`.
/// </summary>
[Binding]
public class ScrapingBehaviorSteps
{
    private readonly ScenarioContext _scenarioContext;

    public ScrapingBehaviorSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the scraping behavior heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Scraping behavior" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='scraping-behavior-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
    }

    [Then(@"the scraping behavior save bar should report up to date")]
    public async Task ThenSaveBarUpToDate()
    {
        var bar = Page.Locator("[data-testid='scraping-behavior-savebar']");
        await bar.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        await Assertions.Expect(bar).Not.ToContainTextAsync("Unsaved changes",
            new LocatorAssertionsToContainTextOptions { Timeout = 5000 });
    }

    [Then(@"the scraping behavior save bar should report unsaved changes")]
    public async Task ThenSaveBarUnsaved()
    {
        var bar = Page.Locator("[data-testid='scraping-behavior-savebar']");
        await Assertions.Expect(bar).ToContainTextAsync("Unsaved changes",
            new LocatorAssertionsToContainTextOptions { Timeout = 5000 });
    }

    [Then(@"the scraping behavior save button should be enabled")]
    public async Task ThenSaveButtonEnabled()
    {
        var btn = Page.Locator("[data-testid='behavior-save-button']");
        await Assertions.Expect(btn).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 5000 });
    }

    [When(@"I change the scraping behavior field ""(.*)"" to ""(.*)""")]
    public async Task WhenIChangeField(string key, string value)
    {
        var input = Page.Locator($"[data-testid='sb-input-{key}']");
        await input.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        await input.FillAsync(value);
        await input.BlurAsync();
    }

    [When(@"I click the scraping behavior save button")]
    public async Task WhenIClickSave()
    {
        await Page.Locator("[data-testid='behavior-save-button']").ClickAsync(
            new LocatorClickOptions { Timeout = 5000 });
    }

    [Then(@"the scraping behavior field ""(.*)"" should show an inline error")]
    public async Task ThenInlineError(string key)
    {
        var err = Page.Locator($"[data-testid='sb-error-{key}']");
        await err.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }
}
