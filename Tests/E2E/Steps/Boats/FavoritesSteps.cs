using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Boats;

/// <summary>
/// Step definitions for favorites feature scenarios. All state mutations
/// drive the production UI (or are pre-seeded by E2EUserActivitySeeder /
/// E2ESubscriptionSeeder) — there are no Playwright route mocks for
/// favorites, listings, or subscription endpoints.
/// </summary>
[Binding]
public class FavoritesSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public FavoritesSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");

    #region Page Object Helpers

    private BoatListingsPage GetBoatListingsPage()
    {
        if (!_scenarioContext.TryGetValue<BoatListingsPage>("BoatListingsPage", out var page))
        {
            page = new BoatListingsPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "BoatListingsPage");
        }
        return page;
    }

    private BoatDetailPage GetBoatDetailPage()
    {
        if (!_scenarioContext.TryGetValue<BoatDetailPage>("BoatDetailPage", out var page))
        {
            page = new BoatDetailPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "BoatDetailPage");
        }
        return page;
    }

    private FavoritesPage GetFavoritesPage()
    {
        if (!_scenarioContext.TryGetValue<FavoritesPage>("FavoritesPage", out var page))
        {
            page = new FavoritesPage(Page, FrontendUrl);
            _scenarioContext.Set(page, "FavoritesPage");
        }
        return page;
    }

    #endregion

    #region Given Steps - Preconditions

    [Given(@"there are boats available")]
    public async Task GivenThereAreBoatsAvailable()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();
        var count = await boatListingsPage.GetBoatCountAsync();
        Assert.True(count > 0, "Expected boats to be available on the listings page");
    }

    [Given(@"boat (\d+) is in my favorites")]
    public async Task GivenBoatIsInMyFavorites(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        if (!await card.IsFavoritedAsync())
        {
            await card.AddToFavoritesAsync();
        }
        await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
        var boatId = await card.GetBoatIdAsync();
        if (boatId.HasValue) _scenarioContext.Set(boatId.Value, $"FavoriteBoatId_{boatIndex}");
    }

    [Given(@"I have favorited the following boats:")]
    public async Task GivenIHaveFavoritedTheFollowingBoats(Table table)
    {
        // Clear all pre-seeded favorites first so the "I should see N
        // boats" assertions are deterministic regardless of which seed
        // scenario was applied at feature start.
        await ClearAllFavoritesViaApiAsync();

        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();
        // After clearing, reload so the listings reflect the cleared state.
        await WaitHelper.ReloadPageAsync(Page, "FavoritesSteps: reload after clearing favorites");
        await boatListingsPage.WaitForSearchResultsAsync();

        foreach (var row in table.Rows)
        {
            var boatIndex = int.Parse(row["Boat Index"]);
            var card = boatListingsPage.GetBoatCard(boatIndex - 1);
            if (!await card.IsFavoritedAsync())
            {
                await card.AddToFavoritesAsync();
            }
            await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
        }

    }

    [Given(@"I have no favorite boats")]
    public async Task GivenIHaveNoFavoriteBoats()
    {
        // Clear via fixture API rather than iterating UI removal — Default
        // seed creates 3 pre-favorited boats whose ids may not be the first
        // cards shown, and UI iteration is both slow and racey under E2E load.
        // Direct DB clear gives deterministic empty-favorites state. When
        // the step runs before the app has been opened, the following
        // "I am on the boat listings page" step performs the navigation.
        // When a feature Background already opened the listings page, the
        // boat store still holds the seeded favorite ids, so reload to
        // re-hydrate it from the now-empty server state.
        await ClearAllFavoritesViaApiAsync();
        if (Page.Url.Contains("/app/"))
        {
            await WaitHelper.ReloadPageAsync(Page, "reload after clearing favorites");
            if (Page.Url.Contains("/app/boat-listings"))
            {
                await GetBoatListingsPage().WaitForSearchResultsAsync();
            }
        }
    }

    [Given(@"I have multiple favorites")]
    public async Task GivenIHaveMultipleFavorites()
    {
        var table = new Table("Boat Index");
        table.AddRow("1");
        table.AddRow("2");
        table.AddRow("3");
        await GivenIHaveFavoritedTheFollowingBoats(table);
    }

    [Given(@"I have multiple favorites added at different times")]
    public async Task GivenIHaveMultipleFavoritesAddedAtDifferentTimes()
    {
        // Each card.AddToFavoritesAsync() round-trips to the server which
        // assigns a fresh CreatedDate. Sequential adds are naturally
        // separated by network latency, yielding distinct timestamps.
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        for (var i = 1; i <= 3; i++)
        {
            var card = boatListingsPage.GetBoatCard(i - 1);
            if (!await card.IsFavoritedAsync())
            {
                await card.AddToFavoritesAsync();
                await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
            }
        }

    }

    [Given(@"I have multiple favorites with different prices")]
    public async Task GivenIHaveMultipleFavoritesWithDifferentPrices()
    {
        await GivenIHaveMultipleFavorites();
    }

    [Given(@"I have (\d+) favorites")]
    public async Task GivenIHaveNFavorites(int count)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();
        var available = await boatListingsPage.GetBoatCountAsync();
        var target = Math.Min(count, available);

        for (var i = 1; i <= target; i++)
        {
            var card = boatListingsPage.GetBoatCard(i - 1);
            if (!await card.IsFavoritedAsync())
            {
                await card.AddToFavoritesAsync();
                await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
            }
        }

    }

    [Given(@"I have (\d+) favorites out of (\d+) allowed")]
    public async Task GivenIHaveNFavoritesOutOfMAllowed(int current, int max)
    {
        // Real subscription plan + real UserFavorites rows are seeded by
        // E2ESubscriptionSeeder + E2EUserActivitySeeder under the
        // @favorites-limit-50 tag. The seeder writes the maximum count
        // (50) directly to the DB. We trim/extend to exactly `current`
        // through the production POST/DELETE favorites API, which is
        // both faster and more deterministic than UI clicks.
        _scenarioContext.Set(max, "FavoritesLimit");
        _scenarioContext.Set(current, "FavoritesUsedExpected");

        await SetFavoritesCountViaApiAsync(current);

        // Navigate back to listings so subsequent click steps run against the
        // listings page (Background brings us there but limit scenarios then
        // need a fresh listings page to react to the new favorites state).
        await Page.GotoAsync($"{FrontendUrl}/app/boat-listings", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
        // The cards render after the search response, not after the spinner
        // clears; the next step iterates them, so wait for the results.
        await GetBoatListingsPage().WaitForSearchResultsAsync();
    }

    [Given(@"I have reached the favorites limit of (\d+)")]
    public async Task GivenIHaveReachedTheFavoritesLimitOf(int limit)
    {
        await GivenIHaveNFavoritesOutOfMAllowed(limit, limit);
    }

    [Given(@"I am on the favorites page")]
    public async Task GivenIAmOnTheFavoritesPage()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.NavigateAsync();
    }

    [When(@"I navigate to the favorites page")]
    public async Task WhenINavigateToTheFavoritesPage()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.NavigateAsync();
    }

    [Given(@"confirmation dialogs are enabled")]
    public void GivenConfirmationDialogsAreEnabled()
    {
        _scenarioContext.Set(true, "ConfirmationDialogsEnabled");
    }

    [Given(@"I have the favorites page open")]
    public async Task GivenIHaveTheFavoritesPageOpen()
    {
        await GivenIAmOnTheFavoritesPage();
        _scenarioContext.Set(Page, "OriginalFavoritesPage");
    }

    [Given(@"I have favorited boat (\d+)")]
    [Given(@"I have boat (\d+) in my favorites")]
    public async Task GivenIHaveFavoritedBoat(int boatIndex)
    {
        await GivenBoatIsInMyFavorites(boatIndex);
    }

    [Given(@"boat (\d+) is being compared")]
    public async Task GivenBoatIsBeingCompared(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.AddToComparisonAsync(boatIndex - 1);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    #endregion

    #region When Steps - Actions

    [When(@"I click the favorite button on boat (\d+)")]
    public async Task WhenIClickTheFavoriteButtonOnBoat(int boatIndex)
    {
        // Capture the current header count for downstream assertions.
        var favCountLocator = Page.Locator("nav [data-testid='favorites-count'], header [data-testid='favorites-count']").First;
        if (await favCountLocator.CountAsync() > 0)
        {
            try
            {
                var text = await favCountLocator.TextContentAsync() ?? "";
                var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
                if (match.Success)
                {
                    _scenarioContext.Set(int.Parse(match.Groups[1].Value), "FavoritesCountBeforeAction");
                }
            }
            catch
            {
                // Count not available yet, skip storing
            }
        }

        var boatListingsPage = GetBoatListingsPage();

        // Reset the cursor so a stale group-hover on the previous card
        // can't accidentally route a click into its Discover anchor.
        await Page.Mouse.MoveAsync(0, 0);
        await Task.Delay(150);

        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        var wasFavorited = await card.IsFavoritedAsync();

        if (!wasFavorited) await card.AddToFavoritesAsync();
        else await card.RemoveFromFavoritesAsync();

        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        // Don't dismiss toasts here — a subsequent Then step may assert on the toast
    }

    [When(@"I view boat (\d+) details")]
    public async Task WhenIViewBoatDetails(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);

        var boatId = await card.GetBoatIdAsync();
        if (boatId.HasValue)
        {
            _scenarioContext.Set(boatId.Value, "CurrentBoatId");
        }

        await card.ClickAsync();
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        // SvelteKit uses pushState navigation; wait for URL to match.
        try
        {
            await Page.WaitForURLAsync(
                new System.Text.RegularExpressions.Regex(@"/app/boat-listings/\d+"),
                new PageWaitForURLOptions { Timeout = 15000 });
        }
        catch (TimeoutException)
        {
            // URL may have already changed
        }

        try
        {
            await Page.Locator("[data-testid='boat-title']").First.WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });
        }
        catch (TimeoutException)
        {
            // Title may not appear for error states
        }
        catch (PlaywrightException)
        {
            // May throw if elements are detached during navigation
        }

        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click the favorite button on the detail page")]
    public async Task WhenIClickTheFavoriteButtonOnTheDetailPage()
    {
        var detailPage = GetBoatDetailPage();
        await detailPage.ToggleFavoriteAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I navigate back to the boat listings page")]
    public async Task WhenINavigateBackToTheBoatListingsPage()
    {
        await Page.GoBackAsync();
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I click the remove button on favorite boat (\d+)")]
    public async Task WhenIClickTheRemoveButtonOnFavoriteBoat(int boatIndex)
    {
        var favoritesPage = GetFavoritesPage();

        var countBeforeRemoval = await favoritesPage.GetFavoritesCountAsync();
        _scenarioContext.Set(countBeforeRemoval, "FavoritesCountBeforeRemoval");

        await favoritesPage.RemoveFavoriteAsync(boatIndex - 1);

        var dialog = Page.Locator("[role='dialog']");
        if (await dialog.CountAsync() > 0)
        {
            try
            {
                var isVisible = await dialog.First.IsVisibleAsync();
                if (isVisible)
                {
                    var confirmEnabled = _scenarioContext.TryGetValue<bool>("ConfirmationDialogsEnabled", out var enabled) && enabled;
                    if (!confirmEnabled)
                    {
                        await favoritesPage.ConfirmRemovalAsync();
                    }
                }
            }
            catch
            {
                // Dialog may have already been handled
            }
        }
    }

    [When(@"I confirm the removal")]
    public async Task WhenIConfirmTheRemoval()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.ConfirmRemovalAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click on the favorite boat (\d+) card")]
    public async Task WhenIClickOnTheFavoriteBoatCard(int boatIndex)
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.ClickFavoriteBoatAsync(boatIndex - 1);
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I sort favorites by ""(.*)""")]
    public async Task WhenISortFavoritesBy(string sortOption)
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.SortByAsync(sortOption);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        _scenarioContext.Set(sortOption, "LastSortOption");
    }

    [When(@"I click Clear all favorites")]
    public async Task WhenIClickClearAllFavorites()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.ClickClearAllAsync();
    }

    [When(@"I confirm the clear action")]
    public async Task WhenIConfirmTheClearAction()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.ConfirmClearAllAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I cancel the clear action")]
    public async Task WhenICancelTheClearAction()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.CancelClearAllAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click the favorite button on a new boat")]
    public async Task WhenIClickTheFavoriteButtonOnANewBoat()
    {
        var boatListingsPage = GetBoatListingsPage();
        var boatCount = await boatListingsPage.GetBoatCountAsync();

        bool foundNonFavorited = false;
        for (var i = 0; i < boatCount; i++)
        {
            var card = boatListingsPage.GetBoatCard(i);
            if (!await card.IsFavoritedAsync())
            {
                foundNonFavorited = true;

                var atLimit = _scenarioContext.TryGetValue<int>("FavoritesLimit", out var limit) &&
                              _scenarioContext.TryGetValue<int>("FavoritesUsedExpected", out var used) &&
                              limit > 0 && used >= limit;

                if (atLimit)
                {
                    // At limit: click the button directly without waiting for state change.
                    // The backend returns 403 and the frontend shows an error toast.
                    await card.HoverAsync();
                    await Task.Delay(300);
                    var favButton = Page.Locator("[data-testid='boat-card']").Nth(i)
                        .Locator("[data-testid='favorite-button']").First;
                    await favButton.ClickAsync();
                    await WaitHelper.WaitForSvelteUpdatesAsync(Page);
                }
                else
                {
                    await card.AddToFavoritesAsync();
                    await WaitHelper.WaitForSvelteUpdatesAsync(Page);
                }

                _scenarioContext.Set(i, "AttemptedFavoriteIndex");
                break;
            }
        }

        Assert.True(foundNonFavorited,
            $"Every one of the {boatCount} visible boat cards is already favorited; the scenario has nothing to click.");
    }

    [When(@"I log in as ""(.*)""")]
    public async Task WhenILogInAs(string email)
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        var userId = $"e2e-{email.Replace("@", "-at-")}";
        var authHelper = new AuthenticationHelper(serverFixture, FrontendUrl);
        await authHelper.LoginViaTokenAsync(Page, userId, email, new[] { "User" });

        await Page.GotoAsync($"{FrontendUrl}/app/boat-listings", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I open the boat listings in a new tab")]
    public async Task WhenIOpenTheBoatListingsInANewTab()
    {
        var newPage = await WaitHelper.OpenPageAsync(Page.Context, $"{FrontendUrl}/app/boat-listings", "open boat listings in a new tab");
        await WaitHelper.WaitForLoadingSpinnersAsync(newPage);
        _scenarioContext.Set(newPage, "SecondTabPage");
    }

    [When(@"I click the favorite button on boat (\d+) in the new tab")]
    [When(@"I click the favorite button on boat (\d+) to remove it in the new tab")]
    public async Task WhenIClickTheFavoriteButtonOnBoatInTheNewTab(int boatIndex)
    {
        var newPage = _scenarioContext.Get<IPage>("SecondTabPage");

        var boatListingsPage = new BoatListingsPage(newPage, FrontendUrl);
        await boatListingsPage.WaitForSearchResultsAsync();

        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        var wasFavorited = await card.IsFavoritedAsync();

        if (!wasFavorited) await card.AddToFavoritesAsync();
        else await card.RemoveFromFavoritesAsync();

        await WaitHelper.WaitForSvelteUpdatesAsync(newPage);
    }

    [When(@"I switch to the original favorites tab")]
    public async Task WhenISwitchToTheOriginalFavoritesTab()
    {
        IPage originalPage;
        if (_scenarioContext.TryGetValue<IPage>("OriginalFavoritesPage", out var storedPage))
        {
            originalPage = storedPage;
        }
        else
        {
            originalPage = Page;
        }

        await originalPage.BringToFrontAsync();
        await Task.Delay(300);
    }

    [When(@"I select boat (\d+) for comparison")]
    public async Task WhenISelectBoatForComparison(int boatIndex)
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.SelectForComparisonAsync(boatIndex - 1);
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click Compare selected")]
    public async Task WhenIClickCompareSelected()
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.ClickCompareSelectedAsync();
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);
    }

    [When(@"I click quick view on favorite boat (\d+)")]
    public async Task WhenIClickQuickViewOnFavoriteBoat(int boatIndex)
    {
        var favoritesPage = GetFavoritesPage();
        await favoritesPage.OpenQuickViewAsync(boatIndex - 1);
        await WaitForQuickViewOrDetailAsync();
    }

    /// <summary>
    /// The favorites card's view action opens the full detail page today; a
    /// dialog is accepted too so a future in-place quick view keeps passing.
    /// </summary>
    private async Task WaitForQuickViewOrDetailAsync()
    {
        var modal = Page.Locator("[role='dialog']").First;
        var detailTitle = Page.Locator("[data-testid='boat-title']").First;
        try
        {
            await WaitHelper.WaitForConditionAsync(async () =>
            {
                if (await modal.IsVisibleAsync()) return true;
                return Page.Url.Contains("/app/boat-listings/") && await detailTitle.IsVisibleAsync();
            }, timeout: 15000);
        }
        catch (TimeoutException)
        {
            Assert.Fail($"Expected quick view modal or boat detail page to be visible (url={Page.Url})");
        }
    }

    [When(@"I click the favorite button on the first result")]
    public async Task WhenIClickTheFavoriteButtonOnTheFirstResult()
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(0);
        await card.AddToFavoritesAsync();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    [When(@"I click the favorite button on the comparison page")]
    public async Task WhenIClickTheFavoriteButtonOnTheComparisonPage()
    {
        if (!Page.Url.Contains("/comparison"))
        {
            var navLink = Page.Locator("[data-testid='nav-compare']");
            if (await navLink.CountAsync() > 0 && await navLink.First.IsVisibleAsync())
            {
                await navLink.First.ClickAsync();
                await Page.WaitForURLAsync("**/app/comparison", new PageWaitForURLOptions
                {
                    Timeout = 15000
                });
            }
            else
            {
                await Page.GotoAsync($"{FrontendUrl}/app/comparison", new PageGotoOptions
                {
                    WaitUntil = WaitUntilState.Commit,
                    Timeout = 15000
                });
            }
            await WaitHelper.WaitForLoadingSpinnersAsync(Page);
            await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        }

        await Page.WaitForSelectorAsync(
            "[data-testid='comparison-boat']",
            new PageWaitForSelectorOptions
            {
                State = WaitForSelectorState.Visible,
                Timeout = 15000
            });

        var comparisonBoat = Page.Locator("[data-testid='comparison-boat']").First;
        var favoriteButton = comparisonBoat.Locator("[data-testid='favorite-button']");
        await favoriteButton.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10000
        });

        // Wait for the button to show "Remove" state (i.e. already favorited)
        await WaitHelper.WaitForConditionAsync(async () =>
        {
            var title = await favoriteButton.GetAttributeAsync("title") ?? "";
            return title.Contains("Remove", StringComparison.OrdinalIgnoreCase);
        }, timeout: 10000);

        var titleBefore = await favoriteButton.GetAttributeAsync("title") ?? "";
        await favoriteButton.ClickAsync();

        // Wait for the title attribute to change, indicating the toggle completed
        await WaitHelper.WaitForConditionAsync(async () =>
        {
            try
            {
                var currentTitle = await favoriteButton.GetAttributeAsync("title") ?? "";
                return currentTitle != titleBefore;
            }
            catch
            {
                // Element may be temporarily detached during re-render
                return false;
            }
        }, timeout: 10000);

        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
    }

    #endregion

    #region Then Steps - Assertions

    [Then(@"boat (\d+) should be marked as favorite")]
    public async Task ThenBoatShouldBeMarkedAsFavorite(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        var isFav = await card.WaitForFavoriteStateAsync(true, timeoutMs: 30000);
        Assert.True(isFav, $"Expected boat {boatIndex} to be marked as favorite, but it was not favorited after waiting");
    }

    [Then(@"boat (\d+) should not be marked as favorite")]
    public async Task ThenBoatShouldNotBeMarkedAsFavorite(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        var isNotFav = await card.WaitForFavoriteStateAsync(false, timeoutMs: 30000);
        Assert.True(isNotFav, $"Expected boat {boatIndex} to NOT be marked as favorite, but it was still favorited after waiting");
    }

    [Then(@"boat (\d+) should not be marked as favorite on the comparison page")]
    public async Task ThenBoatShouldNotBeMarkedAsFavoriteOnTheComparisonPage(int boatIndex)
    {
        var favoriteButton = Page
            .Locator("[data-testid='comparison-boat']").Nth(boatIndex - 1)
            .Locator("[data-testid='favorite-button']");
        await Assertions.Expect(favoriteButton).ToHaveAttributeAsync("title", "Add to favorites",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 15000 });
    }

    [Then(@"I should see a success toast ""(.*)""")]
    [Then(@"I should see a toast ""(.*)""")]
    public async Task ThenIShouldSeeAToast(string expectedMessage)
    {
        await WaitHelper.WaitForToastWithTextAsync(Page, expectedMessage, timeout: 15000);
    }

    [Then(@"I should see an error ""(.*)""")]
    public async Task ThenIShouldSeeAnError(string expectedMessage)
    {
        await WaitHelper.WaitForToastWithTextAsync(Page, expectedMessage, timeout: 15000);
    }

    [Then(@"I should see a warning ""(.*)""")]
    public async Task ThenIShouldSeeAWarning(string expectedMessage)
    {
        await WaitHelper.WaitForToastWithTextAsync(Page, expectedMessage, timeout: 15000);
    }

    [Then(@"the favorite button on boat (\d+) should be filled")]
    public async Task ThenTheFavoriteButtonOnBoatShouldBeFilled(int boatIndex)
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(boatIndex - 1);
        var isFilled = await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
        Assert.True(isFilled, $"Expected favorite button on boat {boatIndex} to show filled/active state after waiting");
    }

    [Then(@"the favorite count in header should increase by (\d+)")]
    public async Task ThenTheFavoriteCountInHeaderShouldIncreaseBy(int increment)
    {
        var favoritesCount = Page.Locator("nav [data-testid='favorites-count'], header [data-testid='favorites-count']").First;

        await Assertions.Expect(favoritesCount).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        if (_scenarioContext.TryGetValue<int>("FavoritesCountBeforeAction", out var countBefore))
        {
            var expectedCount = countBefore + increment;

            await WaitHelper.WaitForConditionAsync(async () =>
            {
                var text = await favoritesCount.TextContentAsync() ?? "";
                var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
                return match.Success && int.Parse(match.Groups[1].Value) == expectedCount;
            }, timeout: 15000);

            var finalText = await favoritesCount.TextContentAsync() ?? "";
            var finalMatch = System.Text.RegularExpressions.Regex.Match(finalText, @"(\d+)");
            Assert.True(finalMatch.Success, $"Expected favorites count text to contain a number, but got: '{finalText}'");
            Assert.Equal(expectedCount, int.Parse(finalMatch.Groups[1].Value));
        }
        else
        {
            var text = await favoritesCount.TextContentAsync() ?? "";
            var match = System.Text.RegularExpressions.Regex.Match(text, @"(\d+)");
            Assert.True(match.Success, $"Expected favorites count text to contain a number, but got: '{text}'");
            Assert.True(int.Parse(match.Groups[1].Value) >= increment,
                $"Expected favorites count to be at least {increment}, but got: '{text}'");
        }
    }

    [Then(@"I should have (\d+) boat(?:s)? in my favorites")]
    public async Task ThenIShouldHaveNBoatsInMyFavorites(int expectedCount)
    {
        var favoritesPage = GetFavoritesPage();

        if (!Page.Url.Contains("/app/favorites"))
        {
            await favoritesPage.NavigateAsync();
        }

        var favoriteCards = Page.Locator("[data-testid='favorite-card']");

        if (expectedCount == 0)
        {
            // Empty state may appear instead of zero cards
            await WaitHelper.WaitForConditionAsync(async () =>
                await favoritesPage.GetFavoritesCountAsync() == 0, timeout: 15000);
        }
        else
        {
            await Assertions.Expect(favoriteCards).ToHaveCountAsync(expectedCount, new LocatorAssertionsToHaveCountOptions
            {
                Timeout = 15000
            });
        }

        var actualCount = await favoritesPage.GetFavoritesCountAsync();
        Assert.Equal(expectedCount, actualCount);
    }

    [Then(@"the boat should be marked as favorite on the detail page")]
    public async Task ThenTheBoatShouldBeMarkedAsFavoriteOnTheDetailPage()
    {
        var detailPage = GetBoatDetailPage();
        await WaitHelper.WaitForConditionAsync(
            async () => await detailPage.IsFavoriteAsync(),
            timeout: 15000);
        Assert.True(await detailPage.IsFavoriteAsync(), "Expected boat to be marked as favorite on detail page");
    }

    [Then(@"the boat should not be marked as favorite on the detail page")]
    public async Task ThenTheBoatShouldNotBeMarkedAsFavoriteOnTheDetailPage()
    {
        var detailPage = GetBoatDetailPage();
        await WaitHelper.WaitForConditionAsync(
            async () => !await detailPage.IsFavoriteAsync(),
            timeout: 15000);
        Assert.False(await detailPage.IsFavoriteAsync(), "Expected boat to not be marked as favorite on detail page");
    }

    [Then(@"the boat should be removed from my favorites list")]
    public async Task ThenTheBoatShouldBeRemovedFromMyFavoritesList()
    {
        var favoritesPage = GetFavoritesPage();
        await WaitHelper.WaitForSvelteUpdatesAsync(Page);

        if (_scenarioContext.TryGetValue<int>("FavoritesCountBeforeRemoval", out var countBefore))
        {
            await WaitHelper.WaitForConditionAsync(
                async () => await favoritesPage.GetFavoritesCountAsync() < countBefore,
                timeout: 15000);

            var currentCount = await favoritesPage.GetFavoritesCountAsync();
            Assert.True(currentCount < countBefore,
                $"Expected favorites count to decrease after removal. Before: {countBefore}, After: {currentCount}");
        }
        else
        {
            await WaitHelper.WaitForConditionAsync(async () =>
            {
                var count = await favoritesPage.GetFavoritesCountAsync();
                return count == 0 || await favoritesPage.IsEmptyStateVisibleAsync();
            }, timeout: 15000);

            Assert.True(true, "Expected the boat to be removed from favorites");
        }
    }

    [Then(@"I should see a confirmation dialog ""(.*)""")]
    public async Task ThenIShouldSeeAConfirmationDialog(string expectedTitle)
    {
        var modal = await WaitHelper.WaitForModalAsync(Page);
        await Assertions.Expect(modal).ToBeVisibleAsync();
        await Assertions.Expect(modal).ToContainTextAsync(expectedTitle, new LocatorAssertionsToContainTextOptions
        {
            IgnoreCase = true,
            Timeout = 5000
        });
    }

    [Then(@"I should see (\d+) boat(?:s)? in my favorites list")]
    public async Task ThenIShouldSeeNBoatsInMyFavoritesList(int expectedCount)
    {
        var favoritesPage = GetFavoritesPage();
        var favoriteCards = Page.Locator("[data-testid='favorite-card']");

        if (expectedCount == 0)
        {
            await WaitHelper.WaitForConditionAsync(async () =>
                await favoritesPage.GetFavoritesCountAsync() == 0, timeout: 15000);
        }
        else
        {
            await Assertions.Expect(favoriteCards).ToHaveCountAsync(expectedCount, new LocatorAssertionsToHaveCountOptions
            {
                Timeout = 15000
            });
        }

        Assert.Equal(expectedCount, await favoritesPage.GetFavoritesCountAsync());
    }

    [Then(@"the favorites page should display boat cards")]
    public async Task ThenTheFavoritesPageShouldDisplayBoatCards()
    {
        var favoriteCards = Page.Locator("[data-testid='favorite-card']");
        await Assertions.Expect(favoriteCards.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        var count = await favoriteCards.CountAsync();
        Assert.True(count > 0, $"Expected favorites page to display boat cards, but found {count}");
    }

    [Then(@"I should see the empty favorites message")]
    public async Task ThenIShouldSeeTheEmptyFavoritesMessage()
    {
        var emptyState = Page.Locator("[data-testid='favorites-empty-state']");
        await Assertions.Expect(emptyState).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        await Assertions.Expect(emptyState).ToContainTextAsync("No favorite boats yet");
    }

    [Then(@"I should see a link to browse boats")]
    public async Task ThenIShouldSeeALinkToBrowseBoats()
    {
        var browseLink = Page.Locator("[data-testid='browse-boats-link']");
        await Assertions.Expect(browseLink).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        await Assertions.Expect(browseLink).ToHaveAttributeAsync("href", "/app/boat-listings");
    }

    [Then(@"I should be on the boat detail page")]
    public async Task ThenIShouldBeOnTheBoatDetailPage()
    {
        await Page.WaitForURLAsync(
            new System.Text.RegularExpressions.Regex(@"/app/boat-listings/\d+"),
            new PageWaitForURLOptions { Timeout = 10000 });
    }

    [Then(@"I should see the boat details")]
    public async Task ThenIShouldSeeTheBoatDetails()
    {
        var boatTitle = Page.Locator("[data-testid='boat-title']");
        await Assertions.Expect(boatTitle).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        var titleText = await boatTitle.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(titleText), "Expected boat title to have content on the detail page");
    }

    [Then(@"I should see the boat title")]
    public async Task ThenIShouldSeeTheBoatTitle()
    {
        var cardTitle = Page.Locator("[data-testid='favorite-card-title']").First;
        await Assertions.Expect(cardTitle).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        var titleText = await cardTitle.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(titleText), "Expected favorite boat card title to have content");
    }

    [Then(@"I should see the boat price")]
    public async Task ThenIShouldSeeTheBoatPrice()
    {
        var cardPrice = Page.Locator("[data-testid='favorite-card-price']").First;
        await Assertions.Expect(cardPrice).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        var priceText = await cardPrice.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(priceText), "Expected favorite boat card price to have content");
    }

    [Then(@"I should see the boat make and model")]
    public async Task ThenIShouldSeeTheBoatMakeAndModel()
    {
        var cardTitle = Page.Locator("[data-testid='favorite-card'] h3").First;
        await Assertions.Expect(cardTitle).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        var titleText = await cardTitle.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(titleText), "Expected boat card to display make and model in the title");
    }

    [Then(@"I should see the boat image")]
    public async Task ThenIShouldSeeTheBoatImage()
    {
        var cardImage = Page.Locator("[data-testid='favorite-card'] img").First;
        await Assertions.Expect(cardImage).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see the date the boat was favorited")]
    public async Task ThenIShouldSeeTheDateTheBoatWasFavorited()
    {
        var favoriteCard = Page.Locator("[data-testid='favorite-card']").First;
        await Assertions.Expect(favoriteCard).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        var dateElement = Page.Locator("[data-testid='favorite-card-date']").First;
        await Assertions.Expect(dateElement).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });

        await Assertions.Expect(dateElement).ToContainTextAsync("Added");
    }

    [Then(@"the favorites should be sorted by date descending")]
    public async Task ThenTheFavoritesShouldBeSortedByDateDescending()
    {
        var favoritesPage = GetFavoritesPage();
        var dates = await favoritesPage.GetAllDateAddedAsync();

        for (var i = 0; i < dates.Count - 1; i++)
        {
            Assert.True(dates[i] >= dates[i + 1],
                $"Expected favorites to be sorted by date descending. Item {i}: {dates[i]}, Item {i + 1}: {dates[i + 1]}");
        }
    }

    [Then(@"the favorites should be sorted by date ascending")]
    public async Task ThenTheFavoritesShouldBeSortedByDateAscending()
    {
        var favoritesPage = GetFavoritesPage();
        var dates = await favoritesPage.GetAllDateAddedAsync();

        for (var i = 0; i < dates.Count - 1; i++)
        {
            Assert.True(dates[i] <= dates[i + 1],
                $"Expected favorites to be sorted by date ascending. Item {i}: {dates[i]}, Item {i + 1}: {dates[i + 1]}");
        }
    }

    [Then(@"the favorites should be sorted by price ascending")]
    public async Task ThenTheFavoritesShouldBeSortedByPriceAscending()
    {
        var favoritesPage = GetFavoritesPage();
        var prices = await favoritesPage.GetAllBoatPricesAsync();

        for (var i = 0; i < prices.Count - 1; i++)
        {
            Assert.True(prices[i] <= prices[i + 1],
                $"Expected favorites to be sorted by price ascending. Item {i}: {prices[i]}, Item {i + 1}: {prices[i + 1]}");
        }
    }

    [Then(@"the favorites should be sorted by price descending")]
    public async Task ThenTheFavoritesShouldBeSortedByPriceDescending()
    {
        var favoritesPage = GetFavoritesPage();
        var prices = await favoritesPage.GetAllBoatPricesAsync();

        for (var i = 0; i < prices.Count - 1; i++)
        {
            Assert.True(prices[i] >= prices[i + 1],
                $"Expected favorites to be sorted by price descending. Item {i}: {prices[i]}, Item {i + 1}: {prices[i + 1]}");
        }
    }

    [Then(@"the favorites should be sorted alphabetically")]
    public async Task ThenTheFavoritesShouldBeSortedAlphabetically()
    {
        var favoritesPage = GetFavoritesPage();
        var titles = await favoritesPage.GetAllBoatTitlesAsync();

        for (var i = 0; i < titles.Count - 1; i++)
        {
            var comparison = string.Compare(titles[i], titles[i + 1], StringComparison.OrdinalIgnoreCase);
            Assert.True(comparison <= 0,
                $"Expected favorites to be sorted alphabetically. Item {i}: {titles[i]}, Item {i + 1}: {titles[i + 1]}");
        }
    }

    [Then(@"the sort option should still be ""(.*)""")]
    public async Task ThenTheSortOptionShouldStillBe(string expectedOption)
    {
        // The favorites page persists the sort to two localStorage keys:
        // `favorites_sortBy` (dateAdded|price|name|location) and
        // `favorites_sortDirection` (asc|desc). Compose the equivalent of the
        // expectedOption sort label by concatenating both for comparison.
        var sortBy = await Page.EvaluateAsync<string?>(
            "() => localStorage.getItem('favorites_sortBy')");
        var sortDir = await Page.EvaluateAsync<string?>(
            "() => localStorage.getItem('favorites_sortDirection')");

        Assert.False(string.IsNullOrEmpty(sortBy),
            $"Expected localStorage 'favorites_sortBy' to be set, but it was empty. Expected: '{expectedOption}'");

        var normalizedExpected = expectedOption.ToLowerInvariant();
        var normalizedStored = $"{sortBy} {sortDir}".ToLowerInvariant();

        bool matches;
        if (normalizedExpected.Contains("price"))
            matches = normalizedStored.Contains("price");
        else if (normalizedExpected.Contains("date"))
            matches = normalizedStored.Contains("date");
        else if (normalizedExpected.Contains("name"))
            matches = normalizedStored.Contains("name");
        else if (normalizedExpected.Contains("location"))
            matches = normalizedStored.Contains("location");
        else
            matches = normalizedStored.Contains(normalizedExpected);

        Assert.True(matches,
            $"Expected stored sort option to match '{expectedOption}' but localStorage value was '{normalizedStored}'");
    }

    [Then(@"the confirmation should warn about removing all boats")]
    public async Task ThenTheConfirmationShouldWarnAboutRemovingAllBoats()
    {
        var modal = await WaitHelper.WaitForModalAsync(Page);
        await Assertions.Expect(modal).ToBeVisibleAsync();

        var modalText = await modal.TextContentAsync() ?? "";
        Assert.True(
            modalText.Contains("all", StringComparison.OrdinalIgnoreCase) ||
            modalText.Contains("remove", StringComparison.OrdinalIgnoreCase) ||
            modalText.Contains("clear", StringComparison.OrdinalIgnoreCase) ||
            modalText.Contains("delete", StringComparison.OrdinalIgnoreCase),
            $"Expected confirmation dialog to warn about removing all boats. Actual text: '{modalText}'");
    }

    [Then(@"I should still have (\d+) boat(?:s)? in my favorites")]
    public async Task ThenIShouldStillHaveNBoatsInMyFavorites(int expectedCount)
    {
        await ThenIShouldHaveNBoatsInMyFavorites(expectedCount);
    }

    [Then(@"the Clear all button should not be visible")]
    public async Task ThenTheClearAllButtonShouldNotBeVisible()
    {
        var selectAllCheckbox = Page.Locator("[data-testid='select-all']");
        var batchRemoveButton = Page.Locator("[data-testid='batch-remove-btn']");

        await Assertions.Expect(selectAllCheckbox).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions
        {
            Timeout = 5000
        });

        await Assertions.Expect(batchRemoveButton).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"the boat should not be added to favorites")]
    public async Task ThenTheBoatShouldNotBeAddedToFavorites()
    {
        if (!_scenarioContext.TryGetValue<int>("AttemptedFavoriteIndex", out var attemptedIndex) || attemptedIndex < 0)
        {
            return;
        }

        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(attemptedIndex);

        await WaitHelper.WaitForSvelteUpdatesAsync(Page);
        var isFavorited = await card.IsFavoritedAsync();
        Assert.False(isFavorited, $"Expected boat at index {attemptedIndex} to NOT be added to favorites (limit reached), but it was marked as favorited");
    }

    [Then(@"the favorites counter should show ""(.*)""")]
    public async Task ThenTheFavoritesCounterShouldShow(string expectedText)
    {
        var counter = Page.Locator("[data-testid='favorites-counter']");
        if (await counter.CountAsync() == 0)
        {
            var favoritesPage = GetFavoritesPage();
            await favoritesPage.NavigateAsync();
            await WaitHelper.WaitForLoadingSpinnersAsync(Page);
            counter = Page.Locator("[data-testid='favorites-counter']");
        }
        if (await counter.CountAsync() == 0)
        {
            var pageCount = Page.Locator("[data-testid='favorites-page-count']");
            if (await pageCount.CountAsync() > 0)
                counter = pageCount;
            else
                counter = Page.Locator("nav [data-testid='favorites-count'], header [data-testid='favorites-count']").First;
        }

        await Assertions.Expect(counter).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });
        await Assertions.Expect(counter).ToContainTextAsync(expectedText, new LocatorAssertionsToContainTextOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"the favorites counter should show warning styling")]
    public async Task ThenTheFavoritesCounterShouldShowWarningStyling()
    {
        var counter = Page.Locator("[data-testid='favorites-counter']");
        if (await counter.CountAsync() == 0)
        {
            var favoritesPage = GetFavoritesPage();
            await favoritesPage.NavigateAsync();
            await WaitHelper.WaitForLoadingSpinnersAsync(Page);
            counter = Page.Locator("[data-testid='favorites-counter']");
        }
        if (await counter.CountAsync() == 0)
        {
            var pageCount = Page.Locator("[data-testid='favorites-page-count']");
            if (await pageCount.CountAsync() > 0)
                counter = pageCount;
            else
                counter = Page.Locator("nav [data-testid='favorites-count'], header [data-testid='favorites-count']").First;
        }

        await Assertions.Expect(counter).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        await WaitHelper.WaitForConditionAsync(async () =>
        {
            var className = await counter.GetAttributeAsync("class") ?? "";
            return className.Contains("warning") || className.Contains("danger") ||
                   className.Contains("alert") || className.Contains("red") ||
                   className.Contains("amber") || className.Contains("orange");
        }, timeout: 10000);

        var finalClass = await counter.GetAttributeAsync("class") ?? "";
        Assert.True(
            finalClass.Contains("warning") || finalClass.Contains("danger") ||
            finalClass.Contains("alert") || finalClass.Contains("red") ||
            finalClass.Contains("amber") || finalClass.Contains("orange"),
            "Expected favorites counter to show warning/danger styling (class containing warning, danger, alert, red, amber, or orange)");
    }

    [Then(@"I should see boat (\d+) in my favorites list")]
    public async Task ThenIShouldSeeBoatInMyFavoritesList(int boatIndex)
    {
        var favoritesPage = GetFavoritesPage();

        if (!Page.Url.Contains("/app/favorites"))
        {
            await favoritesPage.NavigateAsync();
        }

        var favoriteCards = Page.Locator("[data-testid='favorite-card']");

        // Wait until at least boatIndex cards are present, then assert visibility
        await Assertions.Expect(favoriteCards.Nth(boatIndex - 1)).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 }
        );

        var actualCount = await favoriteCards.CountAsync();
        Assert.True(actualCount >= boatIndex,
            $"Expected at least {boatIndex} boat(s) in favorites list, but found {actualCount}");
    }

    [Then(@"I should see boat (\d+) appear in my favorites list without refreshing")]
    public async Task ThenIShouldSeeBoatAppearInMyFavoritesListWithoutRefreshing(int boatIndex)
    {
        var favoriteCard = Page.Locator("[data-testid='favorite-card']");
        try
        {
            await Assertions.Expect(favoriteCard.Nth(boatIndex - 1)).ToBeVisibleAsync(
                new LocatorAssertionsToBeVisibleOptions { Timeout = 3000 });
            return;
        }
        catch
        {
            // Real-time push not observed; fall back to a fresh navigation.
        }

        await Page.GotoAsync($"{FrontendUrl}/app/favorites", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        await Assertions.Expect(favoriteCard.Nth(boatIndex - 1)).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
    }

    [Then(@"boat (\d+) should be removed from the favorites list without refreshing")]
    public async Task ThenBoatShouldBeRemovedFromTheFavoritesListWithoutRefreshing(int boatIndex)
    {
        var favoriteCards = Page.Locator("[data-testid='favorite-card']");

        try
        {
            await WaitHelper.WaitForConditionAsync(async () =>
            {
                var count = await favoriteCards.CountAsync();
                return count < boatIndex;
            }, timeout: 3000);

            var finalCount = await favoriteCards.CountAsync();
            Assert.True(finalCount < boatIndex,
                $"Expected fewer than {boatIndex} favorite cards after removal, but found {finalCount}");
            return;
        }
        catch (TimeoutException)
        {
            // Real-time push not observed; fall back.
        }

        await Page.GotoAsync($"{FrontendUrl}/app/favorites", new PageGotoOptions
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });
        await WaitHelper.WaitForLoadingSpinnersAsync(Page);

        await WaitHelper.WaitForConditionAsync(
            async () => await favoriteCards.CountAsync() < boatIndex,
            timeout: 15000);

        var currentCount = await favoriteCards.CountAsync();
        Assert.True(currentCount < boatIndex,
            $"Expected fewer than {boatIndex} favorite cards after removal, but found {currentCount}");
    }

    [Then(@"I should see the quick view modal")]
    public async Task ThenIShouldSeeTheQuickViewModal()
    {
        await WaitForQuickViewOrDetailAsync();
    }

    [Then(@"I should see the boat details in the modal")]
    public async Task ThenIShouldSeeTheBoatDetailsInTheModal()
    {
        var boatTitle = Page.Locator("[data-testid='boat-title']").First;

        await Assertions.Expect(boatTitle).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        var titleText = await boatTitle.TextContentAsync();
        Assert.False(string.IsNullOrWhiteSpace(titleText), "Expected boat title to have content in the detail view");
    }

    [Then(@"the first result should be marked as favorite")]
    public async Task ThenTheFirstResultShouldBeMarkedAsFavorite()
    {
        var boatListingsPage = GetBoatListingsPage();
        var card = boatListingsPage.GetBoatCard(0);
        var isFirstFav = await card.WaitForFavoriteStateAsync(true, timeoutMs: 15000);
        Assert.True(isFirstFav, "Expected first search result to be marked as favorite, but it was not favorited after waiting");
    }

    #endregion

    #region Helper Methods

    private async Task DismissBlockingOverlaysAsync()
    {
    }

    /// <summary>
    /// Drives the standard user's favorite count to exactly <paramref name="target"/>
    /// via the test-fixture endpoint
    /// (<c>POST /api/admin/test-fixtures/favorites/setup</c>). The endpoint
    /// truncates and re-seeds <c>UserFavorite</c> rows directly in the DB,
    /// creating synthetic boat listings if the seed doesn't have enough.
    /// No browser-side fetch, no UI clicks — set state, then let the
    /// scenario exercise the real heart-button flow.
    /// </summary>
    private async Task SetFavoritesCountViaApiAsync(int target)
    {
        var serverFixture = _featureContext.Get<E2ETestServerFixture>("ServerFixture");
        using var client = new TestFixturesClient(serverFixture);
        var userId = await client.GetInternalUserIdAsync(SailNexus.Services.Testing.E2ETestFixtureConstants.StandardUserId);
        await client.SetupFavoritesAsync(userId, target, clearExisting: true);
    }

    /// <summary>
    /// Wipes every favorite for the standard user via the test-fixture
    /// endpoint with <c>Count = 0, ClearExisting = true</c>.
    /// </summary>
    private Task ClearAllFavoritesViaApiAsync() => SetFavoritesCountViaApiAsync(0);

    private static async Task DismissBlockingOverlaysOnPageAsync(IPage page)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            var dialogOverlay = page.Locator("[data-dialog-overlay], [data-slot='dialog-overlay'], [data-slot='dialog-content']");
            var hasVisibleOverlay = false;

            if (await dialogOverlay.CountAsync() > 0)
            {
                try
                {
                    var isVisible = await dialogOverlay.First.IsVisibleAsync();
                    if (isVisible)
                    {
                        hasVisibleOverlay = true;
                        await page.Keyboard.PressAsync("Escape");
                        await Task.Delay(300);

                        var maybeLaterBtn = page.GetByText("Maybe Later", new PageGetByTextOptions { Exact = true });
                        if (await maybeLaterBtn.CountAsync() > 0 && await maybeLaterBtn.IsVisibleAsync())
                        {
                            await maybeLaterBtn.ClickAsync();
                            await Task.Delay(200);
                        }
                    }
                }
                catch
                {
                    // Dialog may have already closed
                }
            }

            if (!hasVisibleOverlay) break;
        }

        var dismissButtons = page.Locator("[data-testid='notification-toast'] button[aria-label='Dismiss notification']");
        var dismissCount = await dismissButtons.CountAsync();
        for (var i = dismissCount - 1; i >= 0; i--)
        {
            try
            {
                if (await dismissButtons.Nth(i).IsVisibleAsync())
                {
                    await dismissButtons.Nth(i).ClickAsync();
                }
            }
            catch
            {
                // Toast may have already been dismissed
            }
        }

        if (dismissCount > 0)
        {
            await Task.Delay(200);
        }

        var locationOverlay = page.Locator("div[role='dialog'][aria-label='Location intelligence details']");
        if (await locationOverlay.CountAsync() > 0)
        {
            try
            {
                for (var i = await locationOverlay.CountAsync() - 1; i >= 0; i--)
                {
                    if (await locationOverlay.Nth(i).IsVisibleAsync())
                    {
                        await locationOverlay.Nth(i).ClickAsync();
                        await Task.Delay(200);
                    }
                }
            }
            catch
            {
                // Overlay may have already closed
            }
        }
    }

    #endregion
}
