using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Settings → Configuration import / export page
/// (/admin/settings/import-export).
///
/// Backend: GET /api/configuration/sections, GET /api/configuration/export,
/// GET /api/configuration/export/download, POST /api/configuration/validate,
/// POST /api/configuration/import.
/// </summary>
[Binding]
public class ConfigImportExportSteps
{
    private readonly ScenarioContext _scenarioContext;

    public ConfigImportExportSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the configuration import \/ export heading")]
    public async Task ThenIShouldSeeHeading()
    {
        var heading = Page
            .GetByRole(AriaRole.Heading, new() { Name = "Configuration import / export" })
            .First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        await Page.Locator("[data-testid='config-import-export-page']").WaitForAsync(
            new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 15000 });
    }

    [Then(@"the configuration import \/ export page should expose the export download button")]
    public async Task ThenExportButtonExposed()
    {
        await Assertions.Expect(Page.Locator("[data-testid='export-download-button']"))
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
    }

    [Then(@"the configuration import \/ export page should list the ""(.*)"" section")]
    public async Task ThenSectionListed(string section)
    {
        // The section checkbox appears in BOTH the export grid and the import
        // grid — locating by either testid is sufficient. Use the export grid
        // since it's rendered first.
        var checkbox = Page.Locator($"[data-testid='export-section-{section}']");
        await Assertions.Expect(checkbox)
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the configuration import validate button should be disabled")]
    public async Task ThenValidateDisabled()
    {
        var btn = Page.Locator("[data-testid='import-validate-button']");
        await Assertions.Expect(btn)
            .ToBeDisabledAsync(new LocatorAssertionsToBeDisabledOptions { Timeout = 5000 });
    }

    [When(@"I paste invalid JSON into the configuration import textarea")]
    public async Task WhenIPasteInvalidJson()
    {
        var ta = Page.Locator("[data-testid='import-json-textarea']");
        await ta.FillAsync("{ this is not valid json");
    }

    [When(@"I click the configuration import validate button")]
    public async Task WhenIClickValidate()
    {
        await Page.Locator("[data-testid='import-validate-button']").ClickAsync(
            new LocatorClickOptions { Timeout = 5000 });
    }

    [Then(@"the configuration import parse error should be visible")]
    public async Task ThenParseErrorVisible()
    {
        await Assertions.Expect(Page.Locator("[data-testid='import-parse-error']"))
            .ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
    }
}
