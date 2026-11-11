@e2e @boats @god-class-split @p1 @t-0688
Feature: BoatsManager + BoatListingsManager split out of the partial-class god-classes
  As an integration of the boats / listings SPA surface with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/BoatsManager.cs +
    Managers/Concrete/Boats/Models/BoatsManager.{Crud,DeleteAndCompare,Favorites,FilterOptions,Scraping,Stats}.cs
  and
    Managers/Concrete/BoatListingsManager.cs +
    Managers/Concrete/Boats/BoatListingsManager.{Comparison,Details,Favorites,Lifecycle,Mapping,Market,Search}.cs
  to keep serving its original URL after the T-0688 (Wave G) refactor split
  the two god-managers behind IBoatsManager / IBoatListingsManager into 16
  narrow interfaces under Managers.Abstract.Boats:
    Boat-model catalog (6 — was IBoatsManager):
      IBoatModelQueryManager       (5 — GetBoatsAsync, GetBoatByIdAsync,
                                        GetBoatByMakeModelAsync,
                                        GetBoatsByMakeAsync,
                                        GetFilterOptionsAsync)
      IBoatModelCrudManager        (3 — CreateBoatAsync, UpdateBoatAsync,
                                        DeleteBoatAsync)
      IBoatModelComparisonManager  (1 — CompareBoatsAsync)
      IBoatModelScrapingManager    (2 — TriggerBoatSpecsScrapingAsync,
                                        BulkTriggerBoatSpecsScrapingAsync)
      IBoatModelCoverageManager    (1 — GetBoatDataCoverageAsync)
      IBoatModelFavoritesManager   (3 — Add/Remove + paged read of
                                        UserFavoriteBoats, plus the
                                        BoatWatch/DreamBoatWatch
                                        auto-subscription cascade)
    Boat listings (10 — was IBoatListingsManager):
      IBoatListingSearchManager           (8 — paged GetBoatsAsync,
                                                GetListingsByBoatIdAsync,
                                                GetSearchSuggestionsAsync,
                                                ProcessNaturalLanguageSearchAsync,
                                                GetSimilarBoatsAsync,
                                                HybridSearchAsync,
                                                ExportSearchResultsAsync,
                                                GetFilterOptionsAsync)
      IBoatListingDetailsManager          (5 — GetBoatByIdAsync,
                                                GetBoatDetailsAsync,
                                                GetPriceHistoryAsync,
                                                GetNearbyBoatsAsync,
                                                GetBoatWithPriceHistoryAsync)
      IBoatListingAIAnalysisManager       (3 — AnalyzeBoatConditionAsync,
                                                GenerateNegotiationStrategyAsync,
                                                CheckListingAuthenticityAsync)
      IBoatListingComparisonManager       (1 — CompareBoatsAsync, 2-5 listings)
      IBoatListingLifecycleManager        (3 — Create/Update/DeleteListingAsync
                                                with audit + semantic re-index)
      IBoatListingRecommendationsManager  (1 — GetRecommendationsAsync)
      IBoatListingDealAnalysisManager     (3 — GetDealAnalysisAsync,
                                                GetDealAnalysesBatchAsync,
                                                GetTopDealsAsync)
      IBoatListingFavoritesManager        (4 — Add/RemoveFromFavoritesAsync,
                                                UpdateFavoriteStatusAsync,
                                                BackfillAutoWatchAlertsAsync)
      IBoatListingFavoriteAlertsManager   (4 — GetFavoritesWithAlertsAsync +
                                                CRUD on favorite-bound
                                                BoatWatch subscriptions +
                                                SimilarBoatWatch [Pro+])
      IBoatListingMarketManager           (2 — GetMarketStatsAsync,
                                                GetMarketAnalysisAsync)
  So that BoatsController, BoatListingsController, BoatListingSearchController,
  BoatListingDealsController, BoatListingWatchController, BoatListingAIController,
  BoatListingStatsController, BoatAIAnalysisController, FavoritesController, and
  MarketController keep serving their pre-split URLs byte-for-byte with narrowed
  constructor dependencies. Mapping helpers
  (BoatModelMappingHelpers + BoatListingMappingHelpers) preserve the BoatDto /
  BoatListingDto shapes and the deal-score/distance computation seams.

  Background:
    Given an active boat-model catalog seed

  # ===========================================
  # IBoatModelQueryManager — paged catalog
  # GET /api/boats — formerly served by
  # Managers/Concrete/Boats/Models/BoatsManager.Crud.cs's GetBoatsAsync on the
  # god IBoatsManager. Now served by the narrow IBoatModelQueryManager.
  # Class-level [Authorize]; a 401 would mean the auth gate was lost on the
  # split, a 404 would mean the URL moved.
  # ===========================================

  @smoke @p1
  Scenario: Boat-model paged catalog still lists active models after the manager split
    Given I am logged in as a registered user
    When I navigate to the boat-models catalog
    Then the boat-models list should render at least one active model
    And every item should expose Make, Model, and the primary image URL

  # ===========================================
  # IBoatModelCrudManager — admin create
  # POST /api/boats — formerly served by BoatsManager.Crud.cs's
  # CreateBoatAsync. Now served by IBoatModelCrudManager. Admin-gated.
  # ===========================================

  @p1
  Scenario: Admin can create a new boat model after the CRUD split
    Given I am logged in as an admin
    When I submit a new boat model with make "TestYard" and model "Splitter 30"
    Then the boat model should be persisted and returned with a generated ID
    And the boat model should be retrievable by make+model

  # ===========================================
  # IBoatModelComparisonManager — side-by-side
  # POST /api/boats/compare — formerly served by
  # BoatsManager.DeleteAndCompare.cs's CompareBoatsAsync. Now served by
  # IBoatModelComparisonManager.
  # ===========================================

  @p1
  Scenario: Boat-model side-by-side comparison still computes per-metric Best/Worst/Average
    Given I am logged in as a registered user
    And there are at least 2 boat models in the catalog
    When I request a comparison of those 2 boat models
    Then the response should include the boat DTOs and a non-empty Metrics map
    And every metric row should have BestBoatId and WorstBoatId set

  # ===========================================
  # IBoatModelScrapingManager — admin scrape trigger
  # POST /api/boats/{id}/scrape — formerly served by
  # BoatsManager.Scraping.cs's TriggerBoatSpecsScrapingAsync. Now served by
  # IBoatModelScrapingManager (which delegates to the new
  # IBoatSpecsScrapingTrigger after T-0688's BoatScrapingService split).
  # ===========================================

  @p1
  Scenario: Admin can trigger boat-specs scraping for an existing model
    Given I am logged in as an admin
    And there is at least one boat model in the catalog
    When I trigger boat-specs scraping for the first boat model
    Then the response should contain a non-empty success message

  # ===========================================
  # IBoatModelCoverageManager — admin coverage panel
  # GET /api/boats/coverage — formerly served by BoatsManager.Stats.cs's
  # GetBoatDataCoverageAsync. Now served by IBoatModelCoverageManager (with the
  # GetFieldPopulatedCountAsync helper inlined into the same impl).
  # ===========================================

  @p1
  Scenario: Admin coverage panel still reports field-by-field population stats
    Given I am logged in as an admin
    When I open the boat-data coverage admin panel
    Then the coverage panel should report TotalBoats and FieldCoverage entries

  # ===========================================
  # IBoatModelFavoritesManager — model-level favorites
  # POST/DELETE /api/boats/{id}/favorite — formerly served by
  # BoatsManager.Favorites.cs's Add/RemoveFromFavoritesAsync. Now served by
  # IBoatModelFavoritesManager (which preserves the auto-created BoatWatch +
  # DreamBoatWatch subscription cascade byte-for-byte).
  # ===========================================

  @p1
  Scenario: Favoriting a boat model still creates the BoatWatch + DreamBoatWatch subscriptions
    Given I am logged in as a registered user
    And there is at least one boat model in the catalog
    When I add the first boat model to my favorites
    Then the model should appear in my favorited models
    And a BoatWatch subscription should exist for that favorite
    And a DreamBoatWatch subscription should exist when the model has a non-empty Make

  # ===========================================
  # IBoatListingSearchManager — paged listings + filter options
  # GET /api/listings — formerly served by
  # Managers/Concrete/Boats/BoatListingsManager.Search.cs's GetBoatsAsync.
  # Now served by IBoatListingSearchManager. AllowAnonymous.
  # ===========================================

  @smoke @p1
  Scenario: Listings paged catalog still returns active listings after the search split
    When I navigate to the public listings catalog
    Then the listings list should render at least one active listing
    And every listing should expose DealScore and DealScoreBasis (or InsufficientData)

  # ===========================================
  # IBoatListingDetailsManager — modal detail
  # GET /api/listings/details/{id} — formerly served by
  # BoatListingsManager.Details.cs's GetBoatDetailsAsync. Now served by
  # IBoatListingDetailsManager.
  # ===========================================

  @p1
  Scenario: Listing detail modal still hydrates with computed analytics
    Given there is at least one active boat listing
    When I open the listing detail modal for that listing
    Then the modal response should include MarketAnalysis, ConditionAnalysis, and ComfortRating

  # ===========================================
  # IBoatListingAIAnalysisManager — Pro+ AI surface
  # POST /api/listings/{id}/condition-analysis — formerly served by
  # BoatListingsManager.Details.cs's AnalyzeBoatConditionAsync. Now served by
  # IBoatListingAIAnalysisManager. Pro+ gated.
  # ===========================================

  # @ignore: the E2E stack runs with no LLM backend (ManagedLlm disabled,
  # no llama-server sibling), so POST /api/listings/{id}/condition-analysis
  # answers 500 "LLM unavailable" by design there. Re-enable once the E2E
  # compose profile provisions a stub LLM endpoint.
  @p1 @ignore
  Scenario: Pro user can request the per-listing AI condition analysis
    Given I am logged in as a Pro user
    And there is at least one active boat listing
    When I request the AI condition analysis for that listing
    Then the response should include a numeric ConditionScore

  # ===========================================
  # IBoatListingComparisonManager — listing side-by-side
  # POST /api/listings/compare — formerly served by
  # BoatListingsManager.Comparison.cs's CompareBoatsAsync. Now served by
  # IBoatListingComparisonManager.
  # ===========================================

  @p1
  Scenario: Listing comparison still computes Price/Length/PricePerFoot/Year metrics
    Given there are at least 2 active boat listings
    When I request a comparison of those 2 listings
    Then the response should include the listing DTOs and a non-empty Metrics map
    And the Price metric should have BestListingId set to the cheapest listing

  # ===========================================
  # IBoatListingLifecycleManager — manual entry
  # POST /api/listings (admin) — formerly served by
  # BoatListingsManager.Lifecycle.cs's CreateListingAsync. Now served by
  # IBoatListingLifecycleManager (audit-trail + semantic re-index preserved).
  # ===========================================

  # @ignore: no HTTP route exposes IBoatListingLifecycleManager.CreateListingAsync
  # (there is no POST /api/listings — listings enter through the scraper
  # stream consumer). Covered by the unit tests on the lifecycle manager;
  # re-enable when the manual-entry endpoint ships.
  @p1 @ignore
  Scenario: Admin can create a manual boat listing and audit + reindex hooks still fire
    Given I am logged in as an admin
    When I submit a manual boat listing
    Then the listing should be persisted with FirstSeenDate set to UtcNow
    And an audit-trail entry should be recorded with action "CREATE_LISTING"

  # ===========================================
  # IBoatListingRecommendationsManager — personalized feed
  # POST /api/listings/recommendations — formerly served by
  # BoatListingsManager.Lifecycle.cs's GetRecommendationsAsync. Now served by
  # IBoatListingRecommendationsManager (RecommendationEngine + UserPreferences
  # path preserved).
  # ===========================================

  @p1
  Scenario: Recommendations still score against the user's preferences
    # POST /api/listings/recommendations is Pro+ gated ([Authorize(Roles = "Pro,Admin")]).
    Given I am logged in as a Pro user
    When I request recommendations with my saved preferences
    Then the recommendations response should be a list (possibly empty) of listing DTOs

  # ===========================================
  # IBoatListingDealAnalysisManager — top deals + batch + single
  # GET /api/listings/top-deals — formerly served by
  # BoatListingsManager.Lifecycle.cs's GetTopDealsAsync. Now served by
  # IBoatListingDealAnalysisManager. AllowAnonymous read.
  # ===========================================

  @smoke @p1
  Scenario: Top-deals leaderboard still surfaces persisted deal scores after the split
    Given there is at least one active listing with a non-null DealScore
    When I open the top-deals leaderboard
    Then the leaderboard should return at least one entry ranked by DealScore

  # ===========================================
  # IBoatListingFavoritesManager — listing favorites
  # POST /api/listings/{id}/favorite — formerly served by
  # BoatListingsManager.Favorites.cs's AddToFavoritesAsync. Now served by
  # IBoatListingFavoritesManager (auto-watch + subscription-limit + cascade
  # delete behavior preserved).
  # ===========================================

  @p1
  Scenario: Favoriting a listing still creates the auto-watch BoatWatch subscription
    Given I am logged in as a registered user with AutoWatchFavorites enabled
    And there is at least one active boat listing
    When I add that listing to my favorites
    Then a BoatWatch subscription should exist for that favorite
    And a baseline PriceHistory row should exist for that listing

  # ===========================================
  # IBoatListingFavoriteAlertsManager — alert lifecycle on favorites
  # GET /api/favorites/listings/with-alerts — formerly served by
  # BoatListingsManager.Favorites.cs's GetFavoritesWithAlertsAsync. Now served
  # by IBoatListingFavoriteAlertsManager.
  # ===========================================

  @p1
  Scenario: Favorites-with-alerts feed still annotates per-row alert status + price delta
    Given I am logged in as a registered user
    And I have at least one favorited listing with an active BoatWatch subscription
    When I open the favorites-with-alerts feed
    Then the feed should include HasAlert=true for that favorite
    And the feed should include PriceWhenFavorited and PriceChangeSinceFavorited

  # ===========================================
  # IBoatListingMarketManager — aggregate market intelligence
  # GET /api/listings/market-stats + POST /api/listings/market-analysis —
  # formerly served by BoatListingsManager.Market.cs. Now served by
  # IBoatListingMarketManager. The per-listing market-analysis (embedded in
  # listing-details) stays inside IBoatListingDetailsManager.
  # ===========================================

  @p1
  Scenario: Aggregate market stats endpoint still hydrates TotalListings + TopMakes
    When I request the market-stats summary
    Then the response should include TotalListings, AvgPrice, and TopMakes
