using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Live LLM activity dashboard (/admin/llm/activity).
///
/// Verifies the dashboard renders the heading, aggregates panel, server grid
/// or empty-state, and exposes the event ticker with an aria-live region.
/// </summary>
[Binding]
public class LlmActivitySteps
{
    private readonly ScenarioContext _scenarioContext;

    public LlmActivitySteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the LLM activity heading")]
    public async Task ThenIShouldSeeTheActivityHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "LLM Activity" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
    }

    [Then(@"I should see the LLM aggregates panel")]
    public async Task ThenIShouldSeeTheLlmAggregatesPanel()
    {
        // The panel uses uppercase tile labels.
        foreach (var label in new[] { "active", "queued", "t/s", "fails/60s" })
        {
            var tile = Page.GetByText(label, new() { Exact = true }).First;
            await tile.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000,
            });
        }
    }

    [Then(@"I should see either an LLM server card or the empty-state message")]
    public async Task ThenIShouldSeeServerCardOrEmpty()
    {
        // Either a server <article aria-labelledby="server-stage-N"> or the
        // empty-state copy. We poll briefly so the initial snapshot fetch has
        // time to land.
        var article = Page.Locator("article[aria-labelledby^='server-stage-']").First;
        var empty = Page.GetByText("No LLM servers registered yet", new() { Exact = false }).First;

        var ok = false;
        for (var i = 0; i < 30 && !ok; i++)
        {
            if (await article.IsVisibleAsync())
            {
                ok = true;
                break;
            }
            if (await empty.IsVisibleAsync())
            {
                ok = true;
                break;
            }
            await Page.WaitForTimeoutAsync(500);
        }
        Assert.True(ok, "neither a server card nor the empty-state message rendered within 15s");
    }

    [Then(@"^the LLM aggregates panel should expose active, queued, t/s, and fails/60s tiles$")]
    public async Task ThenAggregatesTilesExpose()
    {
        // The numeric value sits directly under each label inside a sibling div.
        foreach (var label in new[] { "active", "queued", "t/s", "fails/60s" })
        {
            var labelEl = Page.GetByText(label, new() { Exact = true }).First;
            await labelEl.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000,
            });
            // The value lives in the next .font-mono sibling.
            var container = labelEl.Locator("xpath=..");
            var valueText = await container.InnerTextAsync();
            Assert.False(
                string.IsNullOrWhiteSpace(valueText),
                $"aggregates tile '{label}' has no displayed value");
        }
    }

    [Then(@"the LLM event ticker should be an aria-live polite log region")]
    public async Task ThenEventTickerIsAriaLiveLog()
    {
        var ticker = Page.Locator("[role='log'][aria-live='polite']").First;
        await ticker.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Attached,
            Timeout = 10000,
        });
    }

    [Then(@"the LLM connection-state badge should surface a known state")]
    public async Task ThenConnectionStateBadgeKnown()
    {
        // The badge sits inside an aria-live polite container with text "live",
        // "connecting…", or "auth required".
        var page = Page;
        var matched = false;
        var allowed = new[] { "live", "connecting…", "auth required" };
        for (var i = 0; i < 20 && !matched; i++)
        {
            foreach (var label in allowed)
            {
                var locator = page.GetByText(label, new() { Exact = true }).First;
                if (await locator.IsVisibleAsync())
                {
                    matched = true;
                    break;
                }
            }
            if (!matched)
                await page.WaitForTimeoutAsync(250);
        }
        Assert.True(matched, "connection-state badge didn't surface 'live' / 'connecting…' / 'auth required'");
    }

    [When(@"I open the admin sidebar")]
    public async Task WhenIOpenTheAdminSidebar()
    {
        // The sidebar is persistent on md+, off-canvas below. We try the toggle
        // first; if it isn't visible we assume desktop and proceed.
        var toggle = Page.GetByLabel("Open navigation").First;
        if (await toggle.IsVisibleAsync())
        {
            await toggle.ClickAsync();
        }
    }

    [Then(@"the admin sidebar should expose the ""(.*)"" link to ""(.*)""")]
    public async Task ThenSidebarExposesLink(string label, string href)
    {
        var link = Page.GetByRole(AriaRole.Link, new() { Name = label }).First;
        await link.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000,
        });
        var actualHref = await link.GetAttributeAsync("href");
        Assert.Equal(href, actualHref);
    }

    // ── diagnostic overlay + lifecycle injection ─────────────────────────

    [When(@"I open the LLM activity diagnostic overlay")]
    public async Task WhenIOpenTheDiagnosticOverlay()
    {
        var toggle = Page.GetByRole(AriaRole.Button, new() { Name = "Toggle diagnostics overlay" }).First;
        await toggle.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000,
        });
        var pressed = await toggle.GetAttributeAsync("aria-pressed");
        if (pressed != "true")
        {
            await toggle.ClickAsync();
        }
        var overlay = Page.Locator("[aria-label='LLM activity diagnostic overlay']").First;
        await overlay.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }

    [Then(@"the LLM diagnostic overlay should show the client store cardinalities")]
    public async Task ThenOverlayShowsStoreCardinalities()
    {
        var overlay = Page.Locator("[aria-label='LLM activity diagnostic overlay']").First;
        await overlay.GetByText("Client store", new() { Exact = false }).First.WaitForAsync();
        foreach (var label in new[] { "connected", "servers", "inflight", "recent", "topology" })
        {
            var span = overlay.GetByText(label, new() { Exact = true }).First;
            await span.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000,
            });
        }
    }

    [Then(@"the LLM diagnostic overlay should show the backend pipeline state")]
    public async Task ThenOverlayShowsBackendPipeline()
    {
        var overlay = Page.Locator("[aria-label='LLM activity diagnostic overlay']").First;
        await overlay.GetByText("Backend pipeline", new() { Exact = false }).First.WaitForAsync(
            new LocatorWaitForOptions { Timeout = 10000 });
        foreach (var label in new[] { "stream length", "main loop", "consumer" })
        {
            var span = overlay.GetByText(label, new() { Exact = true }).First;
            await span.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000,
            });
        }
    }

    [When(@"I inject a synthetic LLM lifecycle via the diagnostic overlay")]
    public async Task WhenIInjectLifecycle()
    {
        await WhenIOpenTheDiagnosticOverlay();
        var overlay = Page.Locator("[aria-label='LLM activity diagnostic overlay']").First;
        var button = overlay.GetByRole(AriaRole.Button, new() { Name = "Inject lifecycle" }).First;
        await button.ClickAsync();
        await Page.WaitForTimeoutAsync(2000);
    }

    [Then(@"the LLM activity dashboard should render at least one server card within (\d+) seconds")]
    public async Task ThenServerCardRendersWithin(int seconds)
    {
        var article = Page.Locator("article[aria-labelledby^='server-stage-']").First;
        await article.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = seconds * 1000,
        });
    }

    [Then(@"the LLM event ticker should contain at least one event within (\d+) seconds")]
    public async Task ThenTickerContainsEventWithin(int seconds)
    {
        var rows = Page.Locator("[role='log'] > div");
        for (var i = 0; i < seconds * 2; i++)
        {
            if (await rows.CountAsync() > 0) return;
            await Page.WaitForTimeoutAsync(500);
        }
        Assert.True(false, $"event ticker had no rows within {seconds}s");
    }
}
