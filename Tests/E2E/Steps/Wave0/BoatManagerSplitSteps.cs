using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Playwright;
using Reqnroll;
using SailNexus.Services.Testing;
using SailNexus.Tests.E2E.Fixtures;
using SailNexus.Tests.E2E.Helpers;
using Xunit;

namespace SailNexus.Tests.E2E.Steps.Wave0;

/// <summary>
/// Bindings for Features/Wave-0/T-0688-god-class-split-boat-managers.feature.
///
/// The feature verifies that every URL the two boat god-managers used to
/// serve still answers after the split into the 16 narrow interfaces. It is
/// an HTTP-contract check, so these steps talk to the backend directly
/// (same pattern as Steps/MarketMap/ClusterDiscoverySteps) as the principal
/// the scenario's login step established: the bearer token is lifted from
/// the SPA's localStorage after the UI login, and mutating calls carry the
/// double-submit CSRF pair (<c>XSRF-TOKEN</c> cookie + <c>X-XSRF-TOKEN</c>
/// header) that CsrfProtectionMiddleware enforces on every non-GET.
///
/// Response shapes asserted here were read off the running E2E stack, not
/// off the feature text: envelopes are the canonical ApiResponse /
/// PagedResult (see CLAUDE.md "API conventions"), property names camelCase.
/// </summary>
[Binding]
public sealed class BoatManagerSplitSteps
{
    private const string LastStatusKey = "BoatSplit.LastStatus";
    private const string LastBodyKey = "BoatSplit.LastBody";
    private const string ModelIdsKey = "BoatSplit.ModelIds";
    private const string CreatedModelKey = "BoatSplit.CreatedModel";
    private const string ListingIdsKey = "BoatSplit.ListingIds";
    private const string FavoritedListingKey = "BoatSplit.FavoritedListingId";
    private const string FavoritedModelKey = "BoatSplit.FavoritedModelId";
    private const string FavoritedModelMakeKey = "BoatSplit.FavoritedModelMake";

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly ScenarioContext _scenarioContext;
    private readonly FeatureContext _featureContext;

    public BoatManagerSplitSteps(ScenarioContext scenarioContext, FeatureContext featureContext)
    {
        _scenarioContext = scenarioContext;
        _featureContext = featureContext;
    }

    private IPage Page => _scenarioContext.Get<IPage>("Page");
    private E2ETestServerFixture ServerFixture => _featureContext.Get<E2ETestServerFixture>("ServerFixture");
    private string FrontendUrl => _featureContext.Get<string>("FrontendUrl");
    private string BaseUrl => ServerFixture.BaseUrl.TrimEnd('/') + "/";

    // ─── HTTP plumbing ───────────────────────────────────────────────

    private sealed record Probe(HttpStatusCode Status, JsonElement? Root)
    {
        public JsonElement Data =>
            Root is { } r && TryProp(r, "data", out var d) ? d : throw new Xunit.Sdk.XunitException(
                $"response ({(int)Status}) carries no data envelope: {Describe(r: Root)}");

        public JsonElement Items => ItemsOf(Data);
    }

    private static string Describe(JsonElement? r) =>
        r is { } e ? (e.GetRawText().Length > 300 ? e.GetRawText()[..300] + "…" : e.GetRawText()) : "<no body>";

