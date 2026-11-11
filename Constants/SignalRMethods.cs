namespace SailNexus.Constants;

/// <summary>
/// Single source of truth for all SignalR hub method/event name strings.
/// Every SendAsync() call and hub .On() registration MUST reference constants
/// from this class instead of hardcoding string literals.
/// The TypeScript frontend constants must mirror these exactly.
/// </summary>
public static class SignalRMethods
{
    // ── ScraperHub Methods ──────────────────────────────────────────────────

    public static class Scraper
    {
        // Status & lifecycle
        public const string ScrapingStarted = "ScrapingStarted";
        public const string ScrapingCompleted = "ScrapingCompleted";
        public const string ScrapingError = "ScrapingError";
        public const string ScrapingStatusUpdate = "ScrapingStatusUpdate";
        public const string ScrapingProgress = "ScrapingProgress";
        public const string ScrapingDetailedProgress = "ScrapingDetailedProgress";
        public const string ScrapingListingsProgress = "ScrapingListingsProgress";
        public const string ScraperStatusUpdate = "ScraperStatusUpdate";
        public const string ScraperDataUpdate = "ScraperDataUpdate";
        public const string ScraperStopped = "ScraperStopped";
        public const string ScraperResetNotification = "ScraperResetNotification";
        public const string ScraperHeartbeat = "ScraperHeartbeat";
        public const string ScraperStuckAlert = "ScraperStuckAlert";
        public const string RefreshScraperStatus = "RefreshScraperStatus";
        public const string BulkCancellation = "BulkCancellation";
        public const string LiveStatsUpdate = "LiveStatsUpdate";

        // Receiver methods (client → server pattern names)
        public const string ReceiveScraperStatusUpdate = "ReceiveScraperStatusUpdate";
        public const string ReceiveScraperProgress = "ReceiveScraperProgress";
        public const string ReceiveScraperLog = "ReceiveScraperLog";
        public const string ReceiveScraperData = "ReceiveScraperData";
        public const string ReceiveScraperRunComplete = "ReceiveScraperRunComplete";
        public const string ReceiveNewBoatListing = "ReceiveNewBoatListing";

        // Group management
        public const string JoinRunGroup = "JoinRunGroup";
        public const string LeaveRunGroup = "LeaveRunGroup";

        // Listings & data processing
        public const string ListingsProcessed = "ListingsProcessed";
        public const string FixturePipelineCompleted = "FixturePipelineCompleted";
        public const string DiscoveredBoatsStored = "DiscoveredBoatsStored";
        public const string SeedDataRefreshed = "SeedDataRefreshed";

        // Stale run recovery
        public const string StaleRunsCleanedUp = "StaleRunsCleanedUp";
        public const string StaleEnrichmentJobsRecovered = "StaleEnrichmentJobsRecovered";
        public const string StaleListingsUpdate = "StaleListingsUpdate";

        // Enrichment — single event per job status transition
        public const string EnrichmentJobStatusChanged = "EnrichmentJobStatusChanged";

        // Extraction & review
        public const string ExtractionCaptureCreated = "ExtractionCaptureCreated";
        public const string ReviewCreated = "ReviewCreated";
        public const string ReviewApproved = "ReviewApproved";
        public const string ReviewRejected = "ReviewRejected";
        public const string RejectionRecorded = "RejectionRecorded";

        // Semantic analysis (sent via ScraperHub context)
        public const string SemanticAnalysisStarted = "SemanticAnalysisStarted";
        public const string SemanticAnalysisTriggered = "SemanticAnalysisTriggered";
        public const string SemanticAnalysisCompleted = "SemanticAnalysisCompleted";
        public const string SemanticAnalysisFailed = "SemanticAnalysisFailed";
        public const string SemanticProgress = "SemanticProgress";
        public const string SemanticStatusResponse = "SemanticStatusResponse";
        public const string SemanticError = "SemanticError";
        public const string AnalyzeAllListingsStarted = "AnalyzeAllListingsStarted";
        public const string AnalyzeAllListingsCompleted = "AnalyzeAllListingsCompleted";
        public const string AnalyzeAllListingsFailed = "AnalyzeAllListingsFailed";

