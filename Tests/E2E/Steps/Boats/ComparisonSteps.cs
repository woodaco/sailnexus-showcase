using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Boats;

/// <summary>
/// Step definitions for boat comparison feature scenarios
/// </summary>
[Binding]
public class ComparisonSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public ComparisonSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    private BoatListingsPage GetBoatListingsPage()
    {
        if (!_scenarioContext.TryGetValue<BoatListingsPage>("BoatListingsPage", out var page))
        {
            page = new BoatListingsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "BoatListingsPage");
        }
        return page;
    }

    /// <summary>
    /// Stores the title of a boat card by its 1-indexed position in the listings grid,
    /// so we can later find it in the comparison bar (which uses newest-first ordering).
    /// </summary>
    private async Task<string?> GetAndStoreBoatTitle(int oneIndexedPosition)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(oneIndexedPosition - 1);
        var title = await card.GetTitleAsync();
        if (!string.IsNullOrEmpty(title))
        {
            _scenarioContext.Set(title.Trim(), $"BoatTitle_{oneIndexedPosition}");
        }
        return title?.Trim();
    }

    [When(@"I add boat (\d+) to comparison")]
    public async Task WhenIAddBoatToComparison(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        await GetAndStoreBoatTitle(boatIndex);
        await boatListingsPage.AddToComparisonAsync(boatIndex - 1);
        // Wait for Svelte reactivity to propagate the store update to the comparison bar.
        // The store update is synchronous, but the $effect that syncs comparisonBoatIds
        // and the {#if} block that renders the comparison bar run in the next microtask.
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I add the first (\d+) boats to comparison")]
    public async Task WhenIAddTheFirstBoatsToComparison(int count)
    {
        var boatListingsPage = GetBoatListingsPage();
        for (var i = 0; i < count; i++)
        {
            await GetAndStoreBoatTitle(i + 1);
            await boatListingsPage.AddToComparisonAsync(i);
            // Wait for Svelte reactivity between additions to ensure each boat
            // is added before attempting the next one
            await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        }
    }

    [When(@"I remove boat (\d+) from comparison")]
    public async Task WhenIRemoveBoatFromComparison(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();

        // The comparison bar items are ordered newest-first (prepended in the store),
        // so we cannot use the boat listing index directly as the bar item index.
        // Find the correct comparison bar item by matching the stored boat title.
        if (_scenarioContext.TryGetValue<string>($"BoatTitle_{boatIndex}", out var targetTitle)
            && !string.IsNullOrEmpty(targetTitle))
        {
            await boatListingsPage.ComparisonBar.RemoveItemByTitleAsync(targetTitle);
        }
        else
        {
            await boatListingsPage.ComparisonBar.RemoveItemAsync(boatIndex - 1);
        }
    }

    [When(@"I click Compare Now")]
    [When(@"I click the compare button")]
    public async Task WhenIClickCompareNow()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.ComparisonBar.ClickCompareAsync();
    }

    [When(@"I clear all comparison items")]
    public async Task WhenIClearAllComparisonItems()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.ComparisonBar.ClearAllAsync();
    }

    [Then(@"the comparison bar should be visible")]
    public async Task ThenTheComparisonBarShouldBeVisible()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.ComparisonBar.WaitForVisibleAsync();
        Assert.True(await boatListingsPage.ComparisonBar.IsVisibleAsync(), "Expected comparison bar to be visible");
    }

    [Then(@"the comparison bar should not be visible")]
    [Then(@"the comparison bar should be hidden")]
    public async Task ThenTheComparisonBarShouldNotBeVisible()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.ComparisonBar.WaitForHiddenAsync();
        Assert.False(await boatListingsPage.ComparisonBar.IsVisibleAsync(), "Expected comparison bar to be hidden");
    }

    [Then(@"I should see (\d+) boat(?:s)? in comparison")]
    public async Task ThenIShouldSeeBoatsInComparison(int expectedCount)
    {
        var boatListingsPage = GetBoatListingsPage();

        if (expectedCount > 0)
        {
            // Wait for the comparison bar to become visible first
            await boatListingsPage.ComparisonBar.WaitForVisibleAsync(timeout: 10000);
        }

        // Wait for the expected item count using Playwright auto-retry. Svelte
        // reactivity and sessionStorage-backed state propagate asynchronously.
        var comparisonItems = Page.Locator("[data-testid='comparison-bar'] [data-testid='comparison-item']");
        await Assertions.Expect(comparisonItems).ToHaveCountAsync(
            expectedCount,
            new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Then(@"the Compare Now button should be enabled")]
    public async Task ThenTheCompareNowButtonShouldBeEnabled()
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for the Compare button to become enabled using Playwright auto-retry.
        // The button's disabled attribute is driven by boatStore.comparisonBoats.length < 2,
        // which updates via Svelte reactivity after sessionStorage-backed state hydrates.
        var compareButton = Page.Locator("[data-testid='comparison-bar'] [data-testid='comparison-compare-btn']");
        await Assertions.Expect(compareButton).ToBeEnabledAsync(
            new LocatorAssertionsToBeEnabledOptions { Timeout = 10000 });
        Assert.True(await boatListingsPage.ComparisonBar.IsCompareEnabledAsync(), "Expected Compare button to be enabled");
    }

    [Then(@"the Compare Now button should be disabled")]
    public async Task ThenTheCompareNowButtonShouldBeDisabled()
    {
        var boatListingsPage = GetBoatListingsPage();
        // Brief wait for Svelte reactivity to settle
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        Assert.False(await boatListingsPage.ComparisonBar.IsCompareEnabledAsync(), "Expected Compare button to be disabled");
    }

    [Then(@"I should be on the comparison page")]
    public async Task ThenIShouldBeOnTheComparisonPage()
    {
        // Use polling instead of WaitForURLAsync for SvelteKit client-side navigation.
        await WaitHelper.WaitForNavigationAsync(Page, "/comparison", timeout: 15000);
        Assert.Contains("/comparison", Page.Url);

        // Wait for loading spinners to clear after navigation
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        // Verify the comparison page actually rendered its content
        var comparisonPage = Page.Locator("[data-testid='comparison-page']");
        await comparisonPage.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for Svelte reactivity to settle (comparison data rendering)
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [Then(@"I should see (\d+) boats being compared")]
    public async Task ThenIShouldSeeBoatsBeingCompared(int expectedCount)
    {
        // On the comparison page, wait for the expected number of boat cards using
        // Playwright auto-retry. The comparison page renders boat cards from
        // boatStore.comparisonBoats, which hydrates from sessionStorage after navigation.
        var comparedBoats = Page.Locator("[data-testid='comparison-boat']");
        await Assertions.Expect(comparedBoats).ToHaveCountAsync(
            expectedCount,
            new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Then(@"I should see comparison data for ""(.*)""")]
    public async Task ThenIShouldSeeComparisonDataFor(string field)
    {
        // The comparison page has:
        // - Boat cards with data-testid="comparison-boat" containing boat-title, boat-price
        // - A specifications table with data-testid="comparison-table" containing metric rows
        // "Make" and "Model" appear in the boat card titles (data-testid="boat-title")
        // "Price" appears as data-testid="boat-price" and in the "Price & Value" category
        // "Year" appears in the "Construction & Rig" category as "Year Built"
        // "Length" appears in the "Dimensions" category as "Length (LOA)"

        var lowerField = field.ToLowerInvariant();

        switch (lowerField)
        {
            case "make":
            case "model":
            {
                // Make/Model appear in boat card titles: "YEAR MAKE MODEL"
                var boatTitles = Page.Locator("[data-testid='comparison-boat'] [data-testid='boat-title']");
                await boatTitles.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });
                var titleCount = await boatTitles.CountAsync();
                Assert.True(titleCount > 0, $"Expected to see boat titles containing {field} data");
                // Verify the title text is non-empty (contains make/model info)
                var firstTitle = await boatTitles.First.TextContentAsync();
                Assert.False(string.IsNullOrWhiteSpace(firstTitle),
                    $"Expected boat title to contain {field} data, but title was empty");
                break;
            }
            case "price":
            {
                // Price appears in both boat cards and the metrics table
                var priceElements = Page.Locator("[data-testid='comparison-boat'] [data-testid='boat-price']");
                await priceElements.First.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });
                var count = await priceElements.CountAsync();
                Assert.True(count > 0, "Expected to see price data in boat comparison cards");
                // Verify prices contain dollar amounts
                var priceText = await priceElements.First.TextContentAsync();
                Assert.True(priceText != null && priceText.Contains("$"),
                    $"Expected price to contain '$', but got: {priceText}");
                break;
            }
            default:
            {
                // Year, Length, and other specs appear in the comparison table metrics
                var fieldLabel = lowerField switch
                {
                    "year" => "Year Built",
                    "length" => "Length (LOA)",
                    _ => field
                };

                // The comparison table has collapsible category sections.
                // Wait for the table to be present, then look for the field label.
                var comparisonTable = Page.Locator("[data-testid='comparison-table']");
                await comparisonTable.WaitForAsync(new LocatorWaitForOptions
                {
                    State = WaitForSelectorState.Visible,
                    Timeout = 10000
                });

                // Expand only COLLAPSED sections. All sections start expanded by default,
                // so we only click headers whose sibling table is NOT visible.
                // Clicking an already-expanded header would collapse it.
                var categoryHeaders = Page.Locator("[data-testid='category-header']");
                var headerCount = await categoryHeaders.CountAsync();
                for (var i = 0; i < headerCount; i++)
                {
                    var header = categoryHeaders.Nth(i);
                    var parentDiv = header.Locator("xpath=..");
                    var sectionTable = parentDiv.Locator("table");
                    var tableCount = await sectionTable.CountAsync();
                    if (tableCount == 0)
                    {
                        // Section is collapsed - click to expand
                        await header.ClickAsync();
                        await Task.Delay(200);
                    }
                }

                // Look for the field label in the metrics table rows
                var metricLabel = comparisonTable.GetByText(fieldLabel);
                var labelCount = await metricLabel.CountAsync();
                Assert.True(labelCount > 0,
                    $"Expected to see comparison data for '{field}' (label: '{fieldLabel}') in the specifications table");
                break;
            }
        }
    }

    [Then(@"the comparison should show differences")]
    public async Task ThenTheComparisonShouldShowDifferences()
    {
        // The comparison page highlights best values with green backgrounds and check icons.
        // Wait for the comparison table to be visible first.
        var comparisonTable = Page.Locator("[data-testid='comparison-table']");
        await comparisonTable.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for comparison spec rows to render inside the table using Playwright
        // auto-retry. Sections start expanded by default, but comparison boats need to
        // load from sessionStorage and Svelte must run derived computations before the
        // metric rows (with data-highlighted attributes) appear in the DOM.
        var specRows = comparisonTable.Locator("[data-testid='comparison-spec-row']");
        await Assertions.Expect(specRows.First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        var rowCount = await specRows.CountAsync();

        // If no spec rows are visible, try expanding any collapsed sections.
        // Category headers toggle their sections on click. All sections now start expanded
        // by default, but this is a safety net for edge cases.
        if (rowCount == 0)
        {
            var categoryHeaders = Page.Locator("[data-testid='category-header']");
            var headerCount = await categoryHeaders.CountAsync();
            for (var i = 0; i < headerCount; i++)
            {
                var header = categoryHeaders.Nth(i);
                var parentDiv = header.Locator("xpath=..");
                var sectionTable = parentDiv.Locator("table");
                var tableCount = await sectionTable.CountAsync();
                if (tableCount == 0)
                {
                    await header.ClickAsync();
                    await Task.Delay(300);
                }
            }
            // Re-count spec rows after expanding
            rowCount = await specRows.CountAsync();
        }

        Assert.True(rowCount > 0,
            $"Expected comparison spec rows to be rendered, but found {rowCount}. " +
            "The comparison table sections may not have expanded or boats may not have loaded from sessionStorage.");

        // Wait for green highlighting on best values using Playwright auto-retry.
        // The frontend marks highlighted cells with data-highlighted="true" and applies
        // bg-green-50 / text-green-700 CSS classes when boats have differing metric values.
        var differenceIndicators = comparisonTable.Locator(
            "[data-highlighted='true'], td[class*='bg-green'], td[class*='text-green']");
        await Assertions.Expect(differenceIndicators.First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        var count = await differenceIndicators.CountAsync();

        // Collect diagnostic info if no highlights found
        if (count == 0)
        {
            var boatCount = await Page.Locator("[data-testid='comparison-boat']").CountAsync();
            var allTds = await comparisonTable.Locator("td").CountAsync();
            Assert.Fail(
                $"Expected to see difference indicators (green highlights) in comparison table, found {count}. " +
                $"Diagnostic: {boatCount} comparison boats, {rowCount} spec rows, {allTds} total td cells.");
        }
    }

    [Then(@"boat (\d+) should be marked for comparison")]
    public async Task ThenBoatShouldBeMarkedForComparison(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);

        // Wait for the compare button to show aria-pressed="true" using Playwright
        // auto-retry, which handles Svelte reactivity propagation automatically.
        var cardLocator = Page.Locator("[data-testid='boat-card']").Nth(boatIndex - 1);
        var compareBtnLocator = cardLocator.Locator("[data-testid='compare-button-bottom'], [data-testid='compare-button']").First;
        await Assertions.Expect(compareBtnLocator).ToHaveAttributeAsync(
            "aria-pressed", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });
        Assert.True(await card.IsSelectedForCompareAsync(), $"Expected boat {boatIndex} to be marked for comparison");
    }

    [Then(@"boat (\d+) should not be marked for comparison")]
    public async Task ThenBoatShouldNotBeMarkedForComparison(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);

        // Wait for the compare button to show aria-pressed="false" (or no aria-pressed)
        // using Playwright auto-retry, handling Svelte reactivity after bar removal.
        var cardLocator = Page.Locator("[data-testid='boat-card']").Nth(boatIndex - 1);
        var compareBtnLocator = cardLocator.Locator("[data-testid='compare-button-bottom'], [data-testid='compare-button']").First;
        await Assertions.Expect(compareBtnLocator).Not.ToHaveAttributeAsync(
            "aria-pressed", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });
        Assert.False(await card.IsSelectedForCompareAsync(), $"Expected boat {boatIndex} to not be marked for comparison");
    }

    [When(@"I click on the first boat in comparison")]
    public async Task WhenIClickOnTheFirstBoatInComparison()
    {
        var comparisonPage = new ComparisonPage(Page, FrontendUrl);
        await comparisonPage.ViewBoatDetailsAsync(0);
    }

    [Scope(Feature = "Boat Comparison")]
    [Then(@"I should see a link to browse boats")]
    public async Task ThenIShouldSeeALinkToBrowseBoats()
    {
        // The empty state has a "Find Boats to Compare" button linking to boat-listings
        var link = Page.Locator("a[href*='boat-listings'], button:has-text('Find Boats'), a:has-text('Browse'), a:has-text('Find Boats')");
        await link.First.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
        Assert.True(await link.First.IsVisibleAsync(), "Expected to see a visible link to browse boats");
    }

    [Then(@"I should see ""(.*)"" message")]
    public async Task ThenIShouldSeeMessage(string message)
    {
        var messageElement = Page.GetByText(message);
        await messageElement.First.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
        Assert.True(await messageElement.First.IsVisibleAsync(), $"Expected to see message '{message}'");
    }
}
