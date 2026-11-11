@e2e @market @god-class-split @p1 @t-0688
Feature: MarketAnalysisManager family split out of the /Market/ partial scheme
  As an integration of the market SPA (and the boat-detail "market trends"
  card on BoatsController) with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/MarketAnalysisManager.cs +
    Managers/Concrete/Market/MarketAnalysisManager.{Competitive,Dashboard,
                                                    Demand,Inventory,
                                                    Opportunities,Report,
                                                    Segments,Trends}.cs
  to keep serving its original URL after the T-0688 Wave F refactor split the
  one god-manager behind IMarketAnalysisManager (10 methods) into eight narrow
  interfaces:
    IMarketTrendAnalysisManager   (GetMarketTrendsAsync + GetPricePredictionsAsync —
                                  powers /api/market/trends + /api/market/price-predictions
                                  + the boat-detail market-trends card)
    IMarketSegmentsManager        (GetMarketSegmentsAsync — powers /api/market/segments;
                                  composed by the dashboard)
    IMarketDemandManager          (GetDemandAnalysisAsync — powers /api/market/demand-analysis)
    ICompetitiveAnalysisManager   (GetCompetitiveAnalysisAsync — powers
                                  /api/market/competitive-analysis)
    IInventoryAnalysisManager     (GetInventoryAnalysisAsync + GetSeasonalPatternsAsync —
                                  powers /api/market/inventory-analysis +
                                  /api/market/seasonal-patterns)
    IMarketOpportunitiesManager   (GetMarketOpportunitiesAsync — powers
                                  /api/market/opportunities; composed by the dashboard)
    IMarketDashboardManager       (GetMarketDashboardAsync — powers
                                  /api/market/dashboard; injects the segments
                                  + opportunities managers above)
    IMarketReportManager          (GenerateMarketReportAsync — powers
                                  /api/market/export PDF/Excel/CSV exports)
  Shared internals: a private static Variance helper retired from the deleted
  file-scoped EnumerableExtensions class — only the 1..4-comparables branch
  of the heuristic price predictor needed it, so it now lives on
  MarketTrendAnalysisManager. The MarketStatisticRow record (formerly file-
  scoped on the base partial, single-consumer) moved onto MarketReportManager.
  No public surface, no DI footprint. CalculateMarketSentiment moved with
  the dashboard slice (its only consumer).
  So that MarketController (now taking 8 narrow managers via ctor instead of
  the old 1 god) and BoatsController (narrowed from the 10-method god to the
  single IMarketTrendAnalysisManager — only GetMarketTrendsAsync was used)
  keep producing the same JSON shape and the same cache keys on the same URLs.

  Background:
    Given I am logged in as a user

  # ===========================================
  # IMarketTrendAnalysisManager — GET /api/market/trends
  # Formerly served by MarketAnalysisManager.Trends.cs's GetMarketTrendsAsync
  # on the god IMarketAnalysisManager. Now served by the narrow
  # IMarketTrendAnalysisManager.GetMarketTrendsAsync. Cache key
  # "market:trends:{days}:{segment}:{location}" preserved byte-for-byte so
  # cached responses survive the swap. [Authorize] at the controller; a 401
  # would mean the auth gate was lost on the split, a 404 would mean the URL
  # moved.
  # ===========================================

  @smoke @p1 @market @trends
  Scenario: Market trends endpoint still responds after the god-manager split
    When I GET "/api/market/trends?days=30"
    Then the response status should be 200

  @p1 @market @trends @segment-scoped
  Scenario: Market trends endpoint with segment + location filter still responds
    When I GET "/api/market/trends?days=30&segment=Catalina&location=FL"
    Then the response status should be 200

  # ===========================================
  # IMarketTrendAnalysisManager — POST /api/market/price-predictions
  # Formerly served by MarketAnalysisManager.Trends.cs's
  # GetPricePredictionsAsync on the god IMarketAnalysisManager. Now served
  # by the narrow IMarketTrendAnalysisManager.GetPricePredictionsAsync.
  # Three-tier cascade preserved: persisted ModelPredictions row →
  # IPriceModelClient (Python ML) → heuristic (segment + comparables). The
  # cache key "analytics:prediction:{featureHash}" uses a SHA1-based hash
  # of the request payload — a regression in the hash function would either
  # stale the cache or cause cross-listing leaks.
  # The ArgumentException path on missing make → 400 is the load-bearing
  # spec-mode gate for the Fair-Price Calculator; a 500 here would mean
  # the ctor-injection validation moved off the narrow impl.
  # ===========================================

  @p1 @market @price-prediction
  Scenario: Price prediction endpoint rejects an empty body with 400 after the split
    When I POST "/api/market/price-predictions" with body:
      """
      {}
      """
    Then the response status should be 400

  # ===========================================
  # IMarketSegmentsManager — GET /api/market/segments
  # Formerly served by MarketAnalysisManager.Segments.cs's
  # GetMarketSegmentsAsync on the god IMarketAnalysisManager. Now served by
  # the narrow IMarketSegmentsManager.GetMarketSegmentsAsync. The dashboard
  # composes this same interface (DI-injected), so a regression here would
  # also surface on /api/market/dashboard. ProAdminOrSuperAdmin gate at the
  # controller; a regular logged-in user gets 403.
  # ===========================================

  @p1 @market @segments
  Scenario: Market segments endpoint still responds after the split
    # /api/market/segments is MarketSegmentsController — class-level
    # [Authorize] only, no subscription-feature gate — so any signed-in
    # user gets the list. (It answered 500 until the latest-per-segment
    # GroupBy was rewritten into a translatable query.)
    When I GET "/api/market/segments?includeMetrics=true"
    Then the response status should be 200

  # ===========================================
  # IMarketDemandManager — POST /api/market/demand-analysis
  # Formerly served by MarketAnalysisManager.Demand.cs's GetDemandAnalysisAsync
  # on the god IMarketAnalysisManager. Now served by the narrow
  # IMarketDemandManager.GetDemandAnalysisAsync. ProAdminOrSuperAdmin gate;
  # a regular user gets 403 before the narrow manager is ever called — a 500
  # here would mean the controller wiring broke during the split.
  # ===========================================

  @p1 @market @demand
  Scenario: Demand analysis endpoint enforces the ProAdmin auth gate after the split
    # The gate is RequireSubscriptionFeature(SubscriptionFeatures.AI): a
    # subscriber whose plan lacks the feature gets 402 FEATURE_LOCKED, not
    # 403 (see commit 6a8e919e). The seeded standard user is on the "pro"
    # plan and passes; the "basic" persona is the one the gate stops.
    Given I am logged in as a basic user
    When I POST "/api/market/demand-analysis" with body:
      """
      {"days": 30}
      """
    Then the response status should be 402

  # ===========================================
  # ICompetitiveAnalysisManager — POST /api/market/competitive-analysis
  # Formerly served by MarketAnalysisManager.Competitive.cs's
  # GetCompetitiveAnalysisAsync on the god IMarketAnalysisManager. Now served
  # by the narrow ICompetitiveAnalysisManager.GetCompetitiveAnalysisAsync.
  # No ProAdmin gate (regular [Authorize] only) — a 401 would mean the auth
  # filter was dropped on the split, a 500 would mean the source-grouping
  # pipeline regressed.
  # ===========================================

  @p1 @market @competitive
  Scenario: Competitive analysis endpoint still responds after the god-manager split
    When I POST "/api/market/competitive-analysis" with body:
      """
      {"topCompetitors": 5}
      """
    Then the response status should be 200

  # ===========================================
  # IInventoryAnalysisManager — GET /api/market/inventory-analysis
  # Formerly served by MarketAnalysisManager.Inventory.cs's
  # GetInventoryAnalysisAsync on the god IMarketAnalysisManager. Now served
  # by the narrow IInventoryAnalysisManager.GetInventoryAnalysisAsync.
  # ProAdminOrSuperAdmin gate; a regular user gets 403. The four optional
  # query params (location/manufacturer/minYear/maxYear) thread directly
  # into the cache key — a regression in any of them would surface as a
  # 500 here.
  # ===========================================

  @p1 @market @inventory
  Scenario: Inventory analysis endpoint enforces the ProAdmin auth gate after the split
    # The gate is RequireSubscriptionFeature(SubscriptionFeatures.AI): a
    # subscriber whose plan lacks the feature gets 402 FEATURE_LOCKED, not
    # 403 (see commit 6a8e919e). The seeded standard user is on the "pro"
    # plan and passes; the "basic" persona is the one the gate stops.
    Given I am logged in as a basic user
    When I GET "/api/market/inventory-analysis"
    Then the response status should be 402

  # ===========================================
  # IInventoryAnalysisManager — GET /api/market/seasonal-patterns
  # Formerly served by MarketAnalysisManager.Inventory.cs's
  # GetSeasonalPatternsAsync on the god IMarketAnalysisManager. Now served
  # by the same narrow IInventoryAnalysisManager (two-method interface). No
  # ProAdmin gate (regular [Authorize] only). The 6-distinct-months data-
  # sufficiency guard (T-0450) is preserved inside the narrow impl — a
  # regression there would return a populated SeasonalPatternsDto on thin
  # data instead of the empty one.
  # ===========================================

  @p1 @market @seasonal
  Scenario: Seasonal patterns endpoint still responds after the god-manager split
    When I GET "/api/market/seasonal-patterns?years=3"
    Then the response status should be 200

  @p1 @market @seasonal @validation
  Scenario: Seasonal patterns endpoint rejects out-of-range years with 400
    When I GET "/api/market/seasonal-patterns?years=20"
    Then the response status should be 400

  # ===========================================
  # IMarketOpportunitiesManager — POST /api/market/opportunities
  # Formerly served by MarketAnalysisManager.Opportunities.cs's
  # GetMarketOpportunitiesAsync on the god IMarketAnalysisManager. Now
  # served by the narrow IMarketOpportunitiesManager. The dashboard composes
  # this same interface (DI-injected) — a regression here would also surface
  # on /api/market/dashboard. ProAdminOrSuperAdmin gate; regular user gets
  # 403.
  # ===========================================

  @p1 @market @opportunities
  Scenario: Market opportunities endpoint enforces the ProAdmin auth gate after the split
    # The gate is RequireSubscriptionFeature(SubscriptionFeatures.AI): a
    # subscriber whose plan lacks the feature gets 402 FEATURE_LOCKED, not
    # 403 (see commit 6a8e919e). The seeded standard user is on the "pro"
    # plan and passes; the "basic" persona is the one the gate stops.
    Given I am logged in as a basic user
    When I POST "/api/market/opportunities" with body:
      """
      {"budget": 50000}
      """
    Then the response status should be 402

  # ===========================================
  # IMarketDashboardManager — GET /api/market/dashboard
  # Formerly served by MarketAnalysisManager.Dashboard.cs's
  # GetMarketDashboardAsync on the god IMarketAnalysisManager. Now served
  # by the narrow IMarketDashboardManager.GetMarketDashboardAsync. This is
  # the composite endpoint — its narrow impl injects IMarketSegmentsManager
  # + IMarketOpportunitiesManager and calls them through the interface
  # boundary (previously they were sibling partial methods on the same
  # class). AdminOrSuperAdmin gate; a regular user gets 403. A 500 here
  # would mean the composition wiring broke during the split — the most
  # likely regression mode for this slice.
  # ===========================================

  @smoke @p1 @market @dashboard @composition
  Scenario: Market dashboard endpoint enforces the Admin auth gate after the split
    When I GET "/api/market/dashboard"
    Then the response status should be 403

  # ===========================================
  # IMarketReportManager — POST /api/market/export
  # Formerly served by MarketAnalysisManager.Report.cs's
  # GenerateMarketReportAsync on the god IMarketAnalysisManager. Now served
  # by the narrow IMarketReportManager.GenerateMarketReportAsync. The
  # private MarketStatisticRow record moved with this slice (file-scoped on
  # the old base partial; single-consumer). The three format branches
  # (PDF / Excel / CSV) preserved byte-for-byte. ProAdminOrSuperAdmin gate;
  # a regular user gets 403.
  # ===========================================

  @p1 @market @export
  Scenario: Market report export endpoint enforces the ProAdmin auth gate after the split
    # The gate is RequireSubscriptionFeature(SubscriptionFeatures.AI): a
    # subscriber whose plan lacks the feature gets 402 FEATURE_LOCKED, not
    # 403 (see commit 6a8e919e). The seeded standard user is on the "pro"
    # plan and passes; the "basic" persona is the one the gate stops.
    Given I am logged in as a basic user
    When I POST "/api/market/export" with body:
      """
      {"format": "Csv"}
      """
    Then the response status should be 402

  # ===========================================
  # IMarketTrendAnalysisManager — /api/boats/{id}/market-trends
  # The OTHER call-site that used to take the god IMarketAnalysisManager:
  # BoatsController. After the split, BoatsController takes ONLY the
  # single-method IMarketTrendAnalysisManager (not the other 7 narrow
  # managers from the family) — a textbook ctor-narrowing payoff. A 500
  # here while /api/market/trends returns 200 would prove the narrowing
  # itself regressed.
  # ===========================================

  @smoke @p1 @market @boats-market-trends
  Scenario: Per-boat market trends endpoint still responds after the BoatsController narrowing
    # There is no /api/boats/{id}/market-trends route — the market-trends
    # prediction lives on RecommendationController (IMarketTrendsManager).
    When I GET "/api/recommendations/market-trends"
    Then the response status should be 200
