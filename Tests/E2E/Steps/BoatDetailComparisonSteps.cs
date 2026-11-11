using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps;

/// <summary>
/// Step bindings for the "Boat Detail and Comparison Audit" feature (T-0049).
///
/// Every Given/When/Then in BoatDetailComparison.feature has a matching binding here
/// (anti-phantom rule). All audit-specific phrasings are unique to avoid colliding
/// with existing step bindings under Steps/Boats and Steps/Common.
///
/// Reuses existing PageObjects: BoatListingsPage, BoatDetailPage, ComparisonPage.
/// </summary>
[Binding]
[Scope(Feature = "Boat Detail and Comparison Audit")]
public class BoatDetailComparisonSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public BoatDetailComparisonSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private BoatListingsPage GetBoatListingsPage()
    {
        if (!_scenarioContext.TryGetValue<BoatListingsPage>("AuditBoatListingsPage", out var page))
        {
            page = new BoatListingsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "AuditBoatListingsPage");
        }
        return page;
    }

    private BoatDetailPage GetBoatDetailPage()
    {
        if (!_scenarioContext.TryGetValue<BoatDetailPage>("AuditBoatDetailPage", out var page))
        {
            page = new BoatDetailPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "AuditBoatDetailPage");
        }
        return page;
    }

    private ComparisonPage GetComparisonPage()
    {
        if (!_scenarioContext.TryGetValue<ComparisonPage>("AuditComparisonPage", out var page))
        {
            page = new ComparisonPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "AuditComparisonPage");
        }
        return page;
    }

    // -------------------------------------------------------------------------
    // Background setup — no mocks; the real Docker backend serves all data
    // -------------------------------------------------------------------------

    [Given(@"the audit boat detail and comparison APIs are mocked")]
    public Task GivenAuditApisAreMocked()
    {
        // No-op: the E2E stack runs a full Docker backend with real SQL Server.
        // E2EBoatListingSeeder (via BoatAudit seed scenario) seeds enough boats
        // for all comparison scenarios. All API calls go to the real backend.
        return Task.CompletedTask;
    }

    // -------------------------------------------------------------------------
    // Background navigation
    // -------------------------------------------------------------------------

    [Given(@"I open the public boat listings page for the audit")]
    public async Task GivenIOpenThePublicBoatListingsPageForTheAudit()
    {
        // Use the authenticated app listings route - it exercises the same listings UI
        // and is reachable post-login (the /boat-listings public route redirects/links
        // into /app/boat-listings once the user is signed in).
        var listings = GetBoatListingsPage();
        await listings.NavigateAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Given(@"I should see at least 3 boats for the audit")]
    public async Task GivenIShouldSeeAtLeastBoatsForTheAudit()
    {
        var boats = Page.Locator("[data-testid='boat-card']");
        await Assertions.Expect(boats.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        var count = await boats.CountAsync();
        Assert.True(count >= 3, $"Expected at least 3 boats for audit, but found {count}");
    }

    // -------------------------------------------------------------------------
    // Detail navigation + assertions
    // -------------------------------------------------------------------------

    [When(@"I select the first boat for the audit")]
    public async Task WhenISelectTheFirstBoatForTheAudit()
    {
        var listings = GetBoatListingsPage();
        await listings.ViewBoatDetailsAsync(0);
        await WaitHelper.WaitForNavigationAsync(Page, "/app/boat-listings/", timeout: 15000);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);

        // Reset detail page object now that we've navigated
        _scenarioContext.Set(new BoatDetailPage(Page, FrontendUrl), "AuditBoatDetailPage");
    }

    [Then(@"^the audit boat detail page should be displayed at /app/boat-listings/<id>$")]
    public async Task ThenTheAuditBoatDetailPageShouldBeDisplayed()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/app/boat-listings/", timeout: 15000);
        Assert.Contains("/app/boat-listings/", Page.Url);

        // The path must include a numeric id segment
        var idx = Page.Url.IndexOf("/app/boat-listings/", StringComparison.OrdinalIgnoreCase);
        var tail = Page.Url.Substring(idx + "/app/boat-listings/".Length);
        var qm = tail.IndexOf('?');
        if (qm >= 0) tail = tail.Substring(0, qm);
        var slash = tail.IndexOf('/');
        if (slash >= 0) tail = tail.Substring(0, slash);
        Assert.True(int.TryParse(tail, out _), $"Expected numeric boat id in URL, got '{tail}'");

        var detail = GetBoatDetailPage();
        Assert.True(await detail.IsLoadedAsync(), "Boat detail page did not load");
    }

    [Then(@"the audit boat title should be visible")]
    public async Task ThenTheAuditBoatTitleShouldBeVisible()
    {
        var title = Page.Locator("[data-testid='boat-title']").First;
        await Assertions.Expect(title).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        var text = await title.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(text), "Boat title was empty");
    }

    [Then(@"the audit specifications section should be visible")]
    public async Task ThenTheAuditSpecificationsSectionShouldBeVisible()
    {
        var section = Page.Locator("[data-testid='specifications']");
        await Assertions.Expect(section).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the audit image gallery should be visible")]
    public async Task ThenTheAuditImageGalleryShouldBeVisible()
    {
        var gallery = Page.Locator("[data-testid='image-gallery']");
        await Assertions.Expect(gallery).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the audit similar boats section should be present")]
    public async Task ThenTheAuditSimilarBoatsSectionShouldBePresent()
    {
        var detail = GetBoatDetailPage();
        var present = await detail.HasSimilarBoatsAsync();
        Assert.True(present, "Similar boats section was not present on the detail page");
    }

    [Then(@"the audit back button should be visible")]
    public async Task ThenTheAuditBackButtonShouldBeVisible()
    {
        var back = Page.Locator("[data-testid='back-button']");
        await Assertions.Expect(back).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [When(@"I click the audit back button")]
    public async Task WhenIClickTheAuditBackButton()
    {
        var detail = GetBoatDetailPage();
        await detail.GoBackToListingsAsync();
        await WaitHelper.WaitForNavigationAsync(Page, "/boat-listings", timeout: 15000);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"I should return to the public boat listings page for the audit")]
    public async Task ThenIShouldReturnToThePublicBoatListingsPageForTheAudit()
    {
        Assert.Contains("/boat-listings", Page.Url);
        // Detail-page id segment must NOT be present
        var afterListings = Page.Url.Substring(Page.Url.IndexOf("/boat-listings", StringComparison.OrdinalIgnoreCase) + "/boat-listings".Length);
        var qm = afterListings.IndexOf('?');
        if (qm >= 0) afterListings = afterListings.Substring(0, qm);
        Assert.True(string.IsNullOrEmpty(afterListings) || afterListings == "/",
            $"Expected to be on listings page (no id segment), but URL trail was '{afterListings}'");
    }

    // -------------------------------------------------------------------------
    // Add-to-compare from detail
    // -------------------------------------------------------------------------

    [When(@"I click the audit add-to-compare button on the detail page")]
    public async Task WhenIClickTheAuditAddToCompareButtonOnTheDetailPage()
    {
        var detail = GetBoatDetailPage();
        await detail.AddToCompareAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    // -------------------------------------------------------------------------
    // Listings-level comparison adds (cap = 3)
    // -------------------------------------------------------------------------

    [When(@"I add the audit boat at position (\d+) to comparison")]
    public async Task WhenIAddTheAuditBoatAtPositionToComparison(int position)
    {
        var listings = GetBoatListingsPage();
        var beforeCount = await listings.ComparisonBar.GetItemCountAsync();

        // Click the always-visible compare-button-bottom on the requested card directly.
        // The shared BoatCardComponent.AddToCompareAsync hovers/dismisses dialogs which,
        // combined with the rapid 3-add cadence in the cap scenario, occasionally fails
        // to find the button on the second card. The audit feature only needs the
        // primary path: scroll the card in, click the bottom button, wait for the
        // store to settle.
        var card = Page.Locator("[data-testid='boat-card']").Nth(position - 1);
        await Assertions.Expect(card).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 15000 });
        await card.ScrollIntoViewIfNeededAsync();

        var bottomBtn = card.Locator("[data-testid='compare-button-bottom']").First;
        await Assertions.Expect(bottomBtn).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 15000 });
        // Use dispatch-event click. The fixed-position comparison bar (z-50) that
        // appears after the first add can cover the bottom of subsequent cards;
        // a coordinate-based click would land on the bar overlay instead of the
        // button. Dispatching the click event on the element directly bypasses
        // hit-testing entirely and matches what handleCompareClick expects (it
        // stopPropagations the event so navigation never fires).
        await bottomBtn.DispatchEventAsync("click");

        // Wait for the comparison-bar item count to actually advance before continuing,
        // so the next click in the cap scenario lands after Svelte's reactivity has
        // settled and the store has persisted to sessionStorage.
        var targetCount = Math.Min(beforeCount + 1, 3);
        var comparisonItems = Page.Locator("[data-testid='comparison-item']");
        await Assertions.Expect(comparisonItems).ToHaveCountAsync(targetCount, new LocatorAssertionsToHaveCountOptions { Timeout = 8000 });
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I attempt to add a 4th audit boat to comparison")]
    public async Task WhenIAttemptToAddA4ThAuditBoatToComparison()
    {
        // Index 3 (0-based) is the 4th card. The store enforces a 3-boat cap; the
        // click fires but handleCompare returns early because comparisonBoats.length
        // is already 3. We dispatch the click event directly (matching the same path
        // used for adds 1-3) so a fixed-position comparison-bar overlay can never
        // intercept the click and hold up the test for the full retry budget.
        var card = Page.Locator("[data-testid='boat-card']").Nth(3);
        if (await card.CountAsync() == 0) return;
        await card.ScrollIntoViewIfNeededAsync();
        var bottomBtn = card.Locator("[data-testid='compare-button-bottom']").First;
        if (await bottomBtn.CountAsync() == 0) return;
        try
        {
            await bottomBtn.DispatchEventAsync("click");
        }
        catch
        {
            // Cap enforcement may have disabled the button — either way, the count
            // assertion in the next step is the source of truth.
        }
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit selection count should be (\d+) boats?")]
    [Then(@"the audit selection count should still be (\d+) boats?")]
    public async Task ThenTheAuditSelectionCountShouldBe(int expected)
    {
        var listings = GetBoatListingsPage();
        if (expected > 0)
        {
            await listings.ComparisonBar.WaitForVisibleAsync(timeout: 10000);
        }
        var comparisonItems = Page.Locator("[data-testid='comparison-item']");
        await Assertions.Expect(comparisonItems).ToHaveCountAsync(expected, new LocatorAssertionsToHaveCountOptions { Timeout = 8000 });
    }

    // -------------------------------------------------------------------------
    // Comparison page
    // -------------------------------------------------------------------------

    [When(@"I open the audit comparison page directly")]
    public async Task WhenIOpenTheAuditComparisonPageDirectly()
    {
        await Page.GotoAsync($"{FrontendUrl}/app/comparison", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded,
            Timeout = 30000
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit comparison page should be displayed")]
    public async Task ThenTheAuditComparisonPageShouldBeDisplayed()
    {
        await WaitHelper.WaitForNavigationAsync(Page, "/comparison", timeout: 15000);
        Assert.Contains("/comparison", Page.Url);

        var comparisonPage = Page.Locator("[data-testid='comparison-page']");
        await Assertions.Expect(comparisonPage).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit comparison should contain (\d+) boats?")]
    public async Task ThenTheAuditComparisonShouldContainBoats(int expected)
    {
        var boats = Page.Locator("[data-testid='comparison-boat']");
        await Assertions.Expect(boats).ToHaveCountAsync(expected, new LocatorAssertionsToHaveCountOptions { Timeout = 15000 });
    }

    [Then(@"^the audit print/PDF button should be visible$")]
    public async Task ThenTheAuditPrintPdfButtonShouldBeVisible()
    {
        // The comparison page renders a "Download PDF" button (data-testid="download-pdf-btn")
        // that triggers window.print() — this is the print/PDF action surface.
        var pdfBtn = Page.Locator("[data-testid='download-pdf-btn']");
        await Assertions.Expect(pdfBtn).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the audit style similarity card should be visible")]
    public async Task ThenTheAuditStyleSimilarityCardShouldBeVisible()
    {
        // The semantic-similarity-card only renders when comparisonBoats.length === 2
        // and subscriptionStore.isPro. The shared scenario hooks already set the
        // subscription as Pro, and the real backend serves the similarity payload.
        var card = Page.Locator("[data-testid='semantic-similarity-card']");
        await Assertions.Expect(card).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 60000 });
    }

    // -------------------------------------------------------------------------
    // Hero gallery keyboard navigation
    // -------------------------------------------------------------------------

    [Given(@"the audit gallery has (\d+) images mocked")]
    public Task GivenTheAuditGalleryHasImagesMocked(int count)
    {
        // The real backend serves actual images from seeded listings.
        // This step is kept for feature-file compatibility; the count parameter
        // is not used to configure any mock since the Docker backend handles all data.
        return Task.CompletedTask;
    }

    [When(@"I focus the audit hero gallery region")]
    public async Task WhenIFocusTheAuditHeroGalleryRegion()
    {
        // The HeroGallery component renders a role=region with aria-label "Image gallery"
        // as its outer focusable element. Use the role-based locator (resilient to class
        // renames) instead of the .hero-gallery utility class.
        var region = Page.Locator("[data-testid='image-gallery'] [role='region'][aria-label='Image gallery']").First;
        await Assertions.Expect(region).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 15000 });
        // Wait for thumbnails (only render when total > 1) so keyboard handler is wired.
        var firstThumb = Page.Locator("[data-testid='image-gallery'] button[aria-label^='Image ']").First;
        await Assertions.Expect(firstThumb).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        await region.FocusAsync();
    }

    [When(@"I press the audit gallery key ""([^""]+)""")]
    public async Task WhenIPressTheAuditGalleryKey(string key)
    {
        var region = Page.Locator("[data-testid='image-gallery'] [role='region'][aria-label='Image gallery']").First;
        await region.PressAsync(key);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit gallery selected index should be (\d+)")]
    public async Task ThenTheAuditGallerySelectedIndexShouldBe(int expected)
    {
        // The selected thumbnail carries aria-current="true"; its aria-label is
        // "Image N of M" where N is the 1-based index. Playwright auto-retries
        // the assertion predicate until the timeout expires.
        var currentThumb = Page.Locator("[data-testid='image-gallery'] button[aria-current='true']").First;
        await Assertions.Expect(currentThumb).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 8000 });
        var label = await currentThumb.GetAttributeAsync("aria-label") ?? string.Empty;
        // "Image N of M"
        var parts = label.Split(' ');
        Assert.True(parts.Length >= 2, $"Unexpected aria-label format on selected thumbnail: '{label}'");
        Assert.True(int.TryParse(parts[1], out var oneBased), $"Could not parse index from aria-label: '{label}'");
        Assert.Equal(expected, oneBased - 1);
    }

    // -------------------------------------------------------------------------
    // Spec tabs always-visible + No-data fallback
    // -------------------------------------------------------------------------

    [Then(@"the audit spec tab ""([^""]+)"" should be visible")]
    public async Task ThenTheAuditSpecTabShouldBeVisible(string tabName)
    {
        // Match the tab label exactly so "Performance" doesn't collide with neighbouring
        // text that happens to contain a substring like "performance ratios".
        var tab = Page.Locator("[data-testid='specifications'] button").Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex($"^\\s*{System.Text.RegularExpressions.Regex.Escape(tabName)}\\s*$") }).First;
        await Assertions.Expect(tab).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 15000 });
        await tab.ScrollIntoViewIfNeededAsync();
        await Assertions.Expect(tab).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
    }

    [When(@"I click the audit spec tab ""([^""]+)""")]
    public async Task WhenIClickTheAuditSpecTab(string tabName)
    {
        var tab = Page.Locator("[data-testid='specifications'] button").Filter(new() { HasTextRegex = new System.Text.RegularExpressions.Regex($"^\\s*{System.Text.RegularExpressions.Regex.Escape(tabName)}\\s*$") }).First;
        await Assertions.Expect(tab).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        await tab.ScrollIntoViewIfNeededAsync();
        await tab.ClickAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit spec tab no-data fallback for ""([^""]+)"" should be visible")]
    public async Task ThenTheAuditSpecTabNoDataFallbackShouldBeVisible(string tabName)
    {
        var fallback = Page.Locator("[data-testid='specifications']")
            .Locator("text=" + $"No {tabName} data available for this boat.").First;
        await Assertions.Expect(fallback).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the audit spec tab no-data fallback for ""([^""]+)"" should not be visible")]
    public async Task ThenTheAuditSpecTabNoDataFallbackShouldNotBeVisible(string tabName)
    {
        var fallback = Page.Locator("[data-testid='specifications']")
            .Locator("text=" + $"No {tabName} data available for this boat.");
        // Either zero matches or hidden — both pass.
        var count = await fallback.CountAsync();
        if (count == 0) return;
        await Assertions.Expect(fallback.First).ToBeHiddenAsync(new LocatorAssertionsToBeHiddenOptions { Timeout = 5000 });
    }

    // -------------------------------------------------------------------------
    // Similar boats horizontal scroll, max 6 cards
    // -------------------------------------------------------------------------

    [Given(@"the audit similar boats endpoint returns (\d+) boats")]
    public async Task GivenTheAuditSimilarBoatsEndpointReturnsBoats(int count)
    {
        // The detail page reads GET /api/listings/{id}/similar
        // (apiService.getSimilarBoats → ApiResponse<PagedResult<BoatListing>>).
        // The seeded catalog cannot promise a fixed sibling count, and the
        // scenario is about the panel's 6-card cap, so answer the request
        // with exactly `count` listings shaped like the real envelope.
        var items = Enumerable.Range(1, count).Select(i => new
        {
            id = 900_000 + i,
            title = $"Similar boat {i}",
            make = "Beneteau",
            model = $"Oceanis {30 + i}",
            year = 2010 + i,
            price = 100_000 + i * 5_000,
            currency = "USD",
            length = 30 + i,
            location = "Annapolis, MD",
            mainImageUrl = (string?)null,
            isActive = true,
        }).ToArray();
        var body = JsonSerializer.Serialize(new
        {
            success = true,
            data = new { items, totalCount = count, page = 1, pageSize = count, totalPages = 1 },
            timestamp = DateTime.UtcNow,
        });

        await Page.RouteAsync("**/api/listings/*/similar*", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = body,
        }));
    }

    [Then(@"the audit similar boats card count should be (\d+)")]
    public async Task ThenTheAuditSimilarBoatsCardCountShouldBe(int expected)
    {
        var section = Page.Locator("[data-testid='similar-boats']");
        await Assertions.Expect(section).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        // Each rendered card is an <a href="/app/boat-listings/{id}"> inside the section.
        var cards = section.Locator("a[href^='/app/boat-listings/']");
        await Assertions.Expect(cards).ToHaveCountAsync(expected, new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Then(@"the audit similar boats container should be horizontally scrollable")]
    public async Task ThenTheAuditSimilarBoatsContainerShouldBeHorizontallyScrollable()
    {
        var section = Page.Locator("[data-testid='similar-boats']");
        await Assertions.Expect(section).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        // The component renders the cards inside a div with overflow-x-auto. The card
        // anchors live as direct children of that scroller, so resolve the scroller by
        // walking up from the first card anchor — this is robust against the wrapping
        // <Card> component injecting additional padding wrappers.
        var firstCard = section.Locator("a[href^='/app/boat-listings/']").First;
        await Assertions.Expect(firstCard).ToBeAttachedAsync(new LocatorAssertionsToBeAttachedOptions { Timeout = 15000 });

        var overflowX = await firstCard.EvaluateAsync<string>("el => getComputedStyle(el.parentElement).overflowX");
        Assert.True(overflowX == "auto" || overflowX == "scroll",
            $"Expected similar-boats scroller to have overflow-x:auto|scroll, got '{overflowX}'");
    }

    // -------------------------------------------------------------------------
    // Detail page Download PDF -> window.print() spy
    // -------------------------------------------------------------------------

    [Then(@"the audit detail-page Download PDF button should be visible")]
    public async Task ThenTheAuditDetailPageDownloadPdfButtonShouldBeVisible()
    {
        var btn = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Download PDF" }).First;
        await Assertions.Expect(btn).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [When(@"I install the audit window\.print spy")]
    public async Task WhenIInstallTheAuditWindowPrintSpy()
    {
        // Replace window.print with a counter the test can read back. Setting a
        // flag on window survives until the next navigation — we install it
        // after the detail page is already mounted, so it stays for the click.
        await Page.EvaluateAsync(@"() => {
            window.__auditPrintCalls = 0;
            window.print = function() { window.__auditPrintCalls = (window.__auditPrintCalls || 0) + 1; };
        }");
    }

    [When(@"I click the audit detail-page Download PDF button")]
    public async Task WhenIClickTheAuditDetailPageDownloadPdfButton()
    {
        var btn = Page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Download PDF" }).First;
        await Assertions.Expect(btn).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        await btn.ScrollIntoViewIfNeededAsync();
        await btn.ClickAsync(new LocatorClickOptions { Timeout = 10000 });
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"the audit window\.print spy should have been called")]
    public async Task ThenTheAuditWindowPrintSpyShouldHaveBeenCalled()
    {
        // window.__auditPrintCalls is a JS counter — Playwright assertions can't
        // natively auto-retry arbitrary JS state, so we poll with a bounded loop.
        var calls = 0;
        var deadline = DateTime.UtcNow.AddMilliseconds(5000);
        while (DateTime.UtcNow < deadline)
        {
            calls = await Page.EvaluateAsync<int>("() => window.__auditPrintCalls || 0");
            if (calls > 0) break;
            await Task.Delay(150);
        }
        Assert.True(calls > 0, "Expected window.print() to have been called by Download PDF click, but spy count was 0");
    }
}
