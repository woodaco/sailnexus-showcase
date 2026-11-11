@e2e @recommendations @god-class-split @p1 @t-0688
Feature: RecommendationManager family split out of the /Recommendations/ partial scheme
  As an integration of the recommendations SPA / SignalR hub with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/RecommendationManager.cs +
    Managers/Concrete/Recommendations/RecommendationManager.{Ai,Behavior,
      DealAndInvestment,MarketTiming,Pipeline,Pricing,Scoring,Seasonal,Similarity}.cs
  to keep serving its original URL and SignalR contract after the T-0688
  refactor split the one god-manager behind IRecommendationManager into six
  narrow interfaces:
    IPersonalizedRecommendationManager  (GetPersonalizedRecommendationsAsync)
    IBoatSimilarityManager              (FindSimilarBoatsAsync, GetTrendingBoatsAsync)
    IDealQualityAnalyzer                (AnalyzeDealQualityAsync)
    IInvestmentAnalyzer                 (AnalyzeInvestmentPotentialAsync)
    IMarketTrendsManager                (PredictMarketTrendsAsync,
                                         GetSeasonalInsightsAsync)
    IUserPreferencesManager             (TrackUserInteractionAsync,
                                         GetUserPreferencesAsync,
                                         UpdateUserPreferencesAsync)
  + internal scoped helper services (RecommendationPricingHelpers,
    RecommendationMarketTimingHelpers, RecommendationBehaviorHelpers,
    RecommendationSeasonalHelpers, RecommendationScoringHelpers,
    RecommendationDealHelpers, RecommendationAiHelpers) and the pure-static
    RecommendationSimilarityHelpers — the tightly-coupled scoring graph kept
    its byte-for-byte behavior, just split across composable services.
  So that RecommendationController + RecommendationHub + the three Hangfire
  jobs (PerUserRecommendationRefreshJob, RecommendationBroadcastJob,
  DealQualityMonitorJob) keep hitting the same DB shape, the same LLM
  prompts, and the same SignalR broadcast payloads behind their narrow
  manager dependencies.

  Background:
    Given I am logged in as a PRO subscriber

  # ===========================================
  # IPersonalizedRecommendationManager — personalized grid
  # GET /api/recommendations/personalized — formerly served by
  # Managers/Concrete/Recommendations/RecommendationManager.Pipeline.cs's
  # GetPersonalizedRecommendationsAsync on the god IRecommendationManager.
  # Now served by the narrow
  # IPersonalizedRecommendationManager.GetPersonalizedRecommendationsAsync.
  # PRO+ subscription gated; a 401 here would mean the auth gate was lost
  # on the split, a 404 would mean the URL moved.
  # ===========================================

  # @ignore: GET /api/recommendations/personalized needs the Python semantic
  # @ignore: service, which the E2E stack does not run (the manager throws
  # @ignore: "AI service is not available"). Re-enable with a semantic stub.
  @smoke @p1 @ignore
  Scenario: Personalized recommendation grid still hydrates after the manager split
    When I navigate to the recommendations dashboard
    Then the personalized recommendation grid should be populated

  # ===========================================
  # IBoatSimilarityManager — similar boats
  # GET /api/recommendations/similar/{boatId} — formerly served by
  # Managers/Concrete/Recommendations/RecommendationManager.Similarity.cs's
  # FindSimilarBoatsAsync on the god interface. Now served by the narrow
  # IBoatSimilarityManager.FindSimilarBoatsAsync.
  # ===========================================

  @p1
  Scenario: Similar-boats panel still renders after the split
    # The boat-detail SimilarBoats card is fed by /api/listings/{id}/similar
    # (ListingsController), not by this manager; the split is probed at
    # the manager's own route.
    When I GET "/api/recommendations/similar/1"
    Then the response status should be 200
    And the response body should be a non-empty JSON array

  # ===========================================
  # IBoatSimilarityManager — trending feed
  # GET /api/recommendations/trending — formerly served by
  # RecommendationManager.cs's GetTrendingBoatsAsync (which composed
  # CalculateTrendingScore from the Seasonal partial). Now served by the
  # narrow IBoatSimilarityManager.GetTrendingBoatsAsync.
  # ===========================================

  @p1
  Scenario: Trending boats list still loads after the split
    # There is no trending page in the SPA; the manager is probed directly.
    # An empty list is valid for the seeded data — the shape is the contract.
    When I GET "/api/recommendations/trending"
    Then the response status should be 200
    And the response body should be a JSON array (possibly empty)

  # ===========================================
  # IDealQualityAnalyzer — deal-quality narrative
  # GET /api/recommendations/deal-quality/{boatId} — formerly served by
  # RecommendationManager.cs's AnalyzeDealQualityAsync (composing
  # CalculatePriceScoreAsync from Pricing.cs, CalculateMarketScoreAsync /
  # CalculateLocationScore / CalculateTimingScoreAsync from MarketTiming.cs,
  # ISwotBuilder, and GenerateActionItems / GenerateDealSummary /
  # GenerateDealRecommendation from DealAndInvestment.cs). Now served by
  # the narrow IDealQualityAnalyzer.AnalyzeDealQualityAsync; the SWOT
  # and per-axis sub-scores are still produced byte-for-byte.
  # ===========================================

  @p1
  Scenario: Deal-quality narrative still renders for a target listing after the split
    When I GET "/api/recommendations/deal-quality/1"
    Then the response status should be 200
    And the response body should include the fields "overallScore", "priceScore", "conditionScore", "marketScore", "locationScore" and "timingScore"

  # ===========================================
  # IInvestmentAnalyzer — investment analysis
  # GET/POST /api/recommendations/investment-analysis/{boatId} — formerly
  # served by DealAndInvestment.cs's depreciation / projected appreciation /
  # ROI / liquidity / grade / pros / cons / exits ladder. Now served by the
  # narrow IInvestmentAnalyzer.AnalyzeInvestmentPotentialAsync.
  # ===========================================

  @p1
  Scenario: Investment analysis still computes after the split
    When I POST to "/api/recommendations/investment-analysis/1" with body
      """
      {}
      """
    Then the response status should be 200
    And the response body should include the fields "investmentGrade" and "roiProjection"

  # ===========================================
  # IMarketTrendsManager — market-trend prediction
  # GET /api/recommendations/market-trends — formerly served by
  # RecommendationManager.cs's PredictMarketTrendsAsync (which composed the
  # LLM prompt and parsed the response via ParseMarketPrediction on
  # Seasonal.cs). Now served by the narrow
  # IMarketTrendsManager.PredictMarketTrendsAsync.
  # ===========================================

  @p1
  Scenario: Market-trend prediction endpoint still responds after the split
    When I GET "/api/recommendations/market-trends"
    Then the response status should be 200
    And the response body should include the fields "pricePredictions", "seasonalPatterns", "confidenceLevel" and "recommendation"

  # ===========================================
  # IMarketTrendsManager — seasonal insights
  # GET /api/recommendations/seasonal-insights — formerly served by
  # RecommendationManager.cs's GetSeasonalInsightsAsync (composing every
  # helper on Seasonal.cs: GenerateSeasonalTrends, GenerateBuyingOpportunities,
  # GenerateAvoidanceAdvice, CalculateSeasonalDiscount,
  # GetRegionalSeasonalityAsync). Now served by the narrow
  # IMarketTrendsManager.GetSeasonalInsightsAsync.
  # ===========================================

  @p1
  Scenario: Seasonal insights endpoint still responds after the split
    When I GET "/api/recommendations/seasonal-insights"
    Then the response status should be 200
    And the response body should include the fields "seasonalTrends" and "buyingOpportunities"

  # ===========================================
  # IUserPreferencesManager — track-interaction write path
  # POST /api/recommendations/interaction — formerly served by
  # RecommendationManager.cs's TrackUserInteractionAsync (which fires the
  # per-favorite preference-learning helper from DealAndInvestment.cs as a
  # follow-up). Now served by the narrow
  # IUserPreferencesManager.TrackUserInteractionAsync; the follow-up
  # learning path is preserved via the shared RecommendationDealHelpers.
  # ===========================================

  @p1
  Scenario: User-interaction tracking still persists and notifies after the split
    When I record an interaction on a boat listing
    Then the interaction should persist and a SignalR notification should fire

  # ===========================================
  # SignalR RecommendationHub composes 4 of the 6 narrow managers
  # (Personalized + Similarity + DealQuality + UserPreferences). Verified by
  # subscribing to the hub, requesting personalized recommendations, and
  # asserting the PersonalizedRecommendations message arrives — which means
  # IPersonalizedRecommendationManager was resolved by name from the new DI
  # registration on the hub side.
  # ===========================================

  # @ignore: RecommendationHub exposes no client-invokable refresh method (only
  # @ignore: Ping/Join/Leave); PersonalizedRecommendations is pushed by the
  # @ignore: PerUserRecommendationRefreshJob, which needs the Python semantic
  # @ignore: service the E2E stack does not run.
  @smoke @p1 @ignore
  Scenario: RecommendationHub still streams personalized recommendations after the split
    When I subscribe to the RecommendationHub
    And I request recommendations refresh over SignalR
    Then I should receive a PersonalizedRecommendations message