        // Market intelligence (sent via ScraperHub context)
        public const string MarketIntelligenceGenerated = "MarketIntelligenceGenerated";
        public const string MarketInsightsGenerated = "MarketInsightsGenerated";
        public const string MarketInsight = "MarketInsight";

        // Recommendations (sent via ScraperHub context)
        public const string RecommendationsCompleted = "RecommendationsCompleted";
        public const string RecommendationUpdate = "RecommendationUpdate";

        // Adaptive learning (sent via ScraperHub context)
        public const string AdaptiveLearningCompleted = "AdaptiveLearningCompleted";
        public const string AdaptiveLearningUpdate = "AdaptiveLearningUpdate";
        public const string AdaptiveLearningEvent = "AdaptiveLearningEvent";
        public const string AdaptiveLearningConfigurationUpdated = "AdaptiveLearningConfigurationUpdated";
        public const string AdaptiveLearningConfigurationReset = "AdaptiveLearningConfigurationReset";
        public const string LearningRulesOptimized = "LearningRulesOptimized";
        public const string QualityPrediction = "QualityPrediction";

        // LLM
        // LlmRequestLog + LlmRouterStatus moved to SignalRMethods.LlmActivity
        // and flow over the dedicated LlmActivityHub. Server-metrics-update
        // and config-change broadcasts remain on ScraperHub for now.
        public const string LlmServerMetricsUpdate = "LlmServerMetricsUpdate";
        public const string LlmServersConfigChanged = "LlmServersConfigChanged";
        // Pushed whenever LlmServerHealthMonitorService flips a server row's
        // HealthStatus / LastResponseTimeMs / LoadedModels. Keeps the admin
        // UI's /api/llmserver list in sync without polling.
        public const string LlmServerHealthUpdated = "LlmServerHealthUpdated";

        // Managed LLM Runtime (llama-server container lifecycle)
        public const string ManagedInstanceStatusChanged = "ManagedInstanceStatusChanged";
        public const string ManagedInstanceLogLine = "ManagedInstanceLogLine";
        public const string ManagedInstanceStatsUpdate = "ManagedInstanceStatsUpdate";
        public const string ManagedInstanceDeleted = "ManagedInstanceDeleted";
        public const string ModelDownloadProgress = "ModelDownloadProgress";
        public const string ModelDownloadCompleted = "ModelDownloadCompleted";
        public const string ModelDownloadFailed = "ModelDownloadFailed";
        public const string ModelFileDeleted = "ModelFileDeleted";

        // Docker engine capacity + probe lifecycle. Infrastructure tab
        // subscribes to these so GPU allocation bars move in real time and
        // long-running probes display stage-by-stage progress without
        // polling.
        public const string EngineCapacityUpdated = "EngineCapacityUpdated";
        public const string EngineProbeStarted = "EngineProbeStarted";
        public const string EngineProbeProgress = "EngineProbeProgress";
        public const string EngineProbeCompleted = "EngineProbeCompleted";

        // Worker
        public const string WorkerStatusUpdate = "WorkerStatusUpdate";
        public const string PythonServiceLog = "PythonServiceLog";

        // Service communication & diagnostics
        public const string ServiceCommunicationStatus = "ServiceCommunicationStatus";
        public const string ServiceDiagnostics = "ServiceDiagnostics";
        public const string ServiceHealthUpdate = "ServiceHealthUpdate";
        public const string ApiCommunicationFailure = "ApiCommunicationFailure";
        public const string SystemMetricsUpdate = "SystemMetricsUpdate";
        public const string SidebarSystemStatusUpdate = "SidebarSystemStatusUpdate";
        public const string SystemAlert = "SystemAlert";
        public const string MaintenanceCompleted = "MaintenanceCompleted";
        public const string BatchJobUpdate = "BatchJobUpdate";
        public const string RetryAttempt = "RetryAttempt";
        public const string CircuitBreakerUpdate = "CircuitBreakerUpdate";
        public const string LargePayloadStatus = "LargePayloadStatus";
        public const string PayloadCompressionStatus = "PayloadCompressionStatus";
        public const string SerializationError = "SerializationError";
        public const string AuthenticationStatus = "AuthenticationStatus";

        // Clustering
        public const string BoatClusteringStarted = "BoatClusteringStarted";
        public const string NewClusterDiscovered = "NewClusterDiscovered";
        public const string ClusteringResults = "ClusteringResults";
    }

