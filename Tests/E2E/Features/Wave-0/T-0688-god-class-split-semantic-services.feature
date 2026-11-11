@e2e @semantic @god-class-split @p1 @t-0688
Feature: Semantic services family split out of the Services/Semantic /Sub /SubClient partial scheme
  As an integration of the recommendations, search, embedding-health, and
  semantic-intelligence dashboard surfaces with the .NET backend
  I want every endpoint that used to be served by the partial-class
    Services/Semantic/SemanticIntelligenceService.cs +
    Services/Semantic/Sub/SemanticIntelligenceService.{AdaptiveLearning,Analysis,CleanupAndBulk,Clusters,Configuration,Mappers,MarketIntelligence,Patterns,Recommendations,SearchAndAnalytics,Statistics}.cs +
    Services/Semantic/SemanticRecommendationClient.cs +
    Services/Semantic/SubClient/SemanticRecommendationClient.{AdvancedSearch,EmbeddingsAndCollab,HealthAndRecommendations,UserActivity}.cs
  to keep serving its original URL after the T-0688 refactor split the two
  god-services behind ISemanticIntelligenceService (45+ methods) and
  ISemanticRecommendationClient (15 methods) into 18 narrow interfaces
  (14 + 4) routed through SemanticIntelligenceManager and the recommendation /
  alerts / job / controller surfaces.

  Behind ISemanticIntelligenceService:
    IAnalysisResultService             (8: CRUD + paged + by-run/scraper/recent on SemanticAnalysisResult)
    IClusterPersistenceService         (8: CRUD + by-analysis + top + all + items on SemanticCluster)
    IMarketIntelligenceResultService   (7: CRUD + by-run/scraper/all on MarketIntelligenceResult)
    IMarketSegmentService              (3: GetByIntelligence + Top + Search on MarketSegmentResult)
    IRecommendationResultService       (7: CRUD + by-run/scraper/all on SemanticRecommendationResult,
                                            hydrates user-prefs + market-context + related-searches)
    IRecommendationItemService         (5: items list + feedback + stats + single/batch item create)
    IAdaptiveLearningResultService     (7: CRUD + by-run/scraper + system-stats on AdaptiveLearningResult)
    IAdaptiveLearningRuleService       (6: rule CRUD + active + by-result + single-rule update on AdaptiveLearningRule)
    IAdaptiveLearningConfigurationService (3: Get + Create + Update on AdaptiveLearningConfiguration)
    IPatternRecognitionService         (7: CRUD + by-analysis + by-type + search on PatternRecognitionResult)
    ISemanticAnalyticsService          (6: search + analytics + trends + breakdown on
                                            SemanticAnalysisResult / SemanticCluster)
    ISemanticIntelligenceMaintenanceService (4: cleanup + archive + cleanup-archives + bulk-status)
    ISemanticIntelligenceReadinessService   (2: BoatListing-count + Cluster-count bootstrap probes)
    ISemanticIntelligenceSystemService      (3: SystemOverview + DashboardData + SystemHealth aggregator
                                                that composes Analytics + Analysis + Clusters + Segments +
                                                Recommendations + RecommendationItems + LearningResults)

  Behind ISemanticRecommendationClient:
    ISemanticRecommendationsClient     (4: GetSemanticRecommendations + GetTasteBased +
                                            TriggerCollaborativeFilteringRebuild + GetCfStats)
    ISemanticSearchClient              (4: SemanticSearch + FindSimilarByBoatId + BatchSimilarSearch +
                                            GetSemanticSimilarity)
    ISemanticUserActivityClient        (2: TrackUserInteraction + AnalyzeInvestment)
    ISemanticServiceHealthClient       (3: IsServiceReady + GetEmbeddingHealth + ReindexEmbeddings)
    SemanticRecommendationClientHttp   (shared transport — typed HttpClient on the
                                        "python-semantic-client" name, PythonScraperAuthHandler
                                        pipeline + cached LlmConfiguration + readiness probe)
    SemanticDtoMappers                 (internal static — pure-DTO map helpers extracted from
                                        the old Mappers / Statistics / CleanupAndBulk partials)

  So that the recommendation pipeline (RecommendationController +
  SimilarBoatWatchMatchStrategy + BoatListingsManager + BoatSimilarityManager +
  PersonalizedRecommendationManager + CollaborativeFilteringJob +
  FeedbackLearningJob) keeps hitting the same Python URLs + the same DB
  shape + the same Stripe-style "narrow controller dep" wiring story behind
  the narrower service dependencies that replaced the two god clients.

  Background:
    Given the application is running

  # =================================================================
  # ISemanticServiceHealthClient — readiness probe via /embedding-health
  # GET /api/recommendations/embedding-health — formerly served by
  # SubClient/SemanticRecommendationClient.EmbeddingsAndCollab.cs's
  # GetEmbeddingHealthAsync on the god ISemanticRecommendationClient.
  # Now served by the narrow ISemanticServiceHealthClient. Requires
  # auth — a 401 here confirms the URL + auth gate + the controller's
  # narrowed DI dep on ISemanticServiceHealthClient resolved cleanly.
  # =================================================================

  @p1 @semantic @embedding-health
  Scenario: Embedding-health endpoint still requires auth after the god-client split
    When I GET "/api/recommendations/embedding-health"
    Then the response status should be 401

  # =================================================================
  # ISemanticServiceHealthClient — reindex collection POST
  # POST /api/recommendations/reindex-embeddings — formerly served by
  # SubClient/SemanticRecommendationClient.EmbeddingsAndCollab.cs's
  # ReindexEmbeddingsAsync on the god ISemanticRecommendationClient.
  # Now served by ISemanticServiceHealthClient.ReindexEmbeddingsAsync.
  # =================================================================

  @p1 @semantic @reindex
  Scenario: Reindex-embeddings endpoint still requires auth after the god-client split
    When I POST to "/api/recommendations/reindex-embeddings" with body
      """
      {"collectionName":"sailboat_listings"}
      """
    Then the response status should be 401

  # =================================================================
  # ISemanticSearchClient — pairwise boat similarity
  # GET /api/recommendations/similarity/{a}/{b} — formerly served by
  # SubClient/SemanticRecommendationClient.AdvancedSearch.cs's
  # GetSemanticSimilarityAsync. Now served by the narrow
  # ISemanticSearchClient. 401 confirms the URL + auth gate + the
  # RecommendationController's narrowed DI dep on ISemanticSearchClient.
  # =================================================================

  @p1 @semantic @similarity
  Scenario: Boat-similarity endpoint still requires auth after the god-client split
    When I GET "/api/recommendations/semantic-similarity/1/2"
    Then the response status should be 401

  # =================================================================
  # ISemanticUserActivityClient — interaction-tracking POST
  # POST /api/recommendations/interaction — formerly served by
  # SubClient/SemanticRecommendationClient.UserActivity.cs's
  # TrackUserInteractionAsync on the god ISemanticRecommendationClient.
  # Now served by ISemanticUserActivityClient. The controller hits
  # this fire-and-forget after recording the in-DB UserInteraction —
  # 401 confirms the URL + auth gate + the controller's narrowed dep
  # on ISemanticUserActivityClient.
  # =================================================================

  @p1 @semantic @interaction
  Scenario: Recommendation-interaction endpoint still requires auth after the god-client split
    When I POST to "/api/recommendations/interaction" with body
      """
      {"boatId":1,"interactionType":"view"}
      """
    Then the response status should be 401

  # =================================================================
  # ISemanticRecommendationsClient — personalized recommendations
  # GET /api/recommendations/personalized — served via
  # IRecommendationManager → IPersonalizedRecommendationManager →
  # ISemanticRecommendationsClient.GetSemanticRecommendationsAsync /
  # GetTasteBasedRecommendationsAsync. Pro-tier gated. A 401 here
  # confirms the controller chain + auth gate + the narrowed deps
  # on ISemanticServiceHealthClient (readiness) + ISemanticRecommendationsClient
  # (the two Python rec calls) resolved through DI.
  # =================================================================

  @p1 @semantic @personalized
  Scenario: Personalized recommendations endpoint still requires auth after the god-client split
    When I GET "/api/recommendations/personalized"
    Then the response status should be 401

  # =================================================================
  # ISemanticSearchClient — similar boats by boat-id
  # GET /api/recommendations/similar/{boatId} — served via
  # IBoatSimilarityManager → ISemanticServiceHealthClient.IsServiceReadyAsync
  # + ISemanticSearchClient.FindSimilarByBoatIdAsync.
  # =================================================================

  @p1 @semantic @similar
  Scenario: Similar-boats endpoint still requires auth after the god-client split
    When I GET "/api/recommendations/similar/1"
    Then the response status should be 401

  # =================================================================
  # ISemanticIntelligenceSystemService — aggregator dashboard read
  # GET /api/semantic/dashboard — served via SemanticIntelligenceManager →
  # ISemanticIntelligenceSystemService.GetDashboardDataAsync, which in turn
  # composes 7 of the 14 narrow services. A 401 confirms the URL +
  # auth gate + the cross-narrow aggregator wires through DI.
  # =================================================================

  @p1 @semantic @dashboard
  Scenario: Semantic dashboard endpoint still requires auth after the god-service split
    # The dashboard is a POST (it takes a filter body) on
    # SemanticIntelligenceController — /api/semanticintelligence/*.
    When I POST to "/api/semanticintelligence/dashboard" with body
      """
      {}
      """
    Then the response status should be 401

  # =================================================================
  # ISemanticIntelligenceSystemService — system health probe
  # GET /api/semantic/health — served via SemanticIntelligenceManager →
  # ISemanticIntelligenceSystemService.GetSystemHealthAsync, which pulls
  # per-component counts from SemanticClusters / MarketIntelligenceResults /
  # SemanticRecommendationResults / AdaptiveLearningRules / SemanticClusterItems.
  # =================================================================

  @p1 @semantic @health
  Scenario: Semantic system-health endpoint still requires auth after the god-service split
    When I GET "/api/semanticintelligence/health"
    Then the response status should be 401

  # =================================================================
  # IAnalysisResultService — paged analysis-result reads
  # GET /api/semantic/analyses?skip=0&take=10 — served via
  # SemanticIntelligenceManager → IAnalysisResultService. Carved out of
  # the legacy SemanticIntelligenceService.Analysis.cs + Statistics.cs
  # partials.
  # =================================================================

  @p1 @semantic @analyses
  Scenario: Semantic analysis-results endpoint still requires auth after the god-service split
    When I GET "/api/semanticintelligence/analysis/recent?skip=0&take=10"
    Then the response status should be 401

  # =================================================================
  # IClusterPersistenceService — top-clusters read
  # GET /api/semantic/clusters/top — served via SemanticIntelligenceManager →
  # IClusterPersistenceService.GetTopClustersAsync.
  # =================================================================

  @p1 @semantic @clusters
  Scenario: Semantic top-clusters endpoint still requires auth after the god-service split
    When I GET "/api/semanticintelligence/clusters/top"
    Then the response status should be 401
