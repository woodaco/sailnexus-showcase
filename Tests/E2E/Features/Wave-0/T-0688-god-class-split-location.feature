@e2e @location @god-class-split @p1 @t-0688
Feature: LocationIntelligence service family split out of the /Sub/ partial scheme
  As an integration of the Location Intelligence UI with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Location/LocationIntelligenceService.cs +
    Services/Location/Sub/LocationIntelligenceService.{Scoring,Travel,TravelAnalysis,
      TripOptimization,Hotspots,Seasonal,Preferences,Helpers}.cs
  to keep serving its original URL after the T-0688 refactor split the
  one god-service behind ILocationIntelligenceService into six narrow
  interfaces:
    ILocationScoringService           (CalculateLocationScoreAsync,
                                        CalculateLocationScoresAsync)
    ITravelAnalysisService            (GetTravelAnalysisAsync)
    ITripOptimizationService          (OptimizeTrip)
    IMarketHotspotsService            (GetMarketHotspotsAsync)
    ISeasonalInsightsService          (GetSeasonalInsightsAsync)
    IUserLocationPreferencesService   (Get/UpdateUserLocationPreferencesAsync)
  All cross-service travel-cost arithmetic (BuildTravelCostEstimate,
  CalculateTieredFlightCost, GetSeasonalMultiplier, GetSeasonalNote,
  GetNearestMajorAirport, BuildLocationString) moved to the
  internal-static LocationTravelCostCalculator helper.
  So that LocationIntelligenceController keeps hitting the same URL
  surface — every route is class-level [Authorize] and the controller
  itself was not touched (it still depends on ILocationIntelligenceManager
  which now fans out to the six narrow services internally).

  Background:
    Given I am logged in

  # ===========================================
  # IMarketHotspotsService — market hotspots
  # GET /api/locationintelligence/market-hotspots — formerly served by
  # Services/Location/Sub/LocationIntelligenceService.Hotspots.cs's
  # GetMarketHotspotsAsync on the god ILocationIntelligenceService. Now
  # served by the narrow IMarketHotspotsService.GetMarketHotspotsAsync via
  # LocationIntelligenceManager. Class-level [Authorize]; a 401 would mean
  # the auth gate was lost, a 404 would mean the URL moved.
  # An empty list is a valid 200 — the e2e fixture is not required to seed
  # enough listings to form a hotspot.
  # ===========================================

  @smoke @p1 @location @hotspots
  Scenario: Market hotspots endpoint still responds after the god-service split
    When I GET "/api/locationintelligence/market-hotspots"
    Then the response status should be 200

  # ===========================================
  # ISeasonalInsightsService — seasonal insights
  # GET /api/locationintelligence/seasonal-insights — formerly served by
  # Services/Location/Sub/LocationIntelligenceService.Seasonal.cs's
  # GetSeasonalInsightsAsync. Now served by
  # ISeasonalInsightsService.GetSeasonalInsightsAsync. State query param
  # selects a regional seasonal-pattern dictionary so the historical-merge
  # path either returns regional defaults (when no listings match) or the
  # merged overlay (when sufficient samples exist). Either way the
  # endpoint returns 200 with a populated DTO.
  # ===========================================

  @p1 @location @seasonal
  Scenario: Seasonal insights endpoint still responds after the god-service split
    When I GET "/api/locationintelligence/seasonal-insights?state=FL"
    Then the response status should be 200

  # ===========================================
  # IUserLocationPreferencesService — user preferences (read)
  # GET /api/locationintelligence/user-preferences — formerly served by
  # Services/Location/Sub/LocationIntelligenceService.Preferences.cs's
  # GetUserLocationPreferencesAsync. Now served by the narrow
  # IUserLocationPreferencesService.GetUserLocationPreferencesAsync. The
  # service returns a default DTO when no row exists for the user, so a
  # 200 is the expected response regardless of whether the e2e fixture
  # has seeded a preference row for this user.
  # ===========================================

  @p1 @location @preferences
  Scenario: User location preferences read endpoint still responds after the god-service split
    When I GET "/api/locationintelligence/user-preferences"
    Then the response status should be 200

  # ===========================================
  # ILocationScoringService — batch scoring + ITravelAnalysisService +
  # ITripOptimizationService transitively
  # POST /api/locationintelligence/location-scores — formerly served by
  # Services/Location/Sub/LocationIntelligenceService.Scoring.cs's
  # CalculateLocationScoresAsync. Now served by the narrow
  # ILocationScoringService.CalculateLocationScoresAsync, which internally
  # consumes LocationTravelCostCalculator.BuildTravelAnalysis (the shared
  # arithmetic that replaces the old cross-partial
  # CalculateTravelAnalysisAsync helper). An empty boat-ID list returns
  # 200 with an empty dictionary — a 404 would mean the URL moved, a 401
  # would mean the auth gate was lost.
  # ===========================================

  @p1 @location @scoring
  Scenario: Location-scores batch endpoint still responds after the god-service split
    When I POST "/api/locationintelligence/location-scores" with body:
      """
      { "boatIds": [1] }
      """
    Then the response status should be 200