    private static bool TryProp(JsonElement element, string name, out JsonElement value)
    {
        value = default;
        if (element.ValueKind != JsonValueKind.Object) return false;
        foreach (var p in element.EnumerateObject())
        {
            if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = p.Value;
                return true;
            }
        }
        return false;
    }

    private static JsonElement Prop(JsonElement element, string name)
    {
        Assert.True(TryProp(element, name, out var v), $"expected property '{name}' on {Describe(element)}");
        return v;
    }

    private static bool IsNull(JsonElement e) => e.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;

    /// <summary>A bare JSON array, or the <c>items</c> of a PagedResult.</summary>
    private static JsonElement ItemsOf(JsonElement data)
    {
        if (data.ValueKind == JsonValueKind.Array) return data;
        if (TryProp(data, "items", out var items) && items.ValueKind == JsonValueKind.Array) return items;
        throw new Xunit.Sdk.XunitException($"expected an array or a PagedResult, got {Describe(data)}");
    }

    // Identity + CSRF plumbing is shared with every other HTTP-style
    // steps file (see E2EApiProbe for the bearer resolution order).
    private E2EApiProbe ApiProbe => new(_scenarioContext, _featureContext);

    private Task<string> ApiLoginAsync(string email) => ApiProbe.ApiLoginAsync(email);

    private Task<HttpClient> ClientAsync(bool authenticated = true, bool withCsrf = false)
        => ApiProbe.CreateClientAsync(authenticated, withCsrf);

    private async Task<Probe> RecordAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        JsonElement? root = null;
        if (!string.IsNullOrWhiteSpace(text))
        {
            try
            {
                using var doc = JsonDocument.Parse(text);
                root = doc.RootElement.Clone();
            }
            catch (JsonException)
            {
                // e.g. the SPA shell for an unknown route — keep root null so
                // the assertion reports the status and a snippet.
            }
        }
        var probe = new Probe(response.StatusCode, root);
        _scenarioContext[LastStatusKey] = response.StatusCode;
        _scenarioContext[LastBodyKey] = root is { } r ? r.GetRawText() : text;
        return probe;
    }

    private async Task<Probe> GetAsync(string path, bool authenticated = true)
    {
        using var client = await ClientAsync(authenticated);
        using var response = await client.GetAsync(path);
        return await RecordAsync(response);
    }

    private async Task<Probe> PostAsync(string path, object? body, bool authenticated = true)
    {
        using var client = await ClientAsync(authenticated, withCsrf: true);
        var json = body is string s ? JsonSerializer.Serialize(s) : JsonSerializer.Serialize(body ?? new { }, JsonOptions);
        using var response = await client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
        return await RecordAsync(response);
    }

    private async Task<Probe> PutAsync(string path, object body)
    {
        using var client = await ClientAsync(authenticated: true, withCsrf: true);
        var json = JsonSerializer.Serialize(body, JsonOptions);
        using var response = await client.PutAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));
        return await RecordAsync(response);
    }

    private Probe Last()
    {
        var status = _scenarioContext.Get<HttpStatusCode>(LastStatusKey);
        var body = _scenarioContext.Get<string>(LastBodyKey);
        JsonElement? root = null;
        if (!string.IsNullOrWhiteSpace(body))
        {
            try
            {
                using var doc = JsonDocument.Parse(body);
                root = doc.RootElement.Clone();
            }
            catch (JsonException) { }
        }
        return new Probe(status, root);
    }

    private static void AssertOk(Probe probe, string what)
    {
        Assert.True(probe.Status == HttpStatusCode.OK || probe.Status == HttpStatusCode.Created,
            $"{what}: expected 200/201, got {(int)probe.Status}: {Describe(probe.Root)}");
        Assert.True(probe.Root is { } r && TryProp(r, "success", out var s) && s.ValueKind == JsonValueKind.True,
            $"{what}: envelope success != true: {Describe(probe.Root)}");
    }

    // ─── Background / login ──────────────────────────────────────────

    [Given(@"an active boat-model catalog seed")]
    public async Task GivenAnActiveBoatModelCatalogSeed()
    {
        // The feature fixture already ran the E2E seeder (Boats + BoatListings
        // via E2EBoatListingSeeder). Confirm both catalogs are non-empty so a
        // later "at least one" assertion fails on the contract, not on data.
        using var client = new HttpClient { BaseAddress = new Uri(BaseUrl), Timeout = TimeSpan.FromSeconds(30) };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", await ApiLoginAsync(E2ETestFixtureConstants.StandardUserEmail));

        using var boats = await client.GetAsync("api/boats?page=1&pageSize=1");
        var boatsProbe = await RecordAsync(boats);
        AssertOk(boatsProbe, "GET /api/boats (seed check)");
        Assert.True(Prop(boatsProbe.Data, "totalCount").GetInt32() > 0, "no boat models seeded");

        using var listings = await client.GetAsync("api/listings?page=1&pageSize=1");
        var listingsProbe = await RecordAsync(listings);
        AssertOk(listingsProbe, "GET /api/listings (seed check)");
        Assert.True(Prop(listingsProbe.Data, "totalCount").GetInt32() > 0, "no boat listings seeded");
    }

    [Given(@"I am logged in as a registered user")]
    public async Task GivenIAmLoggedInAsARegisteredUser()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsStandardUserAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.StandardUserId, E2ETestServerFixture.StandardUserEmail);
    }

    [Given(@"I am logged in as a Pro user")]
    public async Task GivenIAmLoggedInAsAProUser()
    {
        var authHelper = new AuthenticationHelper(ServerFixture, FrontendUrl);
        await authHelper.LoginAsProUserAsync(Page);
        E2EApiProbe.AdoptUiIdentity(_scenarioContext, E2ETestServerFixture.ProUserId, E2ETestServerFixture.ProUserEmail);
    }

    [Given(@"I am logged in as a registered user with AutoWatchFavorites enabled")]
    public async Task GivenIAmLoggedInWithAutoWatchFavoritesEnabled()
    {
        await GivenIAmLoggedInAsARegisteredUser();
        var probe = await PutAsync("api/notifications/preferences", new { autoWatchFavorites = true });
        AssertOk(probe, "PUT /api/notifications/preferences");
        Assert.True(Prop(probe.Data, "autoWatchFavorites").ValueKind == JsonValueKind.True,
            "AutoWatchFavorites did not persist as true");
    }

    // ─── IBoatModelQueryManager ──────────────────────────────────────

    [When(@"I navigate to the boat-models catalog")]
    public async Task WhenINavigateToTheBoatModelsCatalog()
    {
        await GetAsync("api/boats?page=1&pageSize=25");
    }

    [Then(@"the boat-models list should render at least one active model")]
    public void ThenTheBoatModelsListShouldRenderAtLeastOneActiveModel()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/boats");
        var items = probe.Items;
        Assert.True(items.GetArrayLength() > 0, "boat-model catalog returned no items");
        Assert.Contains(items.EnumerateArray(), i =>
            !TryProp(i, "isActive", out var a) || a.ValueKind != JsonValueKind.False);
    }

    [Then(@"every item should expose Make, Model, and the primary image URL")]
    public void ThenEveryItemShouldExposeMakeModelAndPrimaryImageUrl()
    {
        foreach (var item in Last().Items.EnumerateArray())
        {
            Assert.False(string.IsNullOrWhiteSpace(Prop(item, "make").GetString()), $"item without make: {Describe(item)}");
            Assert.False(string.IsNullOrWhiteSpace(Prop(item, "model").GetString()), $"item without model: {Describe(item)}");
            // The seed does not attach images to every model; the contract is
            // that the DTO carries the property, not that it is non-null.
            Assert.True(TryProp(item, "primaryImageUrl", out _), $"item without primaryImageUrl: {Describe(item)}");
        }
    }

    // ─── IBoatModelCrudManager ───────────────────────────────────────

    [When(@"I submit a new boat model with make ""(.*)"" and model ""(.*)""")]
    public async Task WhenISubmitANewBoatModel(string make, string model)
    {
        var probe = await PostAsync("api/boats", new { make, model, yearIntroduced = 2024, lengthOverall = 30 });
        _scenarioContext[CreatedModelKey] = (make, model);
        _scenarioContext[LastBodyKey] = probe.Root is { } r ? r.GetRawText() : "";
    }

    [Then(@"the boat model should be persisted and returned with a generated ID")]
    public void ThenTheBoatModelShouldBePersisted()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/boats");
        Assert.True(Prop(probe.Data, "id").GetInt32() > 0, $"created boat model has no id: {Describe(probe.Data)}");
    }

    [Then(@"^the boat model should be retrievable by make\+model$")]
    public async Task ThenTheBoatModelShouldBeRetrievableByMakeModel()
    {
        var (make, model) = _scenarioContext.Get<(string, string)>(CreatedModelKey);
        var probe = await GetAsync(
            $"api/boats/by-make-model?make={Uri.EscapeDataString(make)}&model={Uri.EscapeDataString(model)}");
        AssertOk(probe, "GET /api/boats/by-make-model");
        Assert.Equal(make, Prop(probe.Data, "make").GetString());
        Assert.Equal(model, Prop(probe.Data, "model").GetString());
    }

    // ─── IBoatModelComparisonManager ─────────────────────────────────

    [Given(@"there are at least (\d+) boat models in the catalog")]
    public async Task GivenThereAreAtLeastNBoatModels(int count)
    {
        var probe = await GetAsync($"api/boats?page=1&pageSize={Math.Max(count, 10)}");
        AssertOk(probe, "GET /api/boats");
        var ids = probe.Items.EnumerateArray().Select(i => Prop(i, "id").GetInt32()).ToList();
        Assert.True(ids.Count >= count, $"need {count} boat models, catalog has {ids.Count}");
        _scenarioContext[ModelIdsKey] = ids;
    }

    [Given(@"there is at least one boat model in the catalog")]
    public Task GivenThereIsAtLeastOneBoatModel() => GivenThereAreAtLeastNBoatModels(1);

    [When(@"I request a comparison of those (\d+) boat models")]
    public async Task WhenIRequestAComparisonOfBoatModels(int count)
    {
        var ids = _scenarioContext.Get<List<int>>(ModelIdsKey).Take(count).ToList();
        await PostAsync("api/boats/compare", new { boatIds = ids });
    }

    [Then(@"the response should include the boat DTOs and a non-empty Metrics map")]
    public void ThenTheResponseShouldIncludeTheBoatDtosAndMetrics()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/boats/compare");
        Assert.True(Prop(probe.Data, "boats").GetArrayLength() >= 2, $"comparison returned fewer than 2 boats: {Describe(probe.Data)}");
        Assert.True(Prop(probe.Data, "metrics").EnumerateObject().Any(), "comparison Metrics map is empty");
    }

    [Then(@"every metric row should have BestBoatId and WorstBoatId set")]
    public void ThenEveryMetricRowShouldHaveBestAndWorstBoatId()
    {
        var metrics = Prop(Last().Data, "metrics");
        var checkedRows = 0;
        foreach (var metric in metrics.EnumerateObject())
        {
            // A metric no compared model has a value for (the seed leaves
            // e.g. displacement empty) cannot rank anything; the contract is
            // about rows that do carry values.
            var values = Prop(metric.Value, "values");
            if (!values.EnumerateObject().Any(v => !IsNull(v.Value))) continue;
            checkedRows++;
            Assert.False(IsNull(Prop(metric.Value, "bestBoatId")), $"metric '{metric.Name}' has no bestBoatId");
            Assert.False(IsNull(Prop(metric.Value, "worstBoatId")), $"metric '{metric.Name}' has no worstBoatId");
        }
        Assert.True(checkedRows > 0, "no metric row carried any value — nothing to rank");
    }

    // ─── IBoatModelScrapingManager ───────────────────────────────────

    [When(@"I trigger boat-specs scraping for the first boat model")]
    public async Task WhenITriggerBoatSpecsScrapingForTheFirstBoatModel()
    {
        var id = _scenarioContext.Get<List<int>>(ModelIdsKey).First();
        await PostAsync($"api/boats/{id}/scrape", null);
    }

    [Then(@"the response should contain a non-empty success message")]
    public void ThenTheResponseShouldContainANonEmptySuccessMessage()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/boats/{id}/scrape");
        Assert.False(string.IsNullOrWhiteSpace(Prop(probe.Root!.Value, "message").GetString()), "envelope message is empty");
    }

    // ─── IBoatModelCoverageManager ───────────────────────────────────

    [When(@"I open the boat-data coverage admin panel")]
    public async Task WhenIOpenTheBoatDataCoverageAdminPanel()
    {
        await GetAsync("api/boats/coverage");
    }

    [Then(@"the coverage panel should report TotalBoats and FieldCoverage entries")]
    public void ThenTheCoveragePanelShouldReportTotalBoatsAndFieldCoverage()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/boats/coverage");
        Assert.True(Prop(probe.Data, "totalBoats").GetInt32() > 0, "coverage totalBoats is 0");
        var coverage = Prop(probe.Data, "fieldCoverage");
        Assert.True(coverage.ValueKind == JsonValueKind.Object && coverage.EnumerateObject().Any(),
            $"fieldCoverage is empty: {Describe(probe.Data)}");
    }

    // ─── IBoatModelFavoritesManager ──────────────────────────────────

    [When(@"I add the first boat model to my favorites")]
    public async Task WhenIAddTheFirstBoatModelToMyFavorites()
    {
        var catalog = await GetAsync("api/boats?page=1&pageSize=1");
        AssertOk(catalog, "GET /api/boats");
        var first = catalog.Items.EnumerateArray().First();
        var id = Prop(first, "id").GetInt32();
        _scenarioContext[FavoritedModelKey] = id;
        _scenarioContext[FavoritedModelMakeKey] = Prop(first, "make").GetString() ?? "";

        // The action binds [FromBody] string? notes — a JSON string, not an object.
        var probe = await PostAsync($"api/boats/{id}/favorite", "e2e: god-class split check");
        AssertOk(probe, "POST /api/boats/{id}/favorite");
    }

    [Then(@"the model should appear in my favorited models")]
    public async Task ThenTheModelShouldAppearInMyFavoritedModels()
    {
        var id = _scenarioContext.Get<int>(FavoritedModelKey);
        var probe = await GetAsync("api/favorites/models?page=1&pageSize=50");
        AssertOk(probe, "GET /api/favorites/models");
        Assert.Contains(probe.Items.EnumerateArray(), i => Prop(i, "boatId").GetInt32() == id);
    }

    private async Task<List<JsonElement>> SubscriptionsOfKindAsync(string kind)
    {
        var probe = await GetAsync("api/alert-subscriptions?page=1&pageSize=100");
        AssertOk(probe, "GET /api/alert-subscriptions");
        return probe.Items.EnumerateArray()
            .Where(s => string.Equals(Prop(s, "kind").GetString(), kind, StringComparison.OrdinalIgnoreCase))
            .Where(s => !TryProp(s, "isActive", out var a) || a.ValueKind != JsonValueKind.False)
            .ToList();
    }

    [Then(@"a BoatWatch subscription should exist for that favorite")]
    public async Task ThenABoatWatchSubscriptionShouldExistForThatFavorite()
    {
        var watches = await SubscriptionsOfKindAsync("BoatWatch");
        if (_scenarioContext.TryGetValue(FavoritedListingKey, out int listingId))
        {
            // Listing favorite: the cascade writes {"boatListingId": N, ...}.
            Assert.Contains(watches, w => CriteriaHas(w, "boatListingId", listingId));
        }
        else
        {
            // Model favorite: the cascade names the watch after the model and
            // keys it on the favorite row, so match on the make/model name.
            var make = _scenarioContext.Get<string>(FavoritedModelMakeKey);
            Assert.Contains(watches, w =>
                (Prop(w, "name").GetString() ?? "").Contains(make, StringComparison.OrdinalIgnoreCase));
        }
    }

    private static bool CriteriaHas(JsonElement subscription, string property, int expected)
    {
        var raw = Prop(subscription, "criteriaJson").GetString();
        if (string.IsNullOrWhiteSpace(raw)) return false;
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return TryProp(doc.RootElement, property, out var v)
                && v.ValueKind == JsonValueKind.Number
                && v.GetInt32() == expected;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    [Then(@"a DreamBoatWatch subscription should exist when the model has a non-empty Make")]
    public async Task ThenADreamBoatWatchSubscriptionShouldExist()
    {
        var make = _scenarioContext.Get<string>(FavoritedModelMakeKey);
        if (string.IsNullOrWhiteSpace(make)) return; // contract: no make, no dream watch
        var dreams = await SubscriptionsOfKindAsync("DreamBoatWatch");
        Assert.Contains(dreams, d =>
            (Prop(d, "criteriaJson").GetString() ?? "").Contains(make, StringComparison.OrdinalIgnoreCase)
            || (Prop(d, "name").GetString() ?? "").Contains(make, StringComparison.OrdinalIgnoreCase));
    }

    // ─── IBoatListingSearchManager ───────────────────────────────────

    [When(@"I navigate to the public listings catalog")]
    public async Task WhenINavigateToThePublicListingsCatalog()
    {
        await GetAsync("api/listings?page=1&pageSize=25", authenticated: false);
    }

    [Then(@"the listings list should render at least one active listing")]
    public void ThenTheListingsListShouldRenderAtLeastOneActiveListing()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/listings");
        Assert.True(probe.Items.GetArrayLength() > 0, "listings catalog returned no items");
    }

    [Then(@"^every listing should expose DealScore and DealScoreBasis \(or InsufficientData\)$")]
    public void ThenEveryListingShouldExposeDealScoreAndBasis()
    {
        foreach (var item in Last().Items.EnumerateArray())
        {
            Assert.True(TryProp(item, "dealScore", out _), $"listing without dealScore: {Describe(item)}");
            var basis = Prop(item, "dealScoreBasis");
            Assert.True(basis.ValueKind == JsonValueKind.Object, $"listing without dealScoreBasis: {Describe(item)}");
            var status = Prop(basis, "status").GetString();
            Assert.True(status is "Ok" or "InsufficientData",
                $"dealScoreBasis.status must be Ok or InsufficientData, got '{status}'");
        }
    }

    // ─── IBoatListingDetailsManager ──────────────────────────────────

    [Given(@"there are at least (\d+) active boat listings")]
    public async Task GivenThereAreAtLeastNActiveBoatListings(int count)
    {
        var probe = await GetAsync($"api/listings?page=1&pageSize={Math.Max(count, 10)}", authenticated: false);
        AssertOk(probe, "GET /api/listings");
        var listings = probe.Items.EnumerateArray()
            .Select(i => (Id: Prop(i, "id").GetInt32(), Price: TryProp(i, "price", out var p) && p.ValueKind == JsonValueKind.Number ? p.GetDecimal() : (decimal?)null))
            .ToList();
        Assert.True(listings.Count >= count, $"need {count} listings, catalog has {listings.Count}");
        _scenarioContext[ListingIdsKey] = listings;
    }

    [Given(@"there is at least one active boat listing")]
    public Task GivenThereIsAtLeastOneActiveBoatListing() => GivenThereAreAtLeastNActiveBoatListings(1);

    private int FirstListingId() => _scenarioContext.Get<List<(int Id, decimal? Price)>>(ListingIdsKey).First().Id;

    /// <summary>
    /// A seeded listing the current user has NOT favorited yet. The E2E
    /// activity seeder pre-favorites a few listings for the standard user
    /// and the DB is reset once per feature, so "favorite the first
    /// listing" would answer 400 "already in favorites" instead of
    /// exercising the create path this feature is about.
    /// </summary>
    private async Task<int> UnfavoritedListingIdAsync()
    {
        var feed = await GetAsync("api/listings/favorites?page=1&pageSize=200");
        AssertOk(feed, "GET /api/listings/favorites");
        var taken = feed.Items.EnumerateArray().Select(f => Prop(f, "boatListingId").GetInt32()).ToHashSet();
        var candidates = _scenarioContext.Get<List<(int Id, decimal? Price)>>(ListingIdsKey);
        var free = candidates.Select(c => c.Id).FirstOrDefault(id => !taken.Contains(id));
        Assert.True(free > 0, $"every seeded listing is already favorited by this user ({string.Join(",", taken)})");
        return free;
    }

    [When(@"I open the listing detail modal for that listing")]
    public async Task WhenIOpenTheListingDetailModalForThatListing()
    {
        await GetAsync($"api/listings/details/{FirstListingId()}");
    }

    [Then(@"the modal response should include MarketAnalysis, ConditionAnalysis, and ComfortRating")]
    public void ThenTheModalResponseShouldIncludeComputedAnalytics()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/listings/details/{id}");
        foreach (var key in new[] { "marketAnalysis", "conditionAnalysis", "comfortRating" })
        {
            Assert.True(TryProp(probe.Data, key, out _), $"listing details lack '{key}': {Describe(probe.Data)}");
        }
    }

    // ─── IBoatListingAIAnalysisManager ───────────────────────────────

    [When(@"I request the AI condition analysis for that listing")]
    public async Task WhenIRequestTheAiConditionAnalysisForThatListing()
    {
        await PostAsync($"api/listings/{FirstListingId()}/condition-analysis", null);
    }

    [Then(@"the response should include a numeric ConditionScore")]
    public void ThenTheResponseShouldIncludeANumericConditionScore()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/listings/{id}/condition-analysis");
        Assert.Equal(JsonValueKind.Number, Prop(probe.Data, "conditionScore").ValueKind);
    }

    // ─── IBoatListingComparisonManager ───────────────────────────────

    [When(@"I request a comparison of those (\d+) listings")]
    public async Task WhenIRequestAComparisonOfListings(int count)
    {
        var ids = _scenarioContext.Get<List<(int Id, decimal? Price)>>(ListingIdsKey).Take(count).Select(l => l.Id).ToList();
        await PostAsync("api/listings/compare", new { boatIds = ids });
    }

    [Then(@"the response should include the listing DTOs and a non-empty Metrics map")]
    public void ThenTheResponseShouldIncludeTheListingDtosAndMetrics()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/listings/compare");
        Assert.True(Prop(probe.Data, "listings").GetArrayLength() >= 2, $"comparison returned fewer than 2 listings: {Describe(probe.Data)}");
        Assert.True(Prop(probe.Data, "metrics").EnumerateObject().Any(), "comparison Metrics map is empty");
    }

    [Then(@"the Price metric should have BestListingId set to the cheapest listing")]
    public void ThenThePriceMetricShouldHaveBestListingIdSetToTheCheapest()
    {
        var data = Last().Data;
        var listings = Prop(data, "listings").EnumerateArray()
            .Select(l => (Id: Prop(l, "id").GetInt32(), Price: Prop(l, "price").GetDecimal()))
            .ToList();
        var cheapest = listings.OrderBy(l => l.Price).First().Id;
        var price = Prop(Prop(data, "metrics"), "price");
        Assert.Equal(cheapest, Prop(price, "bestListingId").GetInt32());
    }

    // ─── IBoatListingRecommendationsManager ──────────────────────────

    [When(@"I request recommendations with my saved preferences")]
    public async Task WhenIRequestRecommendationsWithMySavedPreferences()
    {
        // Empty request = "use whatever preferences the user saved".
        await PostAsync("api/listings/recommendations?page=1&pageSize=10", new { });
    }

    [Then(@"^the recommendations response should be a list \(possibly empty\) of listing DTOs$")]
    public void ThenTheRecommendationsResponseShouldBeAList()
    {
        var probe = Last();
        AssertOk(probe, "POST /api/listings/recommendations");
        var items = probe.Items;
        foreach (var item in items.EnumerateArray())
        {
            Assert.True(TryProp(item, "id", out _) && TryProp(item, "title", out _), $"not a listing DTO: {Describe(item)}");
        }
    }

    // ─── IBoatListingDealAnalysisManager ─────────────────────────────

    [Given(@"there is at least one active listing with a non-null DealScore")]
    public async Task GivenThereIsAtLeastOneActiveListingWithANonNullDealScore()
    {
        var probe = await GetAsync("api/listings?page=1&pageSize=50", authenticated: false);
        AssertOk(probe, "GET /api/listings");
        Assert.Contains(probe.Items.EnumerateArray(), i =>
            TryProp(i, "dealScore", out var s) && s.ValueKind == JsonValueKind.Number);
    }

    [When(@"I open the top-deals leaderboard")]
    public async Task WhenIOpenTheTopDealsLeaderboard()
    {
        await GetAsync("api/listings/top-deals", authenticated: false);
    }

    [Then(@"the leaderboard should return at least one entry ranked by DealScore")]
    public void ThenTheLeaderboardShouldReturnAtLeastOneEntryRankedByDealScore()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/listings/top-deals");
        var scores = probe.Items.EnumerateArray().Select(i => Prop(i, "dealScore").GetDouble()).ToList();
        Assert.True(scores.Count > 0, "top-deals leaderboard is empty");
        for (var i = 1; i < scores.Count; i++)
        {
            Assert.True(scores[i] <= scores[i - 1], $"leaderboard not ranked by dealScore: {string.Join(",", scores)}");
        }
    }

    // ─── IBoatListingFavoritesManager ────────────────────────────────

    [When(@"I add that listing to my favorites")]
    public async Task WhenIAddThatListingToMyFavorites()
    {
        var id = await UnfavoritedListingIdAsync();
        _scenarioContext[FavoritedListingKey] = id;
        var probe = await PostAsync($"api/listings/{id}/favorite", new { });
        AssertOk(probe, "POST /api/listings/{id}/favorite");
    }

    [Then(@"a baseline PriceHistory row should exist for that listing")]
    public async Task ThenABaselinePriceHistoryRowShouldExistForThatListing()
    {
        var id = _scenarioContext.Get<int>(FavoritedListingKey);
        var probe = await GetAsync($"api/listings/{id}/price-history");
        AssertOk(probe, "GET /api/listings/{id}/price-history");
        Assert.True(probe.Items.GetArrayLength() > 0, $"no price-history rows for listing {id}");
    }

    // ─── IBoatListingFavoriteAlertsManager ───────────────────────────

    [Given(@"I have at least one favorited listing with an active BoatWatch subscription")]
    public async Task GivenIHaveAFavoritedListingWithAnActiveBoatWatch()
    {
        await GivenThereAreAtLeastNActiveBoatListings(10);
        var id = await UnfavoritedListingIdAsync();
        _scenarioContext[FavoritedListingKey] = id;
        var favorite = await PostAsync($"api/listings/{id}/favorite", new { });
        AssertOk(favorite, "POST /api/listings/{id}/favorite");

        // Find the favorite row and attach the explicit favorite-bound alert
        // (idempotent: "Alert already exists" when auto-watch made one).
        var feed = await GetAsync("api/listings/favorites?page=1&pageSize=100");
        AssertOk(feed, "GET /api/listings/favorites");
        var row = feed.Items.EnumerateArray().First(f => Prop(f, "boatListingId").GetInt32() == id);
        var favoriteId = Prop(row, "id").GetInt32();
        var alert = await PostAsync($"api/listings/favorites/{favoriteId}/alert", null);
        AssertOk(alert, "POST /api/listings/favorites/{favoriteId}/alert");

        var watches = await SubscriptionsOfKindAsync("BoatWatch");
        Assert.Contains(watches, w => CriteriaHas(w, "boatListingId", id));
    }

    [When(@"I open the favorites-with-alerts feed")]
    public async Task WhenIOpenTheFavoritesWithAlertsFeed()
    {
        await GetAsync("api/listings/favorites?page=1&pageSize=100");
    }

    private JsonElement FavoritedFeedRow()
    {
        var id = _scenarioContext.Get<int>(FavoritedListingKey);
        var probe = Last();
        AssertOk(probe, "GET /api/listings/favorites");
        var row = probe.Items.EnumerateArray().FirstOrDefault(f => Prop(f, "boatListingId").GetInt32() == id);
        Assert.True(row.ValueKind == JsonValueKind.Object, $"favorites feed has no row for listing {id}");
        return row;
    }

    [Then(@"the feed should include HasAlert=true for that favorite")]
    public void ThenTheFeedShouldIncludeHasAlertTrueForThatFavorite()
    {
        var row = FavoritedFeedRow();
        Assert.True(Prop(row, "hasAlert").ValueKind == JsonValueKind.True, $"hasAlert is not true: {Describe(row)}");
        Assert.False(IsNull(Prop(row, "alertId")), $"alertId is null: {Describe(row)}");
    }

    [Then(@"the feed should include PriceWhenFavorited and PriceChangeSinceFavorited")]
    public void ThenTheFeedShouldIncludePriceWhenFavoritedAndPriceChange()
    {
        var row = FavoritedFeedRow();
        Assert.Equal(JsonValueKind.Number, Prop(row, "priceWhenFavorited").ValueKind);
        // Nothing has repriced the listing inside this scenario, so the
        // delta is legitimately null; the contract is that the DTO carries it.
        Assert.True(TryProp(row, "priceChangeSinceFavorited", out _), $"row lacks priceChangeSinceFavorited: {Describe(row)}");
    }

    // ─── IBoatListingMarketManager ───────────────────────────────────

    [When(@"I request the market-stats summary")]
    public async Task WhenIRequestTheMarketStatsSummary()
    {
        await GetAsync("api/listings/market-stats", authenticated: false);
    }

    [Then(@"the response should include TotalListings, AvgPrice, and TopMakes")]
    public void ThenTheResponseShouldIncludeTotalListingsAvgPriceAndTopMakes()
    {
        var probe = Last();
        AssertOk(probe, "GET /api/listings/market-stats");
        Assert.True(Prop(probe.Data, "totalListings").GetInt32() > 0, "totalListings is 0");
        Assert.Equal(JsonValueKind.Number, Prop(probe.Data, "avgPrice").ValueKind);
        Assert.True(Prop(probe.Data, "topMakes").GetArrayLength() > 0, "topMakes is empty");
    }
}
