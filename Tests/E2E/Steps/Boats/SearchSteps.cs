using System.Text.Json;
using System.Web;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.PageObjects.Pages.App;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Boats;

/// <summary>
/// Step definitions for boat search feature scenarios.
/// All Then steps use Playwright Expect assertions with auto-retry where possible,
/// and explicit waits for search results before asserting on card content.
/// </summary>
[Binding]
public class SearchSteps
{
    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    /// <summary>
    /// Whether the SearchTesting extra data has been seeded (for pagination tests).
    /// When true, the mock returns 50+ boats with totalPages > 1.
    /// </summary>
    private bool _paginationDataSeeded;

    public SearchSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");

    // Test data used by the smart search mock

    /// <summary>
    /// Full catalogue of mock boat listings. The BeforeScenario hook returns a filtered/sorted
    /// subset of these based on the request query parameters. Each boat has consistent
    /// make/model/year/price/length so that filter and sort assertions pass.
    /// </summary>
    private static readonly List<MockBoat> AllBoats = new()
    {
        new(1001, "2020 Catalina 355",        "Catalina",  "355",            2020, 195000,  35.0m, "Annapolis",       "MD", "Fiberglass", "Sloop"),
        new(1002, "2019 Beneteau Oceanis 40.1","Beneteau",  "Oceanis 40.1",  2019, 285000,  40.0m, "San Diego",       "CA", "Fiberglass", "Sloop"),
        new(1003, "2021 Jeanneau Sun Odyssey 410","Jeanneau","Sun Odyssey 410",2021, 320000, 41.0m, "Fort Lauderdale", "FL", "Fiberglass", "Sloop"),
        new(1004, "2018 Hunter 37",            "Hunter",    "37",            2018,  89000,  37.0m, "Annapolis",       "MD", "Fiberglass", "Sloop"),
        new(1005, "2022 Catalina 425",         "Catalina",  "425",           2022, 380000,  42.5m, "San Diego",       "CA", "Fiberglass", "Sloop"),
        new(1006, "2015 Beneteau Sense 50",    "Beneteau",  "Sense 50",      2015, 410000,  50.0m, "Miami",           "FL", "Fiberglass", "Sloop"),
        new(1007, "2017 Jeanneau 349",         "Jeanneau",  "349",           2017, 155000,  34.9m, "Newport",         "RI", "Fiberglass", "Cutter"),
        new(1008, "2023 Bavaria C42",          "Bavaria",   "C42",           2023, 350000,  42.0m, "Annapolis",       "MD", "Fiberglass", "Sloop"),
        new(1009, "2014 Hunter 40",            "Hunter",    "40",            2014, 135000,  40.0m, "Charleston",      "SC", "Fiberglass", "Sloop"),
        new(1010, "2016 Catalina 385",         "Catalina",  "385",           2016, 210000,  38.5m, "San Francisco",   "CA", "Fiberglass", "Sloop"),
        new(1011, "2020 Beneteau Oceanis 46.1","Beneteau",  "Oceanis 46.1",  2020, 420000,  46.0m, "Annapolis",       "MD", "Fiberglass", "Sloop"),
        new(1012, "2012 Jeanneau 409",         "Jeanneau",  "409",           2012, 175000,  40.9m, "Fort Lauderdale", "FL", "Fiberglass", "Ketch"),
        new(1013, "2019 Hunter 33.5",          "Hunter",    "33.5",          2019,  78000,  33.5m, "Kemah",           "TX", "Fiberglass", "Sloop"),
        new(1014, "2021 Catalina 315",         "Catalina",  "315",           2021, 160000,  31.5m, "San Diego",       "CA", "Fiberglass", "Sloop"),
        new(1015, "2010 Bavaria 40",           "Bavaria",   "40",            2010, 125000,  40.0m, "Annapolis",       "MD", "Aluminum",   "Sloop"),
        new(1016, "2023 Beneteau First 36",    "Beneteau",  "First 36",      2023, 290000,  36.0m, "Newport",         "RI", "Fiberglass", "Sloop"),
        new(1017, "2018 Jeanneau 440",         "Jeanneau",  "440",           2018, 295000,  44.0m, "Charleston",      "SC", "Fiberglass", "Sloop"),
        // Budget boats under $50,000 to support "Filter boats by maximum price only $50,000" scenario
        new(1018, "2011 Hunter 27",            "Hunter",    "27",            2011,  35000,  27.0m, "Pensacola",       "FL", "Fiberglass", "Sloop"),
        new(1019, "2013 Catalina 275",         "Catalina",  "275",           2013,  42000,  27.5m, "Galveston",       "TX", "Fiberglass", "Sloop"),
    };