    // ── Fixture Promotion Methods (broadcast via ScraperHub) ────────────────

    public static class Fixtures
    {
        public const string FixturePromotionQueued = "FixturePromotionQueued";
        public const string FixturePromotionComplete = "FixturePromotionComplete";
        public const string FixturePromotionInvalidated = "FixturePromotionInvalidated";
    }

    // ── Journey (Voyage) Methods — broadcast via NotificationHub groups ─────

    public static class Journey
    {
        public const string JourneyEventReceived = "JourneyEventReceived";
        public const string MilestoneUnlocked = "JourneyMilestoneUnlocked";
        public const string StageAdvanced = "JourneyStageAdvanced";
    }

    // ── Sailing Atlas Methods — broadcast via NotificationHub groups ────────
    // Live updates for codex reads, quiz passes, lab completions, glossary
    // hovers, rank advances, and historical-port dockings. Every atlas write
    // produces one of these on the user's NotificationHub group in addition
    // to flowing through the Journey event pipeline.

    public static class Atlas
    {
        // Content events
        public const string CodexEntryRead = "AtlasCodexEntryRead";
        public const string CodexEntryMastered = "AtlasCodexEntryMastered";
        public const string GlossaryTermLearned = "AtlasGlossaryTermLearned";

        // Quiz events
        public const string QuizPassed = "AtlasQuizPassed";
        public const string QuizPerfectScored = "AtlasQuizPerfectScored";

        // Interactive lab events
        public const string InteractiveLabStarted = "AtlasInteractiveLabStarted";
        public const string InteractiveLabCompleted = "AtlasInteractiveLabCompleted";
        public const string InteractiveLabMastered = "AtlasInteractiveLabMastered";

        // History Atlas events
        public const string HistoricalPortDocked = "AtlasHistoricalPortDocked";
        public const string FamousVoyageExplored = "AtlasFamousVoyageExplored";

        // Progression events
        public const string RankAdvanced = "AtlasRankAdvanced";
        public const string XpAwarded = "AtlasXpAwarded";
        public const string StreakUpdated = "AtlasStreakUpdated";
        public const string ChartOfTheWeekCompleted = "AtlasChartOfTheWeekCompleted";
    }

    // ── AI Analysis Methods — broadcast via NotificationHub user groups ─────
    // Per-listing AI analysis lifecycle events: orchestrator queues a job →
    // Started fires → four ComponentStarted → four ComponentCompleted (or
    // ComponentFailed) → Completed. Frontend store routes by BoatId.

    public static class AIAnalysis
    {
        public const string AnalysisStarted = "AIAnalysisStarted";
        public const string ComponentStarted = "AIAnalysisComponentStarted";
        public const string ComponentCompleted = "AIAnalysisComponentCompleted";
        public const string ComponentFailed = "AIAnalysisComponentFailed";
        public const string AnalysisCompleted = "AIAnalysisCompleted";
    }

    // ── NotificationHub Methods ─────────────────────────────────────────────

    public static class Notification
    {
        public const string ReceiveNotification = "ReceiveNotification";
        public const string NotificationRead = "NotificationRead";
        public const string AllNotificationsRead = "AllNotificationsRead";
        public const string NotificationDeleted = "NotificationDeleted";
        public const string ReceivePriceAlert = "ReceivePriceAlert";
        public const string PriceDropAlert = "PriceDropAlert";
        public const string ReceiveLocationPriceAlert = "ReceiveLocationPriceAlert";
        public const string ReceivePriceRangeAlert = "ReceivePriceRangeAlert";
        public const string AlertTriggered = "AlertTriggered";
        public const string SmartAlertTriggered = "SmartAlertTriggered";
        public const string AlertHistoryUpdate = "AlertHistoryUpdate";
        public const string PriceAlertTriggered = "PriceAlertTriggered";
        public const string NewMatchingListings = "NewMatchingListings";

        public const string AlertEventReceived = "AlertEventReceived";
        public const string AlertDigestReceived = "AlertDigestReceived";
        public const string LogIntegrityStatus = "LogIntegrityStatus";
        public const string SecurityAlert = "SecurityAlert";
        public const string HotDealAlert = "HotDealAlert";
        public const string WatchedBoatDealUpdate = "WatchedBoatDealUpdate";
        public const string MarketTrendAlert = "MarketTrendAlert";
        public const string NewListingAlert = "NewListingAlert";
        public const string SystemMaintenance = "SystemMaintenance";

