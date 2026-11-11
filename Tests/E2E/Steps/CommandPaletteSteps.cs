using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin Command Palette (Cmd-K page search).
///
/// The palette is mounted at the admin layout root, so these steps work from
/// any admin page; the feature file navigates to /admin in Background.
/// </summary>
[Binding]
public class CommandPaletteSteps
{
    private readonly ScenarioContext _scenarioContext;

    public CommandPaletteSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"the admin command palette should be hidden")]
    public async Task ThenPaletteHidden()
    {
        var palette = Page.Locator("[data-testid='admin-command-palette']");
        await Assertions.Expect(palette).ToHaveCountAsync(0,
            new LocatorAssertionsToHaveCountOptions { Timeout = 5000 });
    }

    [When(@"I press the keyboard shortcut to open the admin command palette")]
    public async Task WhenIPressShortcut()
    {
        // The shortcut is a window keydown listener attached in onMount; a
        // press that lands between DOMContentLoaded and hydration is dropped.
        // The palette renders a marker flipping to armed once it listens.
        await Page.Locator("[data-testid='admin-command-palette-hotkey'][data-armed='true']")
            .WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Attached,
                Timeout = 15000,
            });
        // Use Control+K — works on every platform and matches the bind in
        // AdminCommandPalette.handleGlobalKeydown.
        await Page.Keyboard.PressAsync("Control+K");
    }

    [Then(@"the admin command palette should be visible")]
    public async Task ThenPaletteVisible()
    {
        var palette = Page.Locator("[data-testid='admin-command-palette']");
        await palette.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
        // Input should be focused on open.
        var input = Page.Locator("[data-testid='admin-command-palette-input']");
        await Assertions.Expect(input).ToBeFocusedAsync(
            new LocatorAssertionsToBeFocusedOptions { Timeout = 2000 });
    }

    [When(@"I press ""(.*)"" on the admin command palette")]
    public async Task WhenIPressKey(string key)
    {
        // Send the key to the palette input; falls back to the document
        // listener if the input isn't focused yet.
        await Page.Keyboard.PressAsync(key);
    }

    [When(@"I type ""(.*)"" into the admin command palette")]
    public async Task WhenIType(string text)
    {
        var input = Page.Locator("[data-testid='admin-command-palette-input']");
        await input.FillAsync(text);
    }

    [Then(@"the admin command palette should surface a result for ""(.*)""")]
    public async Task ThenResultForHref(string href)
    {
        var palette = Page.Locator("[data-testid='admin-command-palette']");
        var hit = palette.GetByText(href, new() { Exact = true }).First;
        await hit.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }

    [Then(@"the URL should be ""(.*)""")]
    public async Task ThenUrlShouldBe(string path)
    {
        // Tolerate base URL differences; only compare path.
        for (var i = 0; i < 40; i++)
        {
            var url = new Uri(Page.Url);
            if (url.AbsolutePath == path) return;
            await Page.WaitForTimeoutAsync(250);
        }
        var finalUrl = new Uri(Page.Url);
        Assert.Equal(path, finalUrl.AbsolutePath);
    }
}
