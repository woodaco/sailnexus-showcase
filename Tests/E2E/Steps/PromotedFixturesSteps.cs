using Microsoft.Playwright;
using Reqnroll;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Steps for the Admin → Promoted Fixtures page (/admin/scrapers/promoted-fixtures).
///
/// Verifies the page renders, status filter pills are interactive, the invalidate
/// dialog opens with a reason textarea, and retry buttons only appear on
/// retryable rows (Failed or Pending).
/// </summary>
[Binding]
public class PromotedFixturesSteps
{
    private readonly ScenarioContext _scenarioContext;

    public PromotedFixturesSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    [Then(@"I should see the promoted fixtures heading")]
    public async Task ThenIShouldSeeTheHeading()
    {
        var heading = Page.GetByRole(AriaRole.Heading, new() { Name = "Promoted fixtures" }).First;
        await heading.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
    }

    [Then(@"I should see the promoted fixtures status filters")]
    public async Task ThenIShouldSeeStatusFilters()
    {
        foreach (var v in new[] { "all", "0", "1", "2", "3" })
        {
            var pill = Page.Locator($"[data-testid='status-filter-{v}']");
            await pill.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 10000,
            });
        }
    }

    [Then(@"I should see the promoted fixtures table or its empty state")]
    public async Task ThenIShouldSeeTableOrEmpty()
    {
        var page = Page.Locator("[data-testid='promoted-fixtures-page']");
        await page.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000,
        });
        // Either a status badge for a row OR the empty-state title shown by DataTable.
        var anyBadge = Page.Locator("[data-testid^='status-badge-']").First;
        var empty = Page.GetByText("No promoted fixtures", new() { Exact = false }).First;

        var ok = false;
        for (var i = 0; i < 30 && !ok; i++)
        {
            if (await anyBadge.IsVisibleAsync()) { ok = true; break; }
            if (await empty.IsVisibleAsync()) { ok = true; break; }
            await Page.WaitForTimeoutAsync(500);
        }
        Assert.True(ok, "neither a fixture row badge nor the empty-state title rendered within 15s");
    }

    [When(@"I click the promoted fixtures status filter ""(.*)""")]
    public async Task WhenIClickStatusFilter(string label)
    {
        var value = label.ToLowerInvariant() switch
        {
            "all" => "all",
            "pending" => "0",
            "captured" => "1",
            "failed" => "2",
            "invalidated" => "3",
            _ => throw new ArgumentException($"Unknown promoted-fixture status filter '{label}'"),
        };
        var pill = Page.Locator($"[data-testid='status-filter-{value}']");
        await pill.ClickAsync(new LocatorClickOptions { Timeout = 10000 });
    }

    [Then(@"the ""(.*)"" status filter should be selected")]
    public async Task ThenStatusFilterSelected(string label)
    {
        var value = label.ToLowerInvariant() switch
        {
            "all" => "all",
            "pending" => "0",
            "captured" => "1",
            "failed" => "2",
            "invalidated" => "3",
            _ => throw new ArgumentException($"Unknown promoted-fixture status filter '{label}'"),
        };
        var pill = Page.Locator($"[data-testid='status-filter-{value}']");
        await Assertions.Expect(pill).ToHaveAttributeAsync("aria-selected", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });
    }

    [Given(@"there is at least one captured promoted fixture")]
    public async Task GivenAtLeastOneCapturedFixture()
    {
        // Switch to the Captured filter to maximize chance of seeing an
        // invalidate button (which is hidden only on Invalidated rows).
        await WhenIClickStatusFilter("Captured");
        var captured = Page.Locator("[data-testid^='invalidate-']").First;
        try
        {
            await captured.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 5000,
            });
        }
        catch
        {
            // No captured fixtures seeded — fall back to All so the scenario
            // can still exercise the dialog wiring against any row.
            await WhenIClickStatusFilter("All");
        }
    }

    [When(@"I click the invalidate button for the first promoted fixture")]
    public async Task WhenIClickFirstInvalidate()
    {
        var btn = Page.Locator("[data-testid^='invalidate-']").First;
        await btn.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000,
        });
        await btn.ClickAsync();
    }

    [Then(@"the promoted fixtures invalidate dialog should be visible")]
    public async Task ThenInvalidateDialogVisible()
    {
        var dialog = Page.Locator("[data-testid='invalidate-dialog']");
        await dialog.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 5000,
        });
    }

    [Then(@"the invalidate dialog should expose a reason textarea")]
    public async Task ThenReasonTextareaExposed()
    {
        var ta = Page.Locator("[data-testid='invalidate-reason']");
        await Assertions.Expect(ta).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
    }

    [When(@"I click the invalidate dialog cancel button")]
    public async Task WhenIClickCancel()
    {
        var dialog = Page.Locator("[data-testid='invalidate-dialog']");
        var cancel = dialog.GetByRole(AriaRole.Button, new() { Name = "Cancel" }).First;
        await cancel.ClickAsync(new LocatorClickOptions { Timeout = 5000 });
    }

    [Then(@"the promoted fixtures invalidate dialog should be hidden")]
    public async Task ThenInvalidateDialogHidden()
    {
        var dialog = Page.Locator("[data-testid='invalidate-dialog']");
        await Assertions.Expect(dialog).ToHaveCountAsync(0,
            new LocatorAssertionsToHaveCountOptions { Timeout = 5000 });
    }

    [Then(@"every promoted fixtures retry button should belong to a Failed or Pending row")]
    public async Task ThenRetryButtonsOnRetryableRowsOnly()
    {
        var retryButtons = Page.Locator("[data-testid^='retry-']");
        var count = await retryButtons.CountAsync();
        for (var i = 0; i < count; i++)
        {
            var btn = retryButtons.Nth(i);
            var testId = await btn.GetAttributeAsync("data-testid");
            Assert.NotNull(testId);
            // Extract the fixture id: retry-{id}
            var id = testId!.Substring("retry-".Length);
            var statusBadge = Page.Locator($"[data-testid='status-badge-{id}']");
            var statusText = await statusBadge.InnerTextAsync();
            Assert.True(statusText is "Failed" or "Pending",
                $"Retry button visible for fixture {id} in status '{statusText}' " +
                $"— retry should only show on Failed or Pending rows.");
        }
    }
}