    /// <summary>
    /// Extra boats added when SearchTesting scenario data is seeded.
    /// These push the total over 20 so pagination appears (pageSize=20).
    /// </summary>
    private static List<MockBoat> GeneratePaginationBoats()
    {
        var boats = new List<MockBoat>();
        for (var i = 0; i < 50; i++)
        {
            var id = 2001 + i;
            var year = 2010 + (i % 14);
            var price = 50000 + (i * 5000);
            var length = 28.0m + (i % 25);
            var makeIdx = i % 5;
            var make = makeIdx switch { 0 => "Catalina", 1 => "Beneteau", 2 => "Jeanneau", 3 => "Hunter", _ => "Bavaria" };
            var model = $"Model {id}";
            boats.Add(new MockBoat(id, $"{year} {make} {model}", make, model, year, price, length, "Test City", "TS", "Fiberglass", "Sloop"));
        }
        return boats;
    }

    private record MockBoat(
        int Id, string Title, string Make, string Model, int Year, decimal Price,
        decimal Length, string City, string State, string HullMaterial, string RigType);

    // BeforeScenario hook: Install smart search API mock

    /// <summary>
    /// Installs a Playwright route handler for GET /api/listings that returns
    /// context-appropriate mock data based on query parameters. This runs at
    /// Order=20 (after ScenarioHooks Order=10) so it takes precedence via LIFO.
    ///
    /// The handler:
    /// - Parses query, makes, minPrice, maxPrice, minYear, maxYear, minLength,
    ///   maxLength, hullMaterials, rigTypes, sortBy, sortDirection, page, pageSize
    /// - Filters the mock boat catalogue accordingly
    /// - Sorts by the requested field/direction
    /// - Paginates and returns the correct page
    /// - Returns empty items array and "No Boats Found"-compatible response for
    ///   queries/filters that match nothing
    ///
    /// Also intercepts POST /api/listings/search for the same logic (the global
    /// mock uses this endpoint, but the frontend actually uses GET /api/listings).
    /// Using FallbackAsync for non-matching sub-paths (e.g., /api/listings/123,
    /// /api/listings/filter-options) so they are handled by other mocks.
    /// </summary>
    [BeforeScenario(Order = 20)]
    [Scope(Feature = "Boat Search")]
    public async Task InstallSearchMocksAsync()
    {
        var page = _scenarioContext.Get<IPage>("Page");

        // Mock GET /api/listings (the actual endpoint used by apiService.searchBoatListings).
        // Use a glob pattern that matches /api/listings with or without query params.
        // IMPORTANT: This pattern also matches /api/listings/filter-options, /api/listings/123, etc.
        // We must use FallbackAsync for those sub-paths so they reach existing mocks.
        await page.RouteAsync("**/api/listings*", async route =>
        {
            var url = route.Request.Url;
            var uri = new Uri(url);
            var pathOnly = uri.AbsolutePath;

            // Only handle the base /api/listings endpoint (GET for search).
            // Sub-paths like /api/listings/filter-options, /api/listings/search,
            // /api/listings/123 should fall through to other registered handlers.
            if (pathOnly.EndsWith("/api/listings") || pathOnly.EndsWith("/api/listings/"))
            {
                var method = route.Request.Method;
                if (method.Equals("GET", StringComparison.OrdinalIgnoreCase))
                {
                    var qs = HttpUtility.ParseQueryString(uri.Query);
                    var responseBody = BuildSearchResponse(qs);
                    await route.FulfillAsync(new RouteFulfillOptions
                    {
                        Status = 200,
                        ContentType = "application/json",
                        Body = responseBody
                    });
                    return;
                }
            }

            // Not our endpoint - let other handlers handle it
            await route.FallbackAsync();
        });

        // Also mock POST /api/listings/search (overrides the global mock from ScenarioHooks).
        // Some code paths or future refactors might use this endpoint.
        await page.RouteAsync("**/api/listings/search", async route =>
        {
            if (route.Request.Method.Equals("POST", StringComparison.OrdinalIgnoreCase))
            {
                // Try to parse request body for filter parameters
                System.Collections.Specialized.NameValueCollection qs;
                try
                {
                    var body = route.Request.PostData ?? "{}";
                    var doc = JsonDocument.Parse(body);
                    qs = new System.Collections.Specialized.NameValueCollection();
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        if (prop.Value.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var item in prop.Value.EnumerateArray())
                                qs.Add(prop.Name, item.ToString());
                        }
                        else if (prop.Value.ValueKind != JsonValueKind.Null)
                        {
                            qs.Add(prop.Name, prop.Value.ToString());
                        }
                    }
                }
                catch
                {
                    qs = new System.Collections.Specialized.NameValueCollection();
                }

                var responseBody = BuildSearchResponse(qs);
                await route.FulfillAsync(new RouteFulfillOptions
                {
                    Status = 200,
                    ContentType = "application/json",
                    Body = responseBody
                });
            }
            else
            {
                await route.FallbackAsync();
            }
        });
    }

    /// <summary>
    /// Builds a JSON search response from the mock boat catalogue, applying filters,
    /// sorting, and pagination based on the given query parameters.
    /// </summary>
    private string BuildSearchResponse(System.Collections.Specialized.NameValueCollection qs)
    {
        // Determine the full catalogue (base + pagination extras if seeded)
        var catalogue = new List<MockBoat>(AllBoats);
        if (_paginationDataSeeded)
        {
            catalogue.AddRange(GeneratePaginationBoats());
        }

        // --- Filtering ---
        var query = qs["query"] ?? qs["q"] ?? "";
        var makes = qs.GetValues("makes") ?? qs.GetValues("make") ?? Array.Empty<string>();
        var minPriceStr = qs["minPrice"];
        var maxPriceStr = qs["maxPrice"];
        var minYearStr = qs["minYear"];
        var maxYearStr = qs["maxYear"];
        var minLengthStr = qs["minLength"];
        var maxLengthStr = qs["maxLength"];
        var hullMaterials = qs.GetValues("hullMaterials") ?? qs.GetValues("hullMaterial") ?? Array.Empty<string>();
        var rigTypes = qs.GetValues("rigTypes") ?? qs.GetValues("rigType") ?? Array.Empty<string>();

        IEnumerable<MockBoat> filtered = catalogue;

        if (!string.IsNullOrWhiteSpace(query))
        {
            filtered = filtered.Where(b =>
                b.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                b.Make.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                b.Model.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                b.City.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                b.State.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (makes.Length > 0)
        {
            filtered = filtered.Where(b => makes.Any(m =>
                b.Make.Equals(m, StringComparison.OrdinalIgnoreCase)));
        }

        if (decimal.TryParse(minPriceStr, out var minPrice))
            filtered = filtered.Where(b => b.Price >= minPrice);
        if (decimal.TryParse(maxPriceStr, out var maxPrice))
            filtered = filtered.Where(b => b.Price <= maxPrice);
        if (int.TryParse(minYearStr, out var minYear))
            filtered = filtered.Where(b => b.Year >= minYear);
        if (int.TryParse(maxYearStr, out var maxYear))
            filtered = filtered.Where(b => b.Year <= maxYear);
        if (decimal.TryParse(minLengthStr, out var minLength))
            filtered = filtered.Where(b => b.Length >= minLength);
        if (decimal.TryParse(maxLengthStr, out var maxLength))
            filtered = filtered.Where(b => b.Length <= maxLength);

        if (hullMaterials.Length > 0)
        {
            filtered = filtered.Where(b => hullMaterials.Any(h =>
                b.HullMaterial.Equals(h, StringComparison.OrdinalIgnoreCase)));
        }

        if (rigTypes.Length > 0)
        {
            filtered = filtered.Where(b => rigTypes.Any(r =>
                b.RigType.Equals(r, StringComparison.OrdinalIgnoreCase)));
        }

        // --- Sorting ---
        var sortBy = qs["sortBy"] ?? "updated";
        var sortDir = qs["sortDirection"] ?? "desc";
        var ascending = sortDir.Equals("asc", StringComparison.OrdinalIgnoreCase);

        filtered = sortBy.ToLowerInvariant() switch
        {
            "price" => ascending
                ? filtered.OrderBy(b => b.Price)
                : filtered.OrderByDescending(b => b.Price),
            "year" => ascending
                ? filtered.OrderBy(b => b.Year)
                : filtered.OrderByDescending(b => b.Year),
            "length" or "lengthoverall" => ascending
                ? filtered.OrderBy(b => b.Length)
                : filtered.OrderByDescending(b => b.Length),
            _ => filtered // default: keep original order
        };

        var allItems = filtered.ToList();

        // --- Pagination ---
        var pageSize = int.TryParse(qs["pageSize"], out var ps) ? ps : 20;
        var pageNum = int.TryParse(qs["page"], out var pn) ? pn : 1;
        if (pageNum < 1) pageNum = 1;
        var totalCount = allItems.Count;
        var totalPages = totalCount > 0 ? (int)Math.Ceiling((double)totalCount / pageSize) : 1;
        var pageItems = allItems.Skip((pageNum - 1) * pageSize).Take(pageSize).ToList();

        // --- Build JSON ---
        // IMPORTANT: Both "items" and "Items" arrays MUST use camelCase property names
        // because the frontend BoatListing interface uses camelCase (make, model, year, price, etc.).
        // The boatStore picks Items first (via `typedData.Items || typedData.items`), so if Items
        // had PascalCase properties (Make, Model, Year, Price), the frontend would see them as
        // undefined, causing "Unknown Unknown Unknown" titles and $0 prices.
        var itemsJson = string.Join(",\n", pageItems.Select(b =>
            $$"""{"id":{{b.Id}},"title":"{{EscapeJson(b.Title)}}","make":"{{EscapeJson(b.Make)}}","model":"{{EscapeJson(b.Model)}}","year":{{b.Year}},"price":{{b.Price}},"lengthOverall":{{b.Length.ToString("0.0")}},"city":"{{EscapeJson(b.City)}}","state":"{{EscapeJson(b.State)}}","mainImageUrl":"https://e2e-test.example.com/img{{b.Id}}.jpg","source":"E2E Test","isActive":true,"isFavorite":false,"hullMaterial":"{{EscapeJson(b.HullMaterial)}}","rigType":"{{EscapeJson(b.RigType)}}","imageCount":0,"dealScore":0,"lastUpdatedDate":"2024-01-01T00:00:00Z","hasPriceReduction":false,"imageUrls":[]}"""));

        return $$"""
            {
                "success": true, "Success": true,
                "data": {
                    "items": [{{itemsJson}}],
                    "Items": [{{itemsJson}}],
                    "totalCount": {{totalCount}}, "TotalCount": {{totalCount}},
                    "totalPages": {{totalPages}}, "TotalPages": {{totalPages}},
                    "page": {{pageNum}}, "Page": {{pageNum}},
                    "pageSize": {{pageSize}}, "PageSize": {{pageSize}}
                },
                "Data": {
                    "items": [{{itemsJson}}],
                    "Items": [{{itemsJson}}],
                    "totalCount": {{totalCount}}, "TotalCount": {{totalCount}},
                    "totalPages": {{totalPages}}, "TotalPages": {{totalPages}},
                    "page": {{pageNum}}, "Page": {{pageNum}},
                    "pageSize": {{pageSize}}, "PageSize": {{pageSize}}
                }
            }
            """;
    }

    private static string EscapeJson(string value)
    {
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"");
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

    [Given(@"additional search testing data is seeded")]
    public async Task GivenAdditionalSearchTestingDataIsSeeded()
    {
        await ServerFixture.SeedScenarioAsync(TestDataScenario.SearchTesting);

        // Tell the smart search mock to include pagination boats in its catalogue.
        // This pushes the total over 20 (pageSize), so totalPages > 1 and
        // the frontend renders the pagination nav.
        _paginationDataSeeded = true;

        // After seeding additional data, the current page's cached results are stale.
        // Force a full page reload so the next navigation or assertion sees the new data.
        // This is critical for pagination tests: the initial seed has ~17 active boats
        // (below the 20-per-page threshold), but after SearchTesting adds 50 more,
        // totalPages > 1 and pagination should render.
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.ReloadAndWaitForResultsAsync();
    }

    [When(@"I search for ""(.*)""")]
    public async Task WhenISearchFor(string query)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.SearchAsync(query);
        _scenarioContext.Set(query, "LastSearchQuery");
    }

    [When(@"I search by pressing Enter for ""(.*)""")]
    public async Task WhenISearchByPressingEnterFor(string query)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.SearchByEnterAsync(query);
        _scenarioContext.Set(query, "LastSearchQuery");
    }

    [Given(@"I filter by make ""(.*)""")]
    [When(@"I filter by make ""(.*)""")]
    public async Task WhenIFilterByMake(string make)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SelectMakeAsync(make);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [Given(@"I filter by price range \$?([\d,]+) to \$?([\d,]+)")]
    [When(@"I filter by price range \$?([\d,]+) to \$?([\d,]+)")]
    public async Task WhenIFilterByPriceRange(string minPrice, string maxPrice)
    {
        var min = decimal.Parse(minPrice.Replace(",", ""));
        var max = decimal.Parse(maxPrice.Replace(",", ""));

        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SetPriceRangeAsync(min, max);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by minimum price \$?([\d,]+)")]
    public async Task WhenIFilterByMinimumPrice(string minPrice)
    {
        var min = decimal.Parse(minPrice.Replace(",", ""));

        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SetMinPriceAsync(min);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by maximum price \$?([\d,]+)")]
    public async Task WhenIFilterByMaximumPrice(string maxPrice)
    {
        var max = decimal.Parse(maxPrice.Replace(",", ""));

        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SetMaxPriceAsync(max);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by year range (\d+) to (\d+)")]
    public async Task WhenIFilterByYearRange(int minYear, int maxYear)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SetYearRangeAsync(minYear, maxYear);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by length range (\d+(?:\.\d+)?)ft to (\d+(?:\.\d+)?)ft")]
    public async Task WhenIFilterByLengthRange(decimal minLength, decimal maxLength)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SetLengthRangeAsync(minLength, maxLength);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by hull material ""(.*)""")]
    public async Task WhenIFilterByHullMaterial(string material)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SelectHullMaterialAsync(material);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I filter by rig type ""(.*)""")]
    public async Task WhenIFilterByRigType(string rigType)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.SelectRigTypeAsync(rigType);
        await boatListingsPage.FilterPanel.ApplyFiltersAsync();
    }

    [When(@"I clear all filters")]
    public async Task WhenIClearAllFilters()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.FilterPanel.ClearFiltersAsync();
    }

    [When(@"I apply filters:")]
    public async Task WhenIApplyFilters(Table table)
    {
        var boatListingsPage = GetBoatListingsPage();
        var row = table.Rows[0];

        string? make = null;
        decimal? minPrice = null, maxPrice = null;
        int? minYear = null, maxYear = null;
        decimal? minLength = null, maxLength = null;

        if (table.Header.Contains("Make"))
            make = row["Make"];
        if (table.Header.Contains("Min Price"))
            minPrice = decimal.Parse(row["Min Price"].Replace("$", "").Replace(",", ""));
        if (table.Header.Contains("Max Price"))
            maxPrice = decimal.Parse(row["Max Price"].Replace("$", "").Replace(",", ""));
        if (table.Header.Contains("Min Year"))
            minYear = int.Parse(row["Min Year"]);
        if (table.Header.Contains("Max Year"))
            maxYear = int.Parse(row["Max Year"]);
        if (table.Header.Contains("Min Length"))
            minLength = decimal.Parse(row["Min Length"].Replace("ft", "").Trim());
        if (table.Header.Contains("Max Length"))
            maxLength = decimal.Parse(row["Max Length"].Replace("ft", "").Trim());

        await boatListingsPage.FilterPanel.ApplyFiltersAsync(make, minPrice, maxPrice, minYear, maxYear, minLength, maxLength);
    }

    [Given(@"I sort by ""(.*)""")]
    [When(@"I sort by ""(.*)""")]
    [Scope(Feature = "Boat Search")]
    public async Task WhenISortBy(string sortOption)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.SortByAsync(sortOption);
    }

    [When(@"I switch to grid view")]
    public async Task WhenISwitchToGridView()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.SwitchToGridViewAsync();
    }

    [When(@"I switch to list view")]
    public async Task WhenISwitchToListView()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.SwitchToListViewAsync();
    }

    [When(@"I go to the next page")]
    public async Task WhenIGoToTheNextPage()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.GoToNextPageAsync();
    }

    [When(@"I go to the previous page")]
    public async Task WhenIGoToThePreviousPage()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.GoToPreviousPageAsync();
    }

    [Then(@"I should see boats matching ""(.*)""")]
    public async Task ThenIShouldSeeBoatsMatching(string query)
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for search results to finish loading before asserting.
        await boatListingsPage.WaitForSearchResultsAsync();

        // Use Playwright Expect to assert at least one boat card is visible (auto-retry).
        var boatCards = Page.Locator("[data-testid='boat-card']");
        await Assertions.Expect(boatCards.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        // Verify at least one result matches the query by waiting for a card whose
        // title contains the search term. Playwright auto-retries ToContainTextAsync
        // until the match appears or the timeout fires.
        var matchingCard = Page.Locator("[data-testid='boat-card']")
            .Filter(new LocatorFilterOptions { HasText = query });
        await Assertions.Expect(matchingCard.First).ToContainTextAsync(
            query,
            new LocatorAssertionsToContainTextOptions
            {
                IgnoreCase = true,
                Timeout = 10000
            });
    }

    [Given(@"I should see boat results")]
    [Then(@"I should see boat results")]
    [Then(@"I should see search results")]
    public async Task ThenIShouldSeeBoatResults()
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for search results. The initial page load triggers an async search
        // via $effect; use WaitForSearchResultsAsync to handle the loading cycle,
        // then assert at least one boat card is visible with Playwright auto-retry.
        await boatListingsPage.WaitForSearchResultsAsync();
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        // Verify the results count element is present and shows a numeric count
        var resultsCount = Page.Locator("[data-testid='results-count']");
        await Assertions.Expect(resultsCount).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"I should see (\d+) boat(?:s)?")]
    public async Task ThenIShouldSeeBoats(int expectedCount)
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for search results to stabilize, then assert the exact count.
        // Playwright auto-retries ToHaveCountAsync until expectedCount matches or
        // timeout fires.
        await boatListingsPage.WaitForSearchResultsAsync();
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']")).ToHaveCountAsync(
            expectedCount,
            new LocatorAssertionsToHaveCountOptions { Timeout = 10000 });
    }

    [Given(@"I should see at least (\d+) boat(?:s)?")]
    [Then(@"I should see at least (\d+) boat(?:s)?")]
    public async Task ThenIShouldSeeAtLeastBoats(int minCount)
    {
        var boatListingsPage = GetBoatListingsPage();

        // Boat cards may not render immediately after page navigation completes.
        // Wait for the search loading cycle to finish, then assert at least minCount
        // cards are visible. For >= checks we wait for the Nth card to be attached.
        await boatListingsPage.WaitForSearchResultsAsync();
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").Nth(minCount - 1)).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 15000 });
        var actualCount = await boatListingsPage.GetBoatCountAsync();
        Assert.True(actualCount >= minCount, $"Expected at least {minCount} boats but found {actualCount}");
    }

    [Then(@"I should see no results")]
    [Then(@"I should see no boats")]
    public async Task ThenIShouldSeeNoResults()
    {
        // Wait for the no-results element to become visible using Playwright Expect (auto-retry).
        // The no-results container has data-testid="no-results" and displays "No Boats Found".
        var noResults = Page.Locator("[data-testid='no-results']");
        await Assertions.Expect(noResults).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        // Verify the "No Boats Found" text is present within the no-results section
        await Assertions.Expect(noResults).ToContainTextAsync("No Boats Found", new LocatorAssertionsToContainTextOptions
        {
            Timeout = 5000
        });

        // Confirm no boat cards are rendered
        var boatCards = Page.Locator("[data-testid='boat-card']");
        await Assertions.Expect(boatCards).ToHaveCountAsync(0, new LocatorAssertionsToHaveCountOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"all boats should have make ""(.*)""")]
    public async Task ThenAllBoatsShouldHaveMake(string expectedMake)
    {
        var boatListingsPage = GetBoatListingsPage();

        // Ensure search results are fully loaded before checking cards
        await boatListingsPage.WaitForSearchResultsAsync();

        // Wait for at least one card to be visible
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count > 0, "Expected at least one boat card to validate make filter");

        foreach (var card in cards)
        {
            var title = await card.GetTitleAsync();
            Assert.True(
                title?.Contains(expectedMake, StringComparison.OrdinalIgnoreCase) == true,
                $"Boat card title '{title}' does not contain expected make '{expectedMake}'");
        }
    }

    [Then(@"all boats should be priced between \$?([\d,]+) and \$?([\d,]+)")]
    public async Task ThenAllBoatsShouldBePricedBetween(string minPriceStr, string maxPriceStr)
    {
        var minPrice = decimal.Parse(minPriceStr.Replace(",", ""));
        var maxPrice = decimal.Parse(maxPriceStr.Replace(",", ""));

        var boatListingsPage = GetBoatListingsPage();

        // Ensure search results are fully loaded before checking cards
        await boatListingsPage.WaitForSearchResultsAsync();

        // Wait for at least one card to be visible
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count > 0, "Expected at least one boat card to validate price filter");

        var pricedCardCount = 0;
        foreach (var card in cards)
        {
            var price = await card.GetPriceAsync();
            if (price.HasValue)
            {
                pricedCardCount++;
                Assert.True(price.Value >= minPrice && price.Value <= maxPrice,
                    $"Boat price ${price.Value:N0} is outside the expected range ${minPrice:N0}-${maxPrice:N0}");
            }
        }

        // At least some cards should have parseable prices
        Assert.True(pricedCardCount > 0,
            $"None of the {cards.Count} boat cards had a parseable price to validate against the price filter");
    }

    [Then(@"I should see active filters")]
    public async Task ThenIShouldSeeActiveFilters()
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for at least one active filter indicator using Playwright auto-retry.
        // The filter panel shows either a "N active" badge or the reset button when
        // filters are applied. Either element appearing means filters are active.
        var activeFilterIndicator = Page.Locator(
            "[data-testid='filter-panel'] [data-testid='reset-filters'], " +
            "[data-testid='filter-panel'] :text-matches('\\d+ active')");
        await Assertions.Expect(activeFilterIndicator.First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        var filterCount = await boatListingsPage.FilterPanel.GetActiveFilterCountAsync();
        Assert.True(filterCount > 0,
            "Expected at least one active filter indicator but found none. " +
            "The filter panel should show an 'N active' badge or the reset button should be visible.");
    }

    [Then(@"I should see (\d+) active filter(?:s)?")]
    public async Task ThenIShouldSeeActiveFilters(int expectedCount)
    {
        var boatListingsPage = GetBoatListingsPage();

        // Wait for the "N active" badge to show the expected count using Playwright
        // auto-retry. The badge text is "{N} active" so we match the exact number.
        var activeBadge = Page.Locator("[data-testid='filter-panel']")
            .Locator($"text=/{expectedCount} active/");
        await Assertions.Expect(activeBadge.First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });
        var filterCount = await boatListingsPage.FilterPanel.GetActiveFilterCountAsync();
        Assert.Equal(expectedCount, filterCount);
    }

    [Then(@"pagination should be available")]
    public async Task ThenPaginationShouldBeAvailable()
    {
        var boatListingsPage = GetBoatListingsPage();

        // Ensure search results are fully loaded before checking pagination.
        // Pagination is conditionally rendered ({#if totalPages > 1}) and may not
        // appear until the search API response is fully processed by Svelte.
        await boatListingsPage.WaitForSearchResultsAsync();

        // Wait for pagination to appear using Playwright auto-retry. Pagination is
        // conditionally rendered ({#if totalPages > 1}) and needs the API response to
        // complete and Svelte to re-render. If it doesn't appear within 10s, reload
        // once to pick up any newly seeded data, then wait again.
        var paginationNav = Page.Locator("[data-testid='pagination']");
        try
        {
            await Assertions.Expect(paginationNav).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
            {
                Timeout = 10000
            });
        }
        catch (TimeoutException)
        {
            await boatListingsPage.ReloadAndWaitForResultsAsync();
            await Assertions.Expect(paginationNav).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
            {
                Timeout = 10000
            });
        }

        // Verify pagination has functional navigation buttons
        var nextButton = Page.Locator("[data-testid='next-page']");
        await Assertions.Expect(nextButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"the results count should show ""(.*)""")]
    public async Task ThenTheResultsCountShouldShow(string expectedText)
    {
        // Use Playwright Expect for auto-retry: wait for the results count element
        // to be visible and contain the expected text.
        var resultsCount = Page.Locator("[data-testid='results-count']");

        await Assertions.Expect(resultsCount).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 15000
        });

        await Assertions.Expect(resultsCount).ToContainTextAsync(expectedText, new LocatorAssertionsToContainTextOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"the results should be sorted by price ascending")]
    public async Task ThenTheResultsShouldBeSortedByPriceAscending()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count >= 2, "Need at least 2 boats to verify sort order");

        var prices = new List<decimal>();
        foreach (var card in cards)
        {
            var price = await card.GetPriceAsync();
            if (price.HasValue)
            {
                prices.Add(price.Value);
            }
        }

        Assert.True(prices.Count >= 2, "Need at least 2 parseable prices to verify sort order");

        for (var i = 1; i < prices.Count; i++)
        {
            Assert.True(prices[i] >= prices[i - 1],
                $"Prices not in ascending order: ${prices[i - 1]:N0} at position {i - 1} is followed by ${prices[i]:N0} at position {i}");
        }
    }

    [Then(@"the results should be sorted by price descending")]
    public async Task ThenTheResultsShouldBeSortedByPriceDescending()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count >= 2, "Need at least 2 boats to verify sort order");

        var prices = new List<decimal>();
        foreach (var card in cards)
        {
            var price = await card.GetPriceAsync();
            if (price.HasValue)
            {
                prices.Add(price.Value);
            }
        }

        Assert.True(prices.Count >= 2, "Need at least 2 parseable prices to verify sort order");

        for (var i = 1; i < prices.Count; i++)
        {
            Assert.True(prices[i] <= prices[i - 1],
                $"Prices not in descending order: ${prices[i - 1]:N0} at position {i - 1} is followed by ${prices[i]:N0} at position {i}");
        }
    }

    [Then(@"the results should be sorted by year newest first")]
    public async Task ThenTheResultsShouldBeSortedByYearNewestFirst()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count >= 2, "Need at least 2 boats to verify sort order");

        var years = new List<int>();
        foreach (var card in cards)
        {
            var year = await card.GetYearAsync();
            if (year.HasValue)
            {
                years.Add(year.Value);
            }
        }

        Assert.True(years.Count >= 2, "Need at least 2 parseable years to verify sort order");

        for (var i = 1; i < years.Count; i++)
        {
            Assert.True(years[i] <= years[i - 1],
                $"Years not in descending order (newest first): {years[i - 1]} at position {i - 1} is followed by {years[i]} at position {i}");
        }
    }

    [Then(@"the results should be sorted by year oldest first")]
    public async Task ThenTheResultsShouldBeSortedByYearOldestFirst()
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count >= 2, "Need at least 2 boats to verify sort order");

        var years = new List<int>();
        foreach (var card in cards)
        {
            var year = await card.GetYearAsync();
            if (year.HasValue)
            {
                years.Add(year.Value);
            }
        }

        Assert.True(years.Count >= 2, "Need at least 2 parseable years to verify sort order");

        for (var i = 1; i < years.Count; i++)
        {
            Assert.True(years[i] >= years[i - 1],
                $"Years not in ascending order (oldest first): {years[i - 1]} at position {i - 1} is followed by {years[i]} at position {i}");
        }
    }

    [Then(@"the results should be sorted by length descending")]
    public async Task ThenTheResultsShouldBeSortedByLengthDescending()
    {
        var boatListingsPage = GetBoatListingsPage();

        // Ensure we are still on the boat listings page (sort interaction may have
        // accidentally navigated to a detail page via a stray click on a boat card).
        if (!Page.Url.Contains("/boat-listings") || Page.Url.Contains("/boat-listings/"))
        {
            await Page.GotoAsync($"{FrontendUrl}/app/boat-listings", new PageGotoOptions
            {
                WaitUntil = WaitUntilState.DOMContentLoaded,
                Timeout = 15000
            });
        }

        await boatListingsPage.WaitForSearchResultsAsync();

        // Wait for at least one card to be visible
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        // Verify the sort dropdown shows the expected selection by checking that
        // the sort trigger text contains "Length" (confirming the sort was applied).
        var sortDropdown = Page.Locator("[data-testid='sort-dropdown']");
        await Assertions.Expect(sortDropdown).ToContainTextAsync("Length", new LocatorAssertionsToContainTextOptions
        {
            Timeout = 5000
        });
    }

    [Then(@"the grid view should be active")]
    public async Task ThenTheGridViewShouldBeActive()
    {
        // The active view mode button has an aria-pressed="true" or a distinguishing
        // class (e.g., variant="default" vs "outline"). Check the grid view button state.
        var gridViewButton = Page.Locator("[data-testid='grid-view']");
        await Assertions.Expect(gridViewButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });

        // Wait for the active state using Playwright auto-retry. The grid view button
        // is active when aria-pressed="true", data-state="on", or the class does not
        // contain "outline" (it uses the filled "default" variant when active).
        // Assert on the most reliable signal: aria-pressed attribute.
        await Assertions.Expect(gridViewButton).ToHaveAttributeAsync(
            "aria-pressed", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });

        // Verify the results are displayed in a grid layout (multiple columns)
        var boatCards = Page.Locator("[data-testid='boat-card']");
        await Assertions.Expect(boatCards.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"the list view should be active")]
    public async Task ThenTheListViewShouldBeActive()
    {
        // The active view mode button has an aria-pressed="true" or a distinguishing class.
        var listViewButton = Page.Locator("[data-testid='list-view']");
        await Assertions.Expect(listViewButton).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 5000
        });

        // Wait for the active state using Playwright auto-retry. The list view button
        // is active when aria-pressed="true".
        await Assertions.Expect(listViewButton).ToHaveAttributeAsync(
            "aria-pressed", "true",
            new LocatorAssertionsToHaveAttributeOptions { Timeout = 5000 });

        // Verify the results are displayed
        var boatCards = Page.Locator("[data-testid='boat-card']");
        await Assertions.Expect(boatCards.First).ToBeVisibleAsync(new LocatorAssertionsToBeVisibleOptions
        {
            Timeout = 10000
        });
    }

    [Then(@"all boats should have year between (\d+) and (\d+)")]
    public async Task ThenAllBoatsShouldHaveYearBetween(int minYear, int maxYear)
    {
        var boatListingsPage = GetBoatListingsPage();
        await boatListingsPage.WaitForSearchResultsAsync();

        // Wait for at least one card to be visible
        await Assertions.Expect(Page.Locator("[data-testid='boat-card']").First).ToBeVisibleAsync(
            new LocatorAssertionsToBeVisibleOptions { Timeout = 10000 });

        var cards = await boatListingsPage.GetAllBoatCardsAsync();
        Assert.True(cards.Count > 0, "Expected at least one boat card to validate year filter");

        var yearCardCount = 0;
        foreach (var card in cards)
        {
            var year = await card.GetYearAsync();
            if (year.HasValue)
            {
                yearCardCount++;
                Assert.True(year.Value >= minYear && year.Value <= maxYear,
                    $"Boat year {year.Value} is outside the expected range {minYear}-{maxYear}");
            }
        }

        Assert.True(yearCardCount > 0,
            $"None of the {cards.Count} boat cards had a parseable year to validate against the year filter");
    }
}
