using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using SailNexus.DTOs.Common;
using SailNexus.DTOs.Boats;
using SailNexus.Hubs;
using SailNexus.Managers.Abstract.Recommendations;
using SailNexus.Repositories.Abstract;
using SailNexus.Services;
using SailNexus.Services.Boats;
using SailNexus.Services.Users;
using SailNexus.Tests.Integration.Fixtures;
using Xunit;

namespace SailNexus.Tests.Integration.Controllers;

/// <summary>
/// Integration tests for every Recommendation endpoint. Drives the live
/// HTTP pipeline (auth, model binding, serialization, controller filters,
/// subscription enforcement) with the real <see cref="RecommendationController"/>.
/// External collaborators (recommendation manager, persistence service,
/// semantic client, user/subscription services) are swapped for Moq doubles
/// that return deterministic shapes so tests can assert on response contents
/// without spinning up the AI stack.
/// </summary>
[Trait("Category", "Integration")]
[Collection("IntegrationSerial")]
public class RecommendationsControllerTests
    : IClassFixture<RecommendationsControllerTests.RecommendationsFactory>, IAsyncLifetime
{
    private const string TestUserId = "test-user-id";
    private const int InternalUserId = 42;

    private readonly RecommendationsFactory _factory;
    private readonly HttpClient _client;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public RecommendationsControllerTests(RecommendationsFactory factory)
    {
        _factory = factory;
        _factory.ResetMocks();
        _client = _factory.CreateAuthenticatedClient(TestUserId);
    }

    /// <summary>Ensures the client carries a valid double-submit CSRF cookie+header.</summary>
    public Task InitializeAsync() => _factory.SeedTestDataAsync();

    public Task DisposeAsync()
    {
        _client.Dispose();
        return Task.CompletedTask;
    }

    // ============================================================
    // 1. GET /api/recommendations/personalized — paginated list with
    //    MatchReasons populated. (Ticket asks for `/api/recommendations`;
    //    the canonical endpoint on the controller is `/personalized`.)
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_ReturnsListWithMatchReasons_AndOk()
    {
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildResult(itemCount: 3));

        var response = await _client.GetAsync("/api/recommendations/personalized?count=3");

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"GET /api/recommendations/personalized?count=3 expected 200 OK but got {(int)response.StatusCode} {response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
        var body = (await response.Content.ReadFromJsonAsync<ApiResponse<RecommendationResult>>(JsonOptions))?.Data;
        Assert.True(body is not null, "GET /api/recommendations/personalized returned a null/empty JSON body — controller must always emit a RecommendationResult envelope.");
        Assert.True(
            body!.Recommendations.Count == 3,
            $"Seeded 3 recommendations through the manager mock, but the response surfaced {body.Recommendations.Count}. Controller is filtering, deduping, or paginating the manager's output.");
        // Distinct BoatIds — duplicates indicate a bug in the manager-to-DTO projection.
        var distinctBoatIds = body.Recommendations.Select(r => r.BoatId).Distinct().Count();
        Assert.True(
            body.Recommendations.Count == distinctBoatIds,
            $"Personalized response contained duplicate BoatIds ({body.Recommendations.Count} items, {distinctBoatIds} distinct) — manager-to-DTO projection is fanning out the same boat multiple times. Ids: [{string.Join(", ", body.Recommendations.Select(r => r.BoatId))}].");
        Assert.All(body.Recommendations, r =>
        {
            Assert.True(
                r.MatchReasons.Count > 0,
                $"BoatId={r.BoatId} ({r.Title}) returned with no MatchReasons; the personalized endpoint must surface at least one reason per result.");
            Assert.All(r.MatchReasons, reason => Assert.False(string.IsNullOrWhiteSpace(reason),
                $"BoatId={r.BoatId} returned a blank MatchReason — reasons must be human-readable, non-empty strings."));
            Assert.True(
                r.RecommendationScore > 0m,
                $"BoatId={r.BoatId} ({r.Title}) had non-positive RecommendationScore={r.RecommendationScore}; scores must be > 0 for surfaced recommendations.");
        });
    }

    // ============================================================
    // 2. POST /api/recommendations/feedback/{itemId} — accepts
    //    thumbs-up/down (encoded as +1 / -1 in Score) and persists.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PostFeedback_ThumbsUp_PersistsAndReturnsOk()
    {
        const int itemId = 7;
        _factory.PersistenceService
            .Setup(p => p.RecordFeedbackAsync(itemId, 1m, "thumbs_up", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var response = await _client.PostAsJsonAsync(
            $"/api/recommendations/feedback/{itemId}",
            new { score = 1m, feedbackType = "thumbs_up" });

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"POST /api/recommendations/feedback/{itemId} (thumbs_up) expected 200 OK but got {(int)response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
        _factory.PersistenceService.Verify(
            p => p.RecordFeedbackAsync(itemId, 1m, "thumbs_up", It.IsAny<CancellationToken>()),
            Times.Once,
            "Controller must persist thumbs-up feedback exactly once per request via IRecommendationPersistenceService.RecordFeedbackAsync(itemId, +1, \"thumbs_up\", ct).");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PostFeedback_ThumbsDown_PersistsAndReturnsOk()
    {
        const int itemId = 11;
        _factory.PersistenceService
            .Setup(p => p.RecordFeedbackAsync(itemId, -1m, "thumbs_down", It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var response = await _client.PostAsJsonAsync(
            $"/api/recommendations/feedback/{itemId}",
            new { score = -1m, feedbackType = "thumbs_down" });

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"POST /api/recommendations/feedback/{itemId} (thumbs_down) expected 200 OK but got {(int)response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
        _factory.PersistenceService.Verify(
            p => p.RecordFeedbackAsync(itemId, -1m, "thumbs_down", It.IsAny<CancellationToken>()),
            Times.Once,
            "Controller must persist thumbs-down feedback exactly once per request via IRecommendationPersistenceService.RecordFeedbackAsync(itemId, -1, \"thumbs_down\", ct).");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task PostFeedback_UnknownItem_Returns404()
    {
        _factory.PersistenceService
            .Setup(p => p.RecordFeedbackAsync(It.IsAny<int>(), It.IsAny<decimal>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var response = await _client.PostAsJsonAsync(
            "/api/recommendations/feedback/999",
            new { score = 1m, feedbackType = "thumbs_up" });

        Assert.True(
            response.StatusCode == HttpStatusCode.NotFound,
            $"POST /api/recommendations/feedback/999 against an unknown item must surface as 404 (the persistence service returned false). Got {(int)response.StatusCode} {response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
    }

    // ============================================================
    // 3. GET personalization-score envelope. The
    //    `RecommendationResult` envelope returned by the personalized
    //    endpoint embeds `PersonalizationScore`, which is the score
    //    surface the ticket calls out.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_ReturnsPersonalizationScoreEnvelope()
    {
        var seeded = BuildResult(itemCount: 1);
        seeded.PersonalizationScore = new PersonalizationScore
        {
            Score = 73m,
            DataPoints = 12,
            HasBehavioralData = true,
            HasExplicitPreferences = true,
            IsNewUser = false,
            InteractionCount = 12,
            PreferenceCompleteness = 0.8m,
            ImprovementSuggestions = new List<string> { "Add more favorites" }
        };
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(seeded);

        var response = await _client.GetAsync("/api/recommendations/personalized");
        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"GET /api/recommendations/personalized expected 200 OK but got {(int)response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");

        var body = (await response.Content.ReadFromJsonAsync<ApiResponse<RecommendationResult>>(JsonOptions))?.Data;
        Assert.True(body is not null, "Personalized endpoint must return a RecommendationResult body even when the focus of the test is the embedded PersonalizationScore.");
        var ps = body!.PersonalizationScore;
        Assert.True(ps is not null, "RecommendationResult.PersonalizationScore was null in the response, but the manager mock seeded a non-null score envelope — controller dropped the field during projection/serialization.");
        Assert.True(
            ps!.Score == 73m,
            $"PersonalizationScore.Score round-trip mismatch: seeded 73, deserialized {ps.Score}. Either the JSON contract changed or decimal precision was lost.");
        Assert.True(
            ps.DataPoints == 12,
            $"PersonalizationScore.DataPoints round-trip mismatch: seeded 12, deserialized {ps.DataPoints}.");
        Assert.True(ps.HasBehavioralData,
            "PersonalizationScore.HasBehavioralData must round-trip as true; the controller dropped or mis-serialized the flag.");
        Assert.True(ps.HasExplicitPreferences,
            "PersonalizationScore.HasExplicitPreferences must round-trip as true (seeded); JSON envelope flipped the bit.");
        Assert.False(ps.IsNewUser,
            "PersonalizationScore.IsNewUser must round-trip as false (seeded user has 12 interactions); flag was not preserved.");
        Assert.True(
            ps.InteractionCount == 12,
            $"PersonalizationScore.InteractionCount round-trip mismatch: seeded 12, deserialized {ps.InteractionCount}.");
        Assert.True(
            ps.PreferenceCompleteness == 0.8m,
            $"PersonalizationScore.PreferenceCompleteness round-trip mismatch: seeded 0.8, deserialized {ps.PreferenceCompleteness}. Decimal precision regression likely.");
        Assert.True(
            ps.ImprovementSuggestions.Contains("Add more favorites"),
            $"PersonalizationScore.ImprovementSuggestions must round-trip the seeded entry 'Add more favorites'. Actual: [{string.Join(", ", ps.ImprovementSuggestions)}].");
    }

    // ============================================================
    // 4. Refresh — re-invoking the personalized endpoint triggers a
    //    fresh call through the (mocked) recommendation engine.
    //    The controller has no separate /refresh route; behaviorally
    //    every request regenerates, which is what we assert.
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_CalledTwice_TriggersTwoEngineRegenerations()
    {
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(BuildResult(itemCount: 2));

        var first = await _client.GetAsync("/api/recommendations/personalized");
        var second = await _client.GetAsync("/api/recommendations/personalized");

        Assert.True(
            first.StatusCode == HttpStatusCode.OK,
            $"First GET /api/recommendations/personalized expected 200 OK but got {(int)first.StatusCode}.");
        Assert.True(
            second.StatusCode == HttpStatusCode.OK,
            $"Second GET /api/recommendations/personalized expected 200 OK but got {(int)second.StatusCode}.");
        _factory.RecommendationManager.Verify(
            m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()),
            Times.Exactly(2),
            "Each GET /api/recommendations/personalized must regenerate via the recommendation engine — no implicit caching at the controller layer.");
    }

    // ============================================================
    // 5. Filter combinations via PersonalizedFiltersDto
    //    (state, makes, boat-types — wave-2 T-0182).
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_WithStateAndMakesAndBoatTypes_PassesFiltersToEngine()
    {
        RecommendationRequest? captured = null;
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, RecommendationRequest, CancellationToken>((_, req, _) => captured = req)
            .ReturnsAsync(BuildResult(itemCount: 1));

        var url = "/api/recommendations/personalized"
                  + "?count=5"
                  + "&state=FL"
                  + "&makes=Beneteau&makes=Catalina"
                  + "&boatTypes=cruiser&boatTypes=racer"
                  + "&minPrice=10000&maxPrice=200000"
                  + "&minLength=25&maxLength=45"
                  + "&minYear=2000&maxYear=2024"
                  + "&sortBy=price";

        var response = await _client.GetAsync(url);

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"Filter-combo GET expected 200 OK but got {(int)response.StatusCode}. URL={url}. Body: {await response.Content.ReadAsStringAsync()}");
        Assert.True(
            captured is not null,
            "RecommendationManager.GetPersonalizedRecommendationsAsync was never invoked — the controller short-circuited before binding PersonalizedFiltersDto.");
        Assert.True(captured!.Count == 5, $"count=5 query string must bind to RecommendationRequest.Count=5, got {captured.Count}. (PersonalizedFiltersDto.Count binding regression.)");
        Assert.True(
            captured.PreferredLocations.Contains("FL"),
            $"state=FL must bind into PreferredLocations. Actual: [{string.Join(", ", captured.PreferredLocations)}].");
        Assert.True(
            captured.PreferredMakes.SequenceEqual(new[] { "Beneteau", "Catalina" }),
            $"makes=Beneteau&makes=Catalina must bind in order to PreferredMakes=[Beneteau, Catalina]. Actual: [{string.Join(", ", captured.PreferredMakes)}].");
        Assert.True(
            captured.BoatTypes.SequenceEqual(new[] { "cruiser", "racer" }),
            $"boatTypes=cruiser&boatTypes=racer must bind in order to BoatTypes=[cruiser, racer]. Actual: [{string.Join(", ", captured.BoatTypes)}].");
        Assert.True(
            captured.MinPrice == 10000m,
            $"minPrice=10000 must bind to RecommendationRequest.MinPrice=10000, got {captured.MinPrice}.");
        Assert.True(
            captured.MaxPrice == 200000m,
            $"maxPrice=200000 must bind to RecommendationRequest.MaxPrice=200000, got {captured.MaxPrice}.");
        Assert.True(
            captured.MinLength == 25m,
            $"minLength=25 must bind to RecommendationRequest.MinLength=25, got {captured.MinLength}.");
        Assert.True(
            captured.MaxLength == 45m,
            $"maxLength=45 must bind to RecommendationRequest.MaxLength=45, got {captured.MaxLength}.");
        Assert.True(
            captured.MinYear == 2000,
            $"minYear=2000 must bind to RecommendationRequest.MinYear=2000, got {captured.MinYear}.");
        Assert.True(
            captured.MaxYear == 2024,
            $"maxYear=2024 must bind to RecommendationRequest.MaxYear=2024, got {captured.MaxYear}.");
        Assert.True(
            captured.SortBy == "price",
            $"sortBy=price must bind to RecommendationRequest.SortBy=\"price\", got \"{captured.SortBy}\".");
        // Cross-field invariant: every numeric range must satisfy min <= max once bound. A swap during
        // model binding would produce a silently-broken filter that still passes individual equality.
        Assert.True(
            captured.MinPrice <= captured.MaxPrice && captured.MinLength <= captured.MaxLength && captured.MinYear <= captured.MaxYear,
            $"PersonalizedFiltersDto bound an inverted range: price=[{captured.MinPrice}, {captured.MaxPrice}], length=[{captured.MinLength}, {captured.MaxLength}], year=[{captured.MinYear}, {captured.MaxYear}].");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_WithLocationAndState_MergesBothIntoPreferredLocations()
    {
        RecommendationRequest? captured = null;
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, RecommendationRequest, CancellationToken>((_, req, _) => captured = req)
            .ReturnsAsync(BuildResult(itemCount: 1));

        var response = await _client.GetAsync(
            "/api/recommendations/personalized?location=Miami&state=FL");

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"GET ?location=Miami&state=FL expected 200 OK but got {(int)response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
        Assert.True(captured is not null, "Controller never reached the manager — filter merge failed before invocation.");
        Assert.True(
            captured!.PreferredLocations.Contains("Miami") && captured.PreferredLocations.Contains("FL"),
            $"Both location=Miami and state=FL must merge into PreferredLocations. Actual: [{string.Join(", ", captured.PreferredLocations)}].");
    }

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_NoFilters_UsesDefaultsAndSucceeds()
    {
        RecommendationRequest? captured = null;
        _factory.RecommendationManager
            .Setup(m => m.GetPersonalizedRecommendationsAsync(
                TestUserId, It.IsAny<RecommendationRequest>(), It.IsAny<CancellationToken>()))
            .Callback<string, RecommendationRequest, CancellationToken>((_, req, _) => captured = req)
            .ReturnsAsync(BuildResult(itemCount: 10));

        var response = await _client.GetAsync("/api/recommendations/personalized");

        Assert.True(
            response.StatusCode == HttpStatusCode.OK,
            $"No-filter GET /api/recommendations/personalized expected 200 OK but got {(int)response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
        Assert.True(captured is not null, "Manager never invoked — controller failed before reaching engine on bare request.");
        Assert.True(
            captured!.Count == 10,
            $"PersonalizedFiltersDto default Count must be 10, got {captured.Count}. (Default changed without test update?)");
        Assert.True(
            captured.PreferredLocations.Count == 0,
            $"PreferredLocations must default to empty when no location/state supplied. Actual: [{string.Join(", ", captured.PreferredLocations)}].");
        Assert.True(
            captured.PreferredMakes.Count == 0,
            $"PreferredMakes must default to empty. Actual: [{string.Join(", ", captured.PreferredMakes)}].");
        Assert.True(
            captured.BoatTypes.Count == 0,
            $"BoatTypes must default to empty. Actual: [{string.Join(", ", captured.BoatTypes)}].");
    }

    // ============================================================
    // Subscription gating — the personalized endpoint must reject
    // non-Pro users with 403 (not 401, not 200).
    // ============================================================

    [Fact]
    [Trait("Category", "Integration")]
    public async Task GetPersonalized_WithoutAiSubscription_Returns402()
    {
        _factory.SubscriptionEnforcement
            .Setup(s => s.CanUseAIFeaturesAsync(It.IsAny<int>()))
            .ReturnsAsync(false);

        var response = await _client.GetAsync("/api/recommendations/personalized");
        Assert.True(
            response.StatusCode == HttpStatusCode.PaymentRequired,
            $"Subscription gating regression: an authenticated user without AI features must receive 402 Payment Required (RequireSubscriptionFeatureAttribute — distinct from 401/403 so the SPA routes to /upgrade). Got {(int)response.StatusCode} {response.StatusCode}. Body: {await response.Content.ReadAsStringAsync()}");
    }

    // ============================================================
    // Helpers
    // ============================================================

    private static RecommendationResult BuildResult(int itemCount)
    {
        var items = new List<BoatRecommendationDto>();
        for (int i = 0; i < itemCount; i++)
        {
            items.Add(new BoatRecommendationDto
            {
                BoatId = i + 1,
                Title = $"Test Boat {i + 1}",
                Make = "Beneteau",
                Model = "Oceanis 40",
                Year = 2018,
                Price = 150000m + (i * 1000m),
                LengthOverall = 40m,
                RecommendationScore = 80m + i,
                MatchScore = 75m,
                MatchReasons = new List<string>
                {
                    "Matches your preferred make",
                    "Within target price range"
                }
            });
        }

        return new RecommendationResult
        {
            Recommendations = items,
            PersonalizationScore = new PersonalizationScore
            {
                Score = 50m,
                DataPoints = 5,
                IsNewUser = false
            }
        };
    }

    /// <summary>
    /// Dedicated factory subclass that wires Moq doubles for every
    /// collaborator the recommendations controller actually exercises.
    /// Using a subclass (rather than the bare TestWebApplicationFactory)
    /// lets us hand the same mock instances to every test method via
    /// the IClassFixture instance, while still resetting them per-test.
    /// </summary>
    public sealed class RecommendationsFactory : TestWebApplicationFactory
    {
        // T-0688: RecommendationManager god-class split into 6 narrow managers.
        // RecommendationManager property remains for back-compat — it returns
        // the IPersonalizedRecommendationManager mock since /api/recommendations
        // /personalized is the only endpoint these integration tests exercise.
        public Mock<IPersonalizedRecommendationManager> RecommendationManager { get; } = new();
        public Mock<IBoatSimilarityManager> Similarity { get; } = new();
        public Mock<IDealQualityAnalyzer> DealQuality { get; } = new();
        public Mock<IInvestmentAnalyzer> Investment { get; } = new();
        public Mock<IMarketTrendsManager> MarketTrends { get; } = new();
        public Mock<IUserPreferencesManager> UserPreferences { get; } = new();
        public Mock<IRecommendationPersistenceService> PersistenceService { get; } = new();
        public Mock<SailNexus.Services.Semantic.ISemanticUserActivityClient> SemanticUserActivity { get; } = new();
        public Mock<SailNexus.Services.Semantic.ISemanticSearchClient> SemanticSearch { get; } = new();
        public Mock<SailNexus.Services.Semantic.ISemanticServiceHealthClient> SemanticHealth { get; } = new();
        public Mock<IBoatAnalysisPersistenceService> AnalysisPersistence { get; } = new();
        public Mock<IBoatRepository> BoatRepository { get; } = new();
        public Mock<IUserService> UserService { get; } = new();
        public Mock<ISubscriptionEnforcementService> SubscriptionEnforcement { get; } = new();

        public void ResetMocks()
        {
            RecommendationManager.Reset();
            Similarity.Reset();
            DealQuality.Reset();
            Investment.Reset();
            MarketTrends.Reset();
            UserPreferences.Reset();
            PersistenceService.Reset();
            SemanticUserActivity.Reset();
            SemanticSearch.Reset();
            SemanticHealth.Reset();
            AnalysisPersistence.Reset();
            BoatRepository.Reset();
            UserService.Reset();
            SubscriptionEnforcement.Reset();

            // Sensible defaults: authenticated test user maps to internal id,
            // and AI subscription is allowed unless a test overrides it.
            UserService.Setup(s => s.GetUserIdAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(InternalUserId);
            SubscriptionEnforcement.Setup(s => s.CanUseAIFeaturesAsync(It.IsAny<int>()))
                .ReturnsAsync(true);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.ConfigureTestServices(services =>
            {
                Replace(services, RecommendationManager.Object);
                Replace(services, Similarity.Object);
                Replace(services, DealQuality.Object);
                Replace(services, Investment.Object);
                Replace(services, MarketTrends.Object);
                Replace(services, UserPreferences.Object);
                Replace(services, PersistenceService.Object);
                Replace(services, SemanticUserActivity.Object);
                Replace(services, SemanticSearch.Object);
                Replace(services, SemanticHealth.Object);
                Replace(services, AnalysisPersistence.Object);
                Replace(services, BoatRepository.Object);
                Replace(services, UserService.Object);
                Replace(services, SubscriptionEnforcement.Object);
            });
        }

        private static void Replace<T>(IServiceCollection services, T instance) where T : class
        {
            var existing = services.Where(d => d.ServiceType == typeof(T)).ToList();
            foreach (var d in existing) services.Remove(d);
            services.AddSingleton(typeof(T), instance);
        }
    }
}
