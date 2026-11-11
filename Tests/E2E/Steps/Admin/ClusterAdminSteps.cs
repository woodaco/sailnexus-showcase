using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Admin;

/// <summary>
/// Steps for the Admin → Clusters area (/admin/clusters and children).
/// All assertions go through data-testid selectors so the test contract
/// doesn't drift when Tailwind classes change.
/// </summary>
[Binding]
public sealed class ClusterAdminSteps
{
    private const int DefaultTimeoutMs = 15_000;

    private readonly ScenarioContext _scenarioContext;

    public ClusterAdminSteps(ScenarioContext scenarioContext)
    {
        _scenarioContext = scenarioContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");

    // ─── Overview ─────────────────────────────────────────────────────

    [Then(@"I should see the cluster overview cards")]
    public async Task ThenISeeOverviewCards()
    {
        await Page.Locator("[data-testid='cluster-overview-cards']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"the cluster overview should report at least (\d+) cluster")]
    public async Task ThenOverviewClusterCountAtLeast(int min)
    {
        var locator = Page.Locator("[data-testid='overview-cluster-count']");
        await locator.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        var text = (await locator.TextContentAsync())?.Trim() ?? "0";
        var digits = new string(text.Where(char.IsDigit).ToArray());
        var count = int.TryParse(digits, out var n) ? n : 0;
        Assert.True(count >= min,
            $"Expected cluster count >= {min} but got '{text}' (parsed {count})");
    }

    [Then(@"I should see the cluster recluster form")]
    public async Task ThenISeeReclusterForm()
    {
        await Page.Locator("[data-testid='cluster-recluster-form']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    // ─── Browse ───────────────────────────────────────────────────────

    [Then(@"I should see the cluster browse grid")]
    public async Task ThenISeeBrowseGrid()
    {
        await Page.Locator("[data-testid='cluster-browse-grid']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"the cluster browse grid should have at least (\d+) cluster row")]
    public async Task ThenBrowseGridHasAtLeastRows(int min)
    {
        var rows = Page.Locator("[data-testid='cluster-row']");
        await rows.First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        var count = await rows.CountAsync();
        Assert.True(count >= min, $"Expected >= {min} cluster rows but got {count}");
    }

    [When(@"I click the first cluster row")]
    public async Task WhenIClickFirstClusterRow()
    {
        var rows = Page.Locator("[data-testid='cluster-row']");
        await rows.First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        await rows.First.ClickAsync();
        // Wait for SPA navigation to settle.
        await Page.WaitForURLAsync(url => url.Contains("/admin/clusters/"),
            new() { Timeout = DefaultTimeoutMs });
    }

    // ─── Detail ───────────────────────────────────────────────────────

    [Then(@"I should land on a cluster detail page")]
    public async Task ThenILandOnDetailPage()
    {
        await Page.Locator("[data-testid='cluster-detail-page']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        Assert.Matches(@"/admin/clusters/[^/]+$", new Uri(Page.Url).AbsolutePath);
    }

    [Then(@"I should see the cluster detail header")]
    public async Task ThenISeeDetailHeader()
    {
        await Page.Locator("[data-testid='cluster-detail-header']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"I should see the cluster members table")]
    public async Task ThenISeeMembersTable()
    {
        await Page.Locator("[data-testid='cluster-members-table']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    // ─── Relabel ──────────────────────────────────────────────────────

    [When(@"I open the cluster relabel form")]
    public async Task WhenIOpenRelabelForm()
    {
        await Page.Locator("[data-testid='cluster-relabel-button']").ClickAsync();
        await Page.Locator("[data-testid='cluster-relabel-form']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [When(@"I set the cluster label to ""(.*)""")]
    public async Task WhenISetClusterLabel(string label)
    {
        var input = Page.Locator("[data-testid='cluster-relabel-label']");
        await input.FillAsync(label);
    }

    [When(@"I save the cluster relabel")]
    public async Task WhenISaveRelabel()
    {
        await Page.Locator("[data-testid='cluster-relabel-save']").ClickAsync();
        // Wait for the form to close (it goes away on success).
        await Page.Locator("[data-testid='cluster-relabel-form']")
            .WaitForAsync(new() { State = WaitForSelectorState.Hidden, Timeout = DefaultTimeoutMs });
    }

    [Then(@"the cluster detail label should be ""(.*)""")]
    public async Task ThenLabelShouldBe(string expected)
    {
        var label = Page.Locator("[data-testid='cluster-detail-label']");
        await Assertions.Expect(label).ToHaveTextAsync(
            expected,
            new() { Timeout = DefaultTimeoutMs });
    }

    [When(@"I reload the page")]
    public async Task WhenIReload()
    {
        await WaitHelper.ReloadPageAsync(Page, "ClusterAdminSteps: I reload the page", DefaultTimeoutMs);
    }

    // ─── Outlier ──────────────────────────────────────────────────────

    [When(@"I toggle the outlier flag on the first cluster member")]
    public async Task WhenIToggleOutlier()
    {
        var toggle = Page.Locator("[data-testid='member-outlier-toggle']").First;
        await toggle.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        await toggle.ClickAsync();
    }

    [Then(@"a toast about the outlier flag should appear")]
    public async Task ThenOutlierToastAppears()
    {
        // Toasts in the app use [role=status] / Sonner. Match generously by
        // text instead of relying on a specific testid we don't own.
        var locator = Page.Locator("body")
            .GetByText(new System.Text.RegularExpressions.Regex(
                "(Marked as outlier|Outlier cleared)",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        await locator.First.WaitForAsync(new()
        {
            State = WaitForSelectorState.Visible,
            Timeout = DefaultTimeoutMs,
        });
    }

    // ─── Quality / Health / Analyses ──────────────────────────────────

    [Then(@"I should see at least one cluster quality histogram")]
    public async Task ThenISeeQualityHistogram()
    {
        var hist = Page.Locator("[data-testid='cluster-histogram']");
        await hist.First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
        Assert.True(await hist.CountAsync() >= 1);
    }

    [Then(@"I should see the cluster health cards")]
    public async Task ThenISeeHealthCards()
    {
        await Page.Locator("[data-testid='cluster-health-cards']")
            .WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"I should see at least one analysis row")]
    public async Task ThenISeeAnalysisRow()
    {
        var rows = Page.Locator("[data-testid='analysis-row']");
        await rows.First.WaitForAsync(new() { State = WaitForSelectorState.Visible, Timeout = DefaultTimeoutMs });
    }

    [Then(@"exactly one analysis row should be marked active")]
    public async Task ThenExactlyOneActive()
    {
        var actives = Page.Locator("[data-testid='analysis-row']")
            .Filter(new() { HasText = "ACTIVE" });
        // Use Playwright assertion to wait until the count stabilizes.
        await Assertions.Expect(actives).ToHaveCountAsync(1,
            new LocatorAssertionsToHaveCountOptions { Timeout = DefaultTimeoutMs });
    }

    // "the URL should be" is bound once, in CommandPaletteSteps — a second
    // unscoped binding here made every feature that uses it ambiguous.
}
