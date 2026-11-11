@e2e @analytics @god-class-split @p1 @t-0688
Feature: AnalyticsManager family split out of the /Analytics/ partial scheme
  As an integration of the analytics + market SPAs with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Managers/Concrete/AnalyticsManager.cs +
    Managers/Concrete/Analytics/AnalyticsManager.{Alerts,DistributionHelpers,
                                                  GrowthForecast,Insights,
                                                  MarketStats,TopPerformers,
                                                  UserKpis,Watchlist}.cs
  to keep serving its original URL after the T-0688 Wave C refactor split the
  one god-manager behind IAnalyticsManager (14 methods) into nine narrow
  interfaces:
    IMarketAlertsManager      (GetMarketAlerts + parallel-safe overload —
                              powers the alerts feed)
    ITopPerformersManager     (GetTopPerformers + parallel-safe overload —
                              powers the Top Performers ranking)
    IMarketInsightsManager    (GetMarketInsights + parallel-safe overload —
                              computed + semantic insights)
    IGrowthForecastManager    (GetGrowthForecast + parallel-safe overload —
                              linear-regression forecast)
    IMarketStatisticsManager  (GetMarketStatistics + parallel-safe overload —
                              market-wide aggregates)
    IDailyMetricsManager      (GetDailyMetrics — 90-day series)
    IWatchlistMoversManager   (GetWatchlistMovers — favorited-listing deltas)
    IUserKpisManager          (GetUserKpis — four-tile persistent header)
    ISegmentFilterResolver    (LoadSegmentFilter — saved-search → segment;
                              single-method dep used by AnalyticsController
                              + MarketController)
  Shared internals (NOT interfaces): AnalyticsDistributionHelpers (timeframe
  parsing, seasonal factor, six distribution-bucket helpers, top-makes /
  location aggregations, median) and AnalyticsSegmentFilter (BoatListing
  query predicate). Both are internal static — they have no public surface.
  So that AnalyticsController (now taking 9 narrow managers via ctor instead
  of the old 1 god) and MarketController (narrowed from IAnalyticsManager to
  the single-method ISegmentFilterResolver) keep producing the same JSON
  shape and the same cache keys on the same URLs.

  Background:
    Given I am logged in as a user

  # ===========================================
  # IMarketAlertsManager — GET /api/analytics/alerts
  # Formerly served by AnalyticsManager.Alerts.cs's GetMarketAlertsAsync on
  # the god IAnalyticsManager. Now served by the narrow
  # IMarketAlertsManager.GetMarketAlertsAsync. Wrapped in PagedResult.
  # [Authorize] at the controller; a 401 would mean the auth gate was lost
  # on the split, a 404 would mean the URL moved.
  # ===========================================

  @smoke @p1 @analytics @alerts
  Scenario: Market alerts endpoint still responds after the god-manager split
    When I GET "/api/analytics/alerts?limit=10"
    Then the response status should be 200

  # ===========================================
  # ITopPerformersManager — GET /api/analytics/top-performers
  # Formerly served by AnalyticsManager.TopPerformers.cs's
  # GetTopPerformersAsync on the god IAnalyticsManager. Now served by the
  # narrow ITopPerformersManager.GetTopPerformersAsync. Wrapped in
  # PagedResult.
  # ===========================================

  @p1 @analytics @top-performers
  Scenario: Top performers endpoint still responds after the god-manager split
    When I GET "/api/analytics/top-performers?limit=5&daysBack=30"
    Then the response status should be 200

  # ===========================================
  # IMarketInsightsManager — GET /api/analytics/insights
  # Formerly served by AnalyticsManager.Insights.cs's
  # GetMarketInsightsAsync on the god IAnalyticsManager. Now served by the
  # narrow IMarketInsightsManager.GetMarketInsightsAsync. Wrapped in
  # PagedResult. Composes price-trend + inventory-health + manufacturer +
  # Python-semantic insights — the split preserved every sub-helper.
  # ===========================================

  @p1 @analytics @insights
  Scenario: Market insights endpoint still responds after the god-manager split
    When I GET "/api/analytics/insights?limit=5"
    Then the response status should be 200

  # ===========================================
  # IGrowthForecastManager — GET /api/analytics/growth-forecast
  # Formerly served by AnalyticsManager.GrowthForecast.cs's
  # GetGrowthForecastAsync on the god IAnalyticsManager. Now served by the
  # narrow IGrowthForecastManager.GetGrowthForecastAsync. Linear regression
  # uses the shared AnalyticsDistributionHelpers.ParseTimeframeToMonths /
  # CalculateSeasonalFactor static helpers — a regression in those would
  # surface here as a 500 or as a default-shaped "insufficient data"
  # response on otherwise-valid input.
  # ===========================================

  @p1 @analytics @growth-forecast
  Scenario: Growth forecast endpoint still responds after the god-manager split
    When I GET "/api/analytics/growth-forecast?timeframe=12m"
    Then the response status should be 200

  # ===========================================
  # IMarketStatisticsManager — GET /api/analytics/statistics
  # Formerly served by AnalyticsManager.MarketStats.cs's
  # GetMarketStatisticsAsync on the god IAnalyticsManager. Now served by
  # the narrow IMarketStatisticsManager.GetMarketStatisticsAsync. Uses
  # AnalyticsDistributionHelpers for all five distribution buckets +
  # top-makes + median. Cache key "analytics:statistics" preserved
  # byte-for-byte so cached responses survive the swap.
  # ===========================================

  @smoke @p1 @analytics @statistics
  Scenario: Market statistics endpoint still responds after the god-manager split
    When I GET "/api/analytics/statistics"
    Then the response status should be 200

  # ===========================================
  # All five parallel-safe overloads — GET /api/analytics/summary
  # The summary endpoint fans out five independent DbContexts via
  # IDbContextFactory and calls the five parallel-safe overloads on the
  # five narrow managers (Alerts/TopPerformers/Insights/Statistics/Forecast)
  # in parallel. If any of the five overloads regressed (signature changed,
  # DbContext-arg path broken), this endpoint surfaces it as a 500 even
  # though each single-arg call would still succeed.
  # ===========================================

  @smoke @p1 @analytics @summary @parallel-overloads
  Scenario: Analytics summary fan-out still responds after the god-manager split
    When I GET "/api/analytics/summary"
    Then the response status should be 200

  # ===========================================
  # IDailyMetricsManager — GET /api/analytics/daily-metrics
  # Formerly co-resident with KPI logic on AnalyticsManager.UserKpis.cs
  # (yes — the partial split mixed concerns). Now served by the narrow
  # IDailyMetricsManager.GetDailyMetricsAsync. Reads pre-aggregated
  # DailyMetrics table when unsegmented, computes on-the-fly when
  # segmented — both paths preserved in the split.
  # ===========================================

  @p1 @analytics @daily-metrics
  Scenario: Daily metrics endpoint still responds after the god-manager split
    When I GET "/api/analytics/daily-metrics?days=30"
    Then the response status should be 200

  # ===========================================
  # IWatchlistMoversManager — GET /api/analytics/watchlist-movers
  # Formerly served by AnalyticsManager.Watchlist.cs's
  # GetWatchlistMoversAsync on the god IAnalyticsManager. Now served by
  # the narrow IWatchlistMoversManager.GetWatchlistMoversAsync. Composes
  # listing-level + model-level favorites (T-0450 fix preserved).
  # Authenticated user with no favorites returns 200 with an empty
  # PagedResult — a 401 would mean the auth gate broke, a 500 would mean
  # the favorite-composition logic regressed.
  # ===========================================

  @p1 @analytics @watchlist
  Scenario: Watchlist movers endpoint still responds after the god-manager split
    When I GET "/api/analytics/watchlist-movers?days=30"
    Then the response status should be 200

  # ===========================================
  # IUserKpisManager — GET /api/analytics/user-kpis
  # Formerly served by AnalyticsManager.UserKpis.cs's GetUserKpisAsync on
  # the god IAnalyticsManager. Now served by the narrow
  # IUserKpisManager.GetUserKpisAsync. Single round trip returning all
  # four tiles (Watchlist / BestDeal / Alerts / MarketDirection). Each
  # tile has its own degradation path (fallback to "All market" segment,
  # fallback to lowest-$/ft listing when no DealScore); none of those
  # fallbacks should have shifted during the split.
  # ===========================================

  @smoke @p1 @analytics @user-kpis
  Scenario: User KPIs endpoint still responds after the god-manager split
    When I GET "/api/analytics/user-kpis"
    Then the response status should be 200

  # ===========================================
  # ISegmentFilterResolver — segment-scoped read paths
  # Resolving an optional savedSearchId query param into a SegmentFilter
  # lives on its own single-method interface. AnalyticsController takes
  # ISegmentFilterResolver for the analytics tabs; MarketController takes
  # the same interface (narrowed from the 14-method god) for the market-
  # context narrative segment scoping. Passing savedSearchId=0 exercises
  # the "no segment" guard path; the controller treats it as null and
  # returns the unscoped data — a 500 would mean the resolver call path
  # regressed.
  # ===========================================

  @p1 @analytics @segment-resolver
  Scenario: Segment-scoped insights endpoint still responds after the resolver split
    When I GET "/api/analytics/insights?limit=5&savedSearchId=0"
    Then the response status should be 200

  @p1 @analytics @segment-resolver
  Scenario: Segment-scoped top-performers endpoint still responds after the resolver split
    When I GET "/api/analytics/top-performers?limit=5&daysBack=30&savedSearchId=0"
    Then the response status should be 200