        // Cross-tab favorite sync (W6-5): broadcast after every favorite
        // add / remove / status update so a second tab can reconcile its
        // in-memory favoritesStore without polling.
        public const string FavoriteUpdated = "FavoriteUpdated";

        // Alert-subscription CRUD sync: broadcast by AlertSubscriptionManager
        // to the mutating user's group after each successful create / update /
        // delete so the alerts page reconciles its list without a refetch.
        // Payload: { id: int, kind: byte (AlertSubscriptionKind) }.
        public const string AlertCreated = "AlertCreated";
        public const string AlertUpdated = "AlertUpdated";
        public const string AlertDeleted = "AlertDeleted";

        // Group management
        public const string JoinUserGroup = "JoinUserGroup";
        public const string LeaveUserGroup = "LeaveUserGroup";
    }

    // ── PriceUpdateHub Methods ──────────────────────────────────────────────

    public static class PriceUpdate
    {
        public const string ReceivePriceUpdate = "ReceivePriceUpdate";
        public const string ReceiveMarketTrendUpdate = "ReceiveMarketTrendUpdate";
        public const string ReceiveMarketAlert = "ReceiveMarketAlert";
    }

    // ── RecommendationHub Methods ───────────────────────────────────────────

    public static class Recommendation
    {
        public const string MarketTrendsUpdate = "MarketTrendsUpdate";
        public const string NewRecommendationsAvailable = "NewRecommendationsAvailable";
        public const string RecommendationScoreUpdate = "RecommendationScoreUpdate";
        public const string DealQualityUpdate = "DealQualityUpdate";
        public const string DealQualityError = "DealQualityError";
        public const string SeasonalInsightsUpdate = "SeasonalInsightsUpdate";
        public const string SimilarBoatsFound = "SimilarBoatsFound";
        public const string PersonalizedRecommendations = "PersonalizedRecommendations";
        public const string RecommendationError = "RecommendationError";
        public const string TrendingBoatsUpdate = "TrendingBoatsUpdate";
        public const string InteractionTracked = "InteractionTracked";
        public const string CacheCleared = "CacheCleared";
        public const string HotDealsUpdate = "HotDealsUpdate";
        public const string RecommendationsUpdated = "RecommendationsUpdated";
        public const string PreferencesUpdated = "PreferencesUpdated";
    }

    // ── SchedulingHub Methods ───────────────────────────────────────────────

    public static class Scheduling
    {
        public const string JobStatusChanged = "JobStatusChanged";
        public const string JobExecutionStarted = "JobExecutionStarted";
        public const string JobExecutionCompleted = "JobExecutionCompleted";
        public const string ConflictDetected = "ConflictDetected";
        public const string ConflictResolved = "ConflictResolved";
        public const string JobCreated = "JobCreated";
        public const string JobUpdated = "JobUpdated";
        public const string JobDeleted = "JobDeleted";
        public const string ScheduleOptimized = "ScheduleOptimized";
        public const string ScheduleUpdate = "ScheduleUpdate";
        public const string AnalyticsUpdated = "AnalyticsUpdated";
        public const string DashboardUpdated = "DashboardUpdated";
    }

    // ── SemanticIntelligenceHub Methods ──────────────────────────────────────

    public static class SemanticIntelligence
    {
        public const string ConfigurationUpdated = "ConfigurationUpdated";
        public const string AnalysisStarted = "AnalysisStarted";
        public const string AnalysisFinished = "AnalysisFinished";
        public const string AnalysisCompleted = "AnalysisCompleted";
        public const string AnalysisError = "AnalysisError";
        public const string AnalysisProgressUpdate = "AnalysisProgressUpdate";
        public const string ClusteringUpdate = "ClusteringUpdate";
        public const string MarketIntelligenceUpdate = "MarketIntelligenceUpdate";
        public const string SemanticInsight = "SemanticInsight";
        // Deprecated by LearningOptimizationFinished — kept temporarily because
        // the existing controller writes this name to the wire; removed in
        // Phase 3 once OptimizeScraperLearning is migrated to the optimizer.
        public const string LearningOptimizationCompleted = "LearningOptimizationCompleted";
        public const string InsightGenerated = "InsightGenerated";
        public const string SystemHealthUpdate = "SystemHealthUpdate";
        public const string PerformanceMetrics = "PerformanceMetrics";
        public const string TrendAnalysis = "TrendAnalysis";
        public const string MarketTrendDetected = "MarketTrendDetected";
        public const string LearningEventOccurred = "LearningEventOccurred";
        public const string AdaptiveLearningEvent = "AdaptiveLearningEvent";
        public const string SemanticSystemHealthUpdate = "SemanticSystemHealthUpdate";

