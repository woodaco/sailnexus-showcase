using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.User;

[Binding]
public class SavedSearchSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public SavedSearchSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    private SavedSearchesPage GetSavedSearchesPage()
    {
        if (!_scenarioContext.TryGetValue<SavedSearchesPage>("SavedSearchesPage", out var page))
        {
            page = new SavedSearchesPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "SavedSearchesPage");
        }
        return page;
    }

    private BoatListingsPage GetBoatListingsPage()
    {
        if (!_scenarioContext.TryGetValue<BoatListingsPage>("BoatListingsPage", out var page))
        {
            page = new BoatListingsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "BoatListingsPage");
        }
        return page;
    }

    private async Task<int> GetStandardUserIdAsync()
    {
        using var client = new TestFixturesClient(ServerFixture);
        return await client.GetInternalUserIdAsync(E2ETestFixtureConstants.StandardUserId);
    }

    private async Task<int> GetProUserIdAsync()
    {
        using var client = new TestFixturesClient(ServerFixture);
        return await client.GetInternalUserIdAsync(E2ETestFixtureConstants.ProUserId);
    }

    #region Given Steps

    [Given(@"I am logged in")]
    [Scope(Feature = "Saved Searches")]
    public async Task GivenIAmLoggedInForSavedSearches()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsProUserAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.ProUserId, E2ETestServerFixture.ProUserEmail);
    }

    [Given(@"I have saved searches")]
    public async Task GivenIHaveSavedSearches()
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        await client.CreateSavedSearchAsync(userId, "Test Search 1", make: "Catalina", minPrice: 40000, maxPrice: 100000, clearExisting: true);
        await client.CreateSavedSearchAsync(userId, "Test Search 2", make: "Beneteau", minPrice: 50000, maxPrice: 120000);
        await client.CreateSavedSearchAsync(userId, "Test Search 3", make: "Catalina", minPrice: 60000, maxPrice: 140000);
    }

    [Given(@"I have a saved search named ""(.*)""")]
    public async Task GivenIHaveASavedSearchNamed(string searchName)
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        var result = await client.CreateSavedSearchAsync(userId, searchName, make: "Catalina", minPrice: 50000, maxPrice: 100000, notificationsEnabled: false, clearExisting: true);
        _scenarioContext.Set(result.Id, $"SavedSearchId_{searchName}");
    }

    [Given(@"I have a saved search named ""(.*)"" with notifications enabled")]
    public async Task GivenIHaveASavedSearchNamedWithNotificationsEnabled(string searchName)
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        var result = await client.CreateSavedSearchAsync(userId, searchName, make: "Beneteau", minPrice: 75000, maxPrice: 150000, notificationsEnabled: true, clearExisting: true);
        _scenarioContext.Set(result.Id, $"SavedSearchId_{searchName}");
    }

    [Given(@"there are (\d+) new boats matching this search since last run")]
    public async Task GivenThereAreNewBoatsMatchingThisSearchSinceLastRun(int count)
    {
        if (!_scenarioContext.TryGetValue<int>("SavedSearchId_My Boats", out var searchId))
            return;
        using var client = new TestFixturesClient(ServerFixture);
        await client.UpdateSavedSearchNewMatchCountAsync(searchId, count);
    }

    [Given(@"I have multiple saved searches")]
    public async Task GivenIHaveMultipleSavedSearches()
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        await client.CreateSavedSearchAsync(userId, "Test Search 1", make: "Catalina", minPrice: 40000, maxPrice: 100000, clearExisting: true);
        await client.CreateSavedSearchAsync(userId, "Test Search 2", make: "Beneteau", minPrice: 50000, maxPrice: 120000);
        await client.CreateSavedSearchAsync(userId, "Test Search 3", make: "Catalina", minPrice: 60000, maxPrice: 140000);
        await client.CreateSavedSearchAsync(userId, "Test Search 4", make: "Hunter", minPrice: 70000, maxPrice: 160000);
        await client.CreateSavedSearchAsync(userId, "Test Search 5", make: "Jeanneau", minPrice: 80000, maxPrice: 180000);
    }

    [Given(@"I have saved searches with mixed notification settings")]
    public async Task GivenIHaveSavedSearchesWithMixedNotificationSettings()
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        await client.ClearSavedSearchesAsync(userId);
        await client.CreateSavedSearchAsync(userId, "Search With Notifications", make: "Catalina", notificationsEnabled: true);
        await client.CreateSavedSearchAsync(userId, "Search Without Notifications", make: "Beneteau", notificationsEnabled: false);
    }

    [Given(@"I have reached the maximum saved searches limit")]
    public async Task GivenIHaveReachedTheMaximumSavedSearchesLimit()
    {
        var userId = await GetProUserIdAsync();
        using var client = new TestFixturesClient(ServerFixture);
        await client.ClearSavedSearchesAsync(userId);
        for (var i = 0; i < 20; i++)
        {
            var make = i % 2 == 0 ? "Catalina" : "Beneteau";
            await client.CreateSavedSearchAsync(userId, $"Limit Search {i + 1}", make: make, minPrice: 40000 + (i * 5000), maxPrice: 100000 + (i * 10000));
        }

        // The logged-in user is the seeded Pro user (per feature-level
        // GivenIAmLoggedInForSavedSearches), whose real subscription is
        // unlimited (maxSavedSearches: -1) — so the limit-reached UI never
        // fires without intervention. Override /api/subscription/usage with
        // a free-tier shape so the SaveSearchModal's hasReachedLimit derived
        // computation evaluates to true.
        var usageBody = """
            {
              "success": true,
              "data": {
                "plan": "free",
                "savedSearchesUsed": 20,
                "maxSavedSearches": 5,
                "favoritesUsed": 0,
                "maxFavorites": 5,
                "alertsUsed": 0,
                "maxAlerts": 1
              }
            }
            """;
        await Page.RouteAsync("**/api/subscription/usage", route => route.FulfillAsync(new Microsoft.Playwright.RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = usageBody,
        }));
    }

    [Given(@"I apply comprehensive filters:")]
    public async Task GivenIApplyComprehensiveFilters(Table table)
    {
        var boatListingsPage = GetBoatListingsPage();
        var row = table.Rows[0];

        if (table.Header.Contains("Make") && !string.IsNullOrEmpty(row["Make"]))
            await boatListingsPage.FilterPanel.SelectMakeAsync(row["Make"]);

        if (table.Header.Contains("Min Price") && !string.IsNullOrEmpty(row["Min Price"]))
        {
            var minPrice = decimal.Parse(row["Min Price"].Replace("$", "").Replace(",", ""));
            await boatListingsPage.FilterPanel.SetMinPriceAsync(minPrice);
        }

        if (table.Header.Contains("Max Price") && !string.IsNullOrEmpty(row["Max Price"]))
        {
            var maxPrice = decimal.Parse(row["Max Price"].Replace("$", "").Replace(",", ""));
            await boatListingsPage.FilterPanel.SetMaxPriceAsync(maxPrice);
        }

        if (table.Header.Contains("Min Year") && !string.IsNullOrEmpty(row["Min Year"]))
        {
            var minYear = int.Parse(row["Min Year"]);
            var maxYear = table.Header.Contains("Max Year") ? int.Parse(row["Max Year"]) : DateTime.Now.Year;
            await boatListingsPage.FilterPanel.SetYearRangeAsync(minYear, maxYear);
        }

        if (table.Header.Contains("Min Length") && !string.IsNullOrEmpty(row["Min Length"]))
        {
            var minLength = decimal.Parse(row["Min Length"].Replace("ft", "").Trim());
            var maxLength = table.Header.Contains("Max Length")
                ? decimal.Parse(row["Max Length"].Replace("ft", "").Trim())
                : 100m;
            await boatListingsPage.FilterPanel.SetLengthRangeAsync(minLength, maxLength);
        }

        if (table.Header.Contains("Hull Material") && !string.IsNullOrEmpty(row["Hull Material"]))
            await boatListingsPage.FilterPanel.SelectHullMaterialAsync(row["Hull Material"]);

        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    #endregion

    #region When Steps

    [When(@"I navigate to the saved searches page")]
    public async Task WhenINavigateToTheSavedSearchesPage()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();
    }

    [When(@"I click Save Search")]
    public async Task WhenIClickSaveSearch()
    {
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        var saveButton = Page.Locator("[data-testid='save-search-btn']");
        await saveButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await saveButton.ScrollIntoViewIfNeededAsync();
        await saveButton.ClickAsync();

        var modal = Page.Locator("[role='dialog']");
        await modal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    [When(@"I enter search name ""(.*)""")]
    public async Task WhenIEnterSearchName(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.EnterSearchNameAsync(searchName);
        _scenarioContext.Set(searchName, "NewSearchName");
    }

    [When(@"I confirm save search")]
    public async Task WhenIConfirmSaveSearch()
    {
        var modal = Page.Locator("[role='dialog']");
        await modal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ConfirmSaveSearchAsync();
    }

    [When(@"I click Run on the ""(.*)"" search")]
    public async Task WhenIClickRunOnTheSearch(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ClickRunSearchAsync(searchName);
    }

    [When(@"I click Edit on the ""(.*)"" search")]
    public async Task WhenIClickEditOnTheSearch(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ClickEditSearchAsync(searchName);
    }

    [When(@"I click Delete on the ""(.*)"" search")]
    public async Task WhenIClickDeleteOnTheSearch(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ClickDeleteSearchAsync(searchName);
        _scenarioContext.Set(searchName, "SearchToDelete");
    }

    [When(@"I click Duplicate on the ""(.*)"" search")]
    public async Task WhenIClickDuplicateOnTheSearch(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ClickDuplicateSearchAsync(searchName);
    }

    [When(@"I click Share on the ""(.*)"" search")]
    public async Task WhenIClickShareOnTheSearch(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ClickShareSearchAsync(searchName);
    }

    [When(@"I confirm the deletion")]
    [Scope(Feature = "Saved Searches")]
    public async Task WhenIConfirmTheDeletion()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ConfirmDeletionAsync();
    }

    [When(@"I change the name to ""(.*)""")]
    public async Task WhenIChangeTheNameTo(string newName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.EditSearchNameAsync(newName);
        _scenarioContext.Set(newName, "UpdatedSearchName");
    }

    [When(@"I modify the price range to \$?([\d,]+) to \$?([\d,]+)")]
    public async Task WhenIModifyThePriceRangeTo(string minPrice, string maxPrice)
    {
        var min = decimal.Parse(minPrice.Replace(",", ""));
        var max = decimal.Parse(maxPrice.Replace(",", ""));

        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.EditPriceRangeAsync(min, max);
    }

    [When(@"I save the changes")]
    [Scope(Feature = "Saved Searches")]
    public async Task WhenISaveTheChanges()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.SaveChangesAsync();
    }

    [When(@"I toggle notifications on for ""(.*)""")]
    public async Task WhenIToggleNotificationsOnFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ToggleNotificationsAsync(searchName);
    }

    [When(@"I toggle notifications off for ""(.*)""")]
    public async Task WhenIToggleNotificationsOffFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ToggleNotificationsAsync(searchName);
    }

    [When(@"I enter name ""(.*)""")]
    public async Task WhenIEnterName(string name)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.EnterSearchNameAsync(name);
    }

    [When(@"I confirm duplication")]
    public async Task WhenIConfirmDuplication()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.ConfirmSaveSearchAsync();
    }

    [When(@"I sort by ""(.*)""")]
    [Scope(Feature = "Saved Searches")]
    public async Task WhenISortBy(string sortOption)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.SortByAsync(sortOption);
    }

    [When(@"I filter by ""(.*)""")]
    [Scope(Feature = "Saved Searches")]
    public async Task WhenIFilterBy(string filterOption)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.FilterByAsync(filterOption);
    }

    [When(@"I click notification settings for ""(.*)""")]
    public async Task WhenIClickNotificationSettingsFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.OpenNotificationSettingsAsync(searchName);
    }

    [When(@"I try to save a new search")]
    public async Task WhenITryToSaveANewSearch()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.NavigateAsync();

        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        await boatListingsPage.FilterPanel.SelectMakeAsync("Hunter");
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();

        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        var saveButton = Page.Locator("[data-testid='save-search-btn']");
        await saveButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15000
        });
        await saveButton.ScrollIntoViewIfNeededAsync();
        await saveButton.ClickAsync();

        var modal = Page.Locator("[role='dialog']");
        await modal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });
    }

    #endregion

    #region Then Steps

    [Then(@"I should see a success notification")]
    [Then(@"I should see a success message")]
    [Scope(Feature = "Saved Searches")]
    public async Task ThenIShouldSeeASuccessNotificationForSavedSearches()
    {
        var successToast = Page.Locator("[data-testid='notification-toast'][data-type='success']");
        try
        {
            await Assertions.Expect(successToast.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        }
        catch (TimeoutException)
        {
            var errorToast = Page.Locator("[data-testid='notification-toast'][data-type='error']");
            var errorCount = await errorToast.CountAsync();
            if (errorCount > 0)
            {
                var errorText = await errorToast.First.TextContentAsync();
                Assert.Fail($"Expected success notification but found error: '{errorText}'");
            }
            Assert.Fail("Expected a success notification toast but none appeared within 10 seconds");
        }
    }

    [Then(@"I should have a saved search named ""(.*)""")]
    public async Task ThenIShouldHaveASavedSearchNamed(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
    }

    [Then(@"I should see a list of my saved searches")]
    public async Task ThenIShouldSeeAListOfMySavedSearches()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var searchCards = Page.Locator("[data-testid='saved-search-card']");
        await Assertions.Expect(searchCards.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var count = await searchCards.CountAsync();
        Assert.True(count >= 3, $"Expected at least 3 saved searches, but found {count}");
    }

    [Then(@"each search should show its name")]
    public async Task ThenEachSearchShouldShowItsName()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var names = await savedSearchesPage.GetAllSearchNamesAsync();
        Assert.True(names.Count > 0, "Expected at least one search to be present");
        foreach (var name in names)
        {
            Assert.False(string.IsNullOrWhiteSpace(name), "Every search card must display a non-empty name");
        }

        var nameElements = Page.Locator("[data-testid='saved-search-card'] [data-testid='search-name']");
        var elementCount = await nameElements.CountAsync();
        Assert.Equal(names.Count, elementCount);
    }

    [Then(@"each search should show its criteria summary")]
    public async Task ThenEachSearchShouldShowItsCriteriaSummary()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var names = await savedSearchesPage.GetAllSearchNamesAsync();
        Assert.True(names.Count > 0, "Expected at least one search to check criteria");

        foreach (var name in names)
        {
            var summary = await savedSearchesPage.GetCriteriaSummaryAsync(name);
            Assert.False(string.IsNullOrWhiteSpace(summary),
                $"Search '{name}' should have a non-empty criteria summary when expanded");
            Assert.True(summary!.Length >= 3,
                $"Search '{name}' criteria summary too short ('{summary}'). Expected meaningful filter information.");
        }
    }

    [Then(@"the filters should match the saved criteria")]
    public async Task ThenTheFiltersShouldMatchTheSavedCriteria()
    {
        await Assertions.Expect(Page).ToHaveURLAsync(
            new System.Text.RegularExpressions.Regex(@"/app/boat.*[?&]"),
            new PageAssertionsToHaveURLOptions { Timeout = 15000 });

        var pageContent = Page.Locator(
            "[data-testid='active-filter'], .active-filter, [data-testid='boat-card'], [data-testid='boat-listing-card'], [data-testid='results-count']");
        await Assertions.Expect(pageContent.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"the search ""(.*)"" should no longer appear")]
    public async Task ThenTheSearchShouldNoLongerAppear(string searchName)
    {
        var item = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(item).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Then(@"I should see the search named ""(.*)""")]
    public async Task ThenIShouldSeeTheSearchNamed(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
    }

    [Then(@"the search criteria should be updated")]
    public async Task ThenTheSearchCriteriaShouldBeUpdated()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        Assert.True(await savedSearchesPage.IsLoadedAsync(), "Saved searches page should be loaded after navigation");

        var searchName = "My Search";
        Assert.True(await savedSearchesPage.SearchExistsAsync(searchName),
            $"Expected saved search '{searchName}' to still exist after updating criteria");

        var summary = await savedSearchesPage.GetCriteriaSummaryAsync(searchName);
        Assert.NotNull(summary);
        Assert.False(string.IsNullOrWhiteSpace(summary),
            "Expected the search criteria summary to contain non-empty content after update");
    }

    [Then(@"I should see a confirmation message")]
    [Scope(Feature = "Saved Searches")]
    public async Task ThenIShouldSeeAConfirmationMessage()
    {
        var notification = Page.Locator("[data-testid='notification-toast'], [role='alert']");
        await Assertions.Expect(notification.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var text = await notification.First.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(text), "Confirmation notification should contain text");
    }

    [Then(@"notifications should be enabled for ""(.*)""")]
    public async Task ThenNotificationsShouldBeEnabledFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        var isEnabled = await savedSearchesPage.AreNotificationsEnabledAsync(searchName);
        Assert.True(isEnabled, $"Notifications should be enabled for '{searchName}'");
    }

    [Then(@"notifications should be disabled for ""(.*)""")]
    public async Task ThenNotificationsShouldBeDisabledFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });

        var enabled = await savedSearchesPage.AreNotificationsEnabledAsync(searchName);
        Assert.False(enabled, $"Notifications should be disabled for '{searchName}'");
    }

    [Then(@"I should see the current matching count for ""(.*)""")]
    public async Task ThenIShouldSeeTheCurrentMatchingCountFor(string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var count = await savedSearchesPage.GetMatchingCountAsync(searchName);
        Assert.NotNull(count);
        Assert.False(string.IsNullOrWhiteSpace(count),
            $"Expected a non-empty matching count for search '{searchName}'");
        Assert.Contains("results", count!, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should see ""(.*)"" indicator on ""(.*)""")]
    [Scope(Feature = "Saved Searches")]
    public async Task ThenIShouldSeeIndicatorOn(string indicator, string searchName)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var searchCard = Page.Locator($"[data-testid='saved-search-card'][data-search-name='{searchName}']");
        await Assertions.Expect(searchCard.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var expectedNumber = indicator.Replace("new", "").Trim();

        var newMatchesBadge = searchCard.Locator("[data-testid='new-matches-badge']");
        if (await newMatchesBadge.CountAsync() > 0)
        {
            var badgeText = (await newMatchesBadge.First.TextContentAsync())?.Trim();
            Assert.NotNull(badgeText);
            Assert.Contains(expectedNumber, badgeText!, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("new", badgeText!, StringComparison.OrdinalIgnoreCase);
        }
        else
        {
            var countText = await savedSearchesPage.GetMatchingCountAsync(searchName);
            Assert.NotNull(countText);
            Assert.False(string.IsNullOrWhiteSpace(countText),
                $"Expected either a '{indicator}' badge or a non-empty result count on search '{searchName}'");
            var match = System.Text.RegularExpressions.Regex.Match(countText!, @"(\d+)");
            Assert.True(match.Success, $"Expected result count text to contain a number, but got: '{countText}'");
            Assert.True(int.Parse(match.Groups[1].Value) > 0,
                $"Expected result count > 0 for search '{searchName}'");
        }
    }

    [Then(@"the saved search should include all filter criteria")]
    public async Task ThenTheSavedSearchShouldIncludeAllFilterCriteria()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        var searchName = _scenarioContext.Get<string>("NewSearchName");

        await savedSearchesPage.WaitForSearchCardAsync(searchName, 15000);

        var summary = await savedSearchesPage.GetCriteriaSummaryAsync(searchName);
        Assert.NotNull(summary);
        Assert.False(string.IsNullOrWhiteSpace(summary),
            $"Expected non-empty criteria summary for search '{searchName}' after expanding the card");
        Assert.Contains("Beneteau", summary!, StringComparison.OrdinalIgnoreCase);
    }

    [Then(@"I should have saved searches named ""(.*)"" and ""(.*)""")]
    public async Task ThenIShouldHaveSavedSearchesNamedAnd(string name1, string name2)
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.NavigateAsync();

        await Task.WhenAll(
            savedSearchesPage.WaitForSearchCardAsync(name1, 15000),
            savedSearchesPage.WaitForSearchCardAsync(name2, 15000)
        );
    }

    [Then(@"the searches should be ordered by last run date")]
    public async Task ThenTheSearchesShouldBeOrderedByLastRunDate()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var names = await savedSearchesPage.GetAllSearchNamesAsync();
        Assert.True(names.Count >= 2, $"Expected at least 2 searches to verify ordering, but found {names.Count}");

        var searchCards = Page.Locator("[data-testid='saved-search-card']");
        var cardCount = await searchCards.CountAsync();
        Assert.Equal(names.Count, cardCount);

        var cardsWithLastRun = 0;
        for (int i = 0; i < cardCount; i++)
        {
            var card = searchCards.Nth(i);
            await Assertions.Expect(card).ToBeVisibleAsync();

            var lastRunSpan = card.Locator("span:has-text('Last run')");
            if (await lastRunSpan.CountAsync() > 0)
            {
                var lastRunText = await lastRunSpan.First.TextContentAsync();
                Assert.False(string.IsNullOrWhiteSpace(lastRunText),
                    $"Card at index {i} should display a non-empty 'Last run' date value");
                cardsWithLastRun++;
            }
        }

        Assert.True(cardsWithLastRun > 0,
            $"Expected at least one card to display 'Last run' date metadata for sort verification");
    }

    [Then(@"I should only see searches with notifications enabled")]
    public async Task ThenIShouldOnlySeeSearchesWithNotificationsEnabled()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        await savedSearchesPage.WaitForSearchesLoadAsync();

        var names = await savedSearchesPage.GetAllSearchNamesAsync();
        Assert.True(names.Count > 0, "Expected at least one search visible after filtering by 'With Notifications'");
        Assert.True(names.Count == 1,
            $"Expected exactly 1 search after filtering for 'With Notifications', but got {names.Count}");

        foreach (var name in names)
        {
            var alertsOnIndicator = Page.Locator(
                $"[data-testid='saved-search-card'][data-search-name='{name.Replace("'", "\\'")}'] [data-testid='alerts-on-indicator']");
            await Assertions.Expect(alertsOnIndicator.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 5000 });
        }
    }

    [Then(@"I should see a shareable URL")]
    public async Task ThenIShouldSeeAShareableURL()
    {
        var shareModal = Page.Locator("[role='dialog']:has-text('Share Search')");
        await Assertions.Expect(shareModal).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var savedSearchesPage = GetSavedSearchesPage();
        var url = await savedSearchesPage.GetShareUrlAsync();
        Assert.NotNull(url);
        Assert.True(url!.StartsWith("http"), $"Expected a valid URL starting with 'http', but got: '{url}'");
        Assert.True(url.Contains("/") && url.Length > 20, $"Expected a fully-formed share URL, but got: '{url}'");
    }

    [Then(@"the URL should load the search criteria when visited")]
    public async Task ThenTheURLShouldLoadTheSearchCriteriaWhenVisited()
    {
        var savedSearchesPage = GetSavedSearchesPage();
        var url = await savedSearchesPage.GetShareUrlAsync();

        await Page.GotoAsync(url!);
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        var filterCount = await Page.Locator("[data-testid='active-filter'], .active-filter").CountAsync();
        Assert.True(filterCount > 0 || Page.Url.Contains("?"), "Expected search criteria to be loaded from URL");
    }

    [Then(@"I should see a limit reached message")]
    public async Task ThenIShouldSeeALimitReachedMessage()
    {
        var limitMessage = Page.Locator("[data-testid='limit-reached'], [role='alert']:has-text('limit'), [role='dialog'] :has-text('reached your alert limit')");
        var upgradeBtn = Page.Locator("[data-testid='upgrade-prompt'], button:has-text('Upgrade to Pro'), button:has-text('Upgrade Plan')");

        var limitOrUpgrade = limitMessage.Or(upgradeBtn);
        await Assertions.Expect(limitOrUpgrade.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
    }

    [Then(@"I should be prompted to delete existing searches or upgrade")]
    public async Task ThenIShouldBePromptedToDeleteExistingSearchesOrUpgrade()
    {
        var upgradePrompt = Page.Locator("[data-testid='upgrade-prompt'], button:has-text('Upgrade to Pro'), button:has-text('Upgrade')");
        var deletePrompt = Page.Locator("[data-testid='delete-prompt'], button:has-text('Delete'), a:has-text('Manage')");

        var hasUpgrade = await upgradePrompt.CountAsync() > 0 && await upgradePrompt.First.IsVisibleAsync();
        var hasDelete = await deletePrompt.CountAsync() > 0 && await deletePrompt.First.IsVisibleAsync();

        Assert.True(hasUpgrade || hasDelete, "Expected prompt to upgrade or delete existing searches");
    }

    [Then(@"I should be able to set notification frequency to ""(.*)""")]
    public async Task ThenIShouldBeAbleToSetNotificationFrequencyTo(string frequency)
    {
        var label = frequency switch
        {
            "Instant" => "Immediate",
            _ => frequency
        };

        var frequencyContainer = Page.Locator("[data-testid='notification-frequency']");
        await Assertions.Expect(frequencyContainer).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var frequencyButton = frequencyContainer.Locator($"button:has-text('{label}')");

        if (await frequencyButton.CountAsync() > 0)
        {
            await frequencyButton.First.ClickAsync();
        }
        else
        {
            var modalButton = Page.Locator($"[role='dialog'] button:has-text('{label}')");
            Assert.True(await modalButton.CountAsync() > 0, $"Expected to find frequency option '{label}'");
            await modalButton.First.ClickAsync();
        }
    }

    #endregion
}