        // Adaptive Learning closed-loop events. Emitted by the stream
        // consumer (rule lifecycle from Python) and by the optimizer
        // (progress + completion). Frontend store patches local state
        // off these without polling.
        public const string LearningRuleCreated = "LearningRuleCreated";
        public const string LearningRuleUpdated = "LearningRuleUpdated";
        public const string LearningRuleDeactivated = "LearningRuleDeactivated";
        public const string LearningRuleApplied = "LearningRuleApplied";
        public const string LearningOptimizationStarted = "LearningOptimizationStarted";
        public const string LearningOptimizationProgress = "LearningOptimizationProgress";
        public const string LearningOptimizationFinished = "LearningOptimizationFinished";
        public const string LearningConfigurationChanged = "LearningConfigurationChanged";
        // Recommendations + Insights live refresh (Addition C). Fired
        // when underlying signals change (rule deactivation, optimizer run,
        // config update, accept/dismiss/create-rule) so the admin board
        // updates without F5. Payload: { reason: string, at: DateTime }.
        public const string LearningRecommendationsRefreshed = "LearningRecommendationsRefreshed";
        public const string LearningInsightsRefreshed = "LearningInsightsRefreshed";

        // Cluster admin lifecycle events (Slice 7). Emitted from the recluster
        // trigger + cluster persistence path so admins watching /admin/clusters
        // see progress without polling. The cluster admin store joins the
        // "ClusterAdmin" group on bridge init.
        public const string ClusteringStarted = "ClusteringStarted";
        public const string ClusteringProgress = "ClusteringProgress";
        public const string ClusteringFinished = "ClusteringFinished";
        public const string ClusterChanged = "ClusterChanged";

        public const string ClusterAdminGroup = "ClusterAdmin";
    }

    // ── LlmActivityHub Methods — LLM activity stream ────────────────────────
    // Live, per-request LLM lifecycle events broadcast off the
    // `llm:activity` Redis stream. Clients subscribe to one or more of:
    //   - "LlmAll" — every event
    //   - "LlmServer:{id}" — events for one server
    //   - "LlmCaller:{name}" — events from one subsystem
    //
    // ServerSnapshot is the periodic per-server roll-up. ActivityEvent is the
    // unmodified envelope (kind discriminates). RoutingTopology is sent once
    // on (re)connect so clients can render the layout before live events
    // arrive.

    public static class LlmActivity
    {
        public const string ActivityEvent = "ActivityEvent";
        public const string ServerSnapshot = "ServerSnapshot";
        public const string RoutingTopology = "RoutingTopology";
        public const string AggregatesUpdate = "AggregatesUpdate";

        // Group-management receivers (client → server).
        public const string SubscribeAll = "SubscribeAll";
        public const string UnsubscribeAll = "UnsubscribeAll";
        public const string SubscribeServer = "SubscribeServer";
        public const string UnsubscribeServer = "UnsubscribeServer";
        public const string SubscribeCaller = "SubscribeCaller";
        public const string UnsubscribeCaller = "UnsubscribeCaller";
    }

    // ── Hub Path Constants ──────────────────────────────────────────────────

    public static class HubPaths
    {
        public const string Scraper = "/scraperHub";
        public const string Notification = "/notificationHub";
        public const string PriceUpdate = "/priceUpdateHub";
        public const string Recommendation = "/recommendationHub";
        public const string Scheduling = "/schedulingHub";
        public const string SemanticIntelligence = "/semanticIntelligenceHub";
        public const string LlmActivity = "/llmActivityHub";
    }
}
