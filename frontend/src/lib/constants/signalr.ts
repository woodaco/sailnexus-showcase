/**
 * Single source of truth for all SignalR hub method/event name strings.
 * These MUST mirror the C# SignalRMethods class in Constants/SignalRMethods.cs exactly.
 * Any mismatch will cause silent failures in real-time updates.
 */

// ScraperHub Methods

export const ScraperHubMethods = {
	// Status & lifecycle
	ScrapingStarted: 'ScrapingStarted',
	ScrapingCompleted: 'ScrapingCompleted',
	ScrapingError: 'ScrapingError',
	ScrapingStatusUpdate: 'ScrapingStatusUpdate',
	ScrapingProgress: 'ScrapingProgress',
	ScrapingDetailedProgress: 'ScrapingDetailedProgress',
	ScrapingListingsProgress: 'ScrapingListingsProgress',
	ScraperStatusUpdate: 'ScraperStatusUpdate',
	ScraperDataUpdate: 'ScraperDataUpdate',
	ScraperStopped: 'ScraperStopped',
	ScraperResetNotification: 'ScraperResetNotification',
	ScraperHeartbeat: 'ScraperHeartbeat',
	ScraperStuckAlert: 'ScraperStuckAlert',
	RefreshScraperStatus: 'RefreshScraperStatus',
	BulkCancellation: 'BulkCancellation',
	LiveStatsUpdate: 'LiveStatsUpdate',

	// Receiver methods
	ReceiveScraperStatusUpdate: 'ReceiveScraperStatusUpdate',
	ReceiveScraperProgress: 'ReceiveScraperProgress',
	ReceiveScraperLog: 'ReceiveScraperLog',
	ReceiveScraperData: 'ReceiveScraperData',
	ReceiveScraperRunComplete: 'ReceiveScraperRunComplete',
	ReceiveNewBoatListing: 'ReceiveNewBoatListing',

	// Group management
	JoinRunGroup: 'JoinRunGroup',
	LeaveRunGroup: 'LeaveRunGroup',

	// Listings & data processing
	ListingsProcessed: 'ListingsProcessed',
	DiscoveredBoatsStored: 'DiscoveredBoatsStored',
	SeedDataRefreshed: 'SeedDataRefreshed',

	// Stale run recovery
	StaleRunsCleanedUp: 'StaleRunsCleanedUp',
	StaleEnrichmentJobsRecovered: 'StaleEnrichmentJobsRecovered',
	StaleListingsUpdate: 'StaleListingsUpdate',

	// Enrichment
	EnrichmentJobStatusChanged: 'EnrichmentJobStatusChanged',

	// Extraction & review
	ExtractionCaptureCreated: 'ExtractionCaptureCreated',
	ReviewCreated: 'ReviewCreated',
	ReviewApproved: 'ReviewApproved',
	ReviewRejected: 'ReviewRejected',
	RejectionRecorded: 'RejectionRecorded',

	// Semantic analysis (sent via ScraperHub context)
	SemanticAnalysisStarted: 'SemanticAnalysisStarted',
	SemanticAnalysisTriggered: 'SemanticAnalysisTriggered',
	SemanticAnalysisCompleted: 'SemanticAnalysisCompleted',
	SemanticAnalysisFailed: 'SemanticAnalysisFailed',
	SemanticProgress: 'SemanticProgress',
	SemanticStatusResponse: 'SemanticStatusResponse',
	SemanticError: 'SemanticError',
	AnalyzeAllListingsStarted: 'AnalyzeAllListingsStarted',
	AnalyzeAllListingsCompleted: 'AnalyzeAllListingsCompleted',
	AnalyzeAllListingsFailed: 'AnalyzeAllListingsFailed',

	// Market intelligence (sent via ScraperHub context)
	MarketIntelligenceGenerated: 'MarketIntelligenceGenerated',
	MarketInsightsGenerated: 'MarketInsightsGenerated',
	MarketInsight: 'MarketInsight',

	// Recommendations (sent via ScraperHub context)
	RecommendationsCompleted: 'RecommendationsCompleted',
	RecommendationUpdate: 'RecommendationUpdate',

	// Adaptive learning (sent via ScraperHub context)
	AdaptiveLearningCompleted: 'AdaptiveLearningCompleted',
	AdaptiveLearningUpdate: 'AdaptiveLearningUpdate',
	AdaptiveLearningEvent: 'AdaptiveLearningEvent',
	AdaptiveLearningConfigurationUpdated: 'AdaptiveLearningConfigurationUpdated',
	AdaptiveLearningConfigurationReset: 'AdaptiveLearningConfigurationReset',
	LearningRulesOptimized: 'LearningRulesOptimized',

	// LLM
	LlmRequestLog: 'LlmRequestLog',
	LlmServerMetricsUpdate: 'LlmServerMetricsUpdate',
	LlmServersConfigChanged: 'LlmServersConfigChanged',
	LlmServerHealthUpdated: 'LlmServerHealthUpdated',

	// Managed LLM Runtime (llama-server containers)
	ManagedInstanceStatusChanged: 'ManagedInstanceStatusChanged',
	ManagedInstanceLogLine: 'ManagedInstanceLogLine',
	ManagedInstanceStatsUpdate: 'ManagedInstanceStatsUpdate',
	ManagedInstanceDeleted: 'ManagedInstanceDeleted',
	ModelDownloadProgress: 'ModelDownloadProgress',
	ModelDownloadCompleted: 'ModelDownloadCompleted',
	ModelDownloadFailed: 'ModelDownloadFailed',
	ModelFileDeleted: 'ModelFileDeleted',

	// Infrastructure — Docker engine capacity + probe lifecycle
	EngineCapacityUpdated: 'EngineCapacityUpdated',
	EngineProbeStarted: 'EngineProbeStarted',
	EngineProbeProgress: 'EngineProbeProgress',
	EngineProbeCompleted: 'EngineProbeCompleted',

	// Worker
	WorkerStatusUpdate: 'WorkerStatusUpdate',
	PythonServiceLog: 'PythonServiceLog',

	// Service communication & diagnostics
	ServiceCommunicationStatus: 'ServiceCommunicationStatus',
	ServiceDiagnostics: 'ServiceDiagnostics',
	ServiceHealthUpdate: 'ServiceHealthUpdate',
	ApiCommunicationFailure: 'ApiCommunicationFailure',
	SystemMetricsUpdate: 'SystemMetricsUpdate',
	SidebarSystemStatusUpdate: 'SidebarSystemStatusUpdate',
	SystemAlert: 'SystemAlert',
	MaintenanceCompleted: 'MaintenanceCompleted',
	BatchJobUpdate: 'BatchJobUpdate',
	RetryAttempt: 'RetryAttempt',
	CircuitBreakerUpdate: 'CircuitBreakerUpdate',
	LargePayloadStatus: 'LargePayloadStatus',
	PayloadCompressionStatus: 'PayloadCompressionStatus',
	SerializationError: 'SerializationError',
	AuthenticationStatus: 'AuthenticationStatus',

	// Clustering
	BoatClusteringStarted: 'BoatClusteringStarted',
	NewClusterDiscovered: 'NewClusterDiscovered',
	ClusteringResults: 'ClusteringResults'
} as const;

// Journey (Voyage) Methods — broadcast via NotificationHub groups

export const JourneyHubMethods = {
	JourneyEventReceived: 'JourneyEventReceived',
	MilestoneUnlocked: 'JourneyMilestoneUnlocked',
	StageAdvanced: 'JourneyStageAdvanced'
} as const;

// AI Analysis Methods — broadcast via NotificationHub user groups
// Mirrors Constants/SignalRMethods.cs::AIAnalysis on the backend.

export const AIAnalysisHubMethods = {
	AnalysisStarted: 'AIAnalysisStarted',
	ComponentStarted: 'AIAnalysisComponentStarted',
	ComponentCompleted: 'AIAnalysisComponentCompleted',
	ComponentFailed: 'AIAnalysisComponentFailed',
	AnalysisCompleted: 'AIAnalysisCompleted'
} as const;

// Atlas Methods — broadcast via NotificationHub groups

export const AtlasHubMethods = {
	// Content events
	CodexEntryRead: 'AtlasCodexEntryRead',
	CodexEntryMastered: 'AtlasCodexEntryMastered',
	GlossaryTermLearned: 'AtlasGlossaryTermLearned',

	// Quiz events
	QuizPassed: 'AtlasQuizPassed',
	QuizPerfectScored: 'AtlasQuizPerfectScored',

	// Interactive lab events
	InteractiveLabStarted: 'AtlasInteractiveLabStarted',
	InteractiveLabCompleted: 'AtlasInteractiveLabCompleted',
	InteractiveLabMastered: 'AtlasInteractiveLabMastered',

	// History Atlas events
	HistoricalPortDocked: 'AtlasHistoricalPortDocked',
	FamousVoyageExplored: 'AtlasFamousVoyageExplored',

	// Progression events
	RankAdvanced: 'AtlasRankAdvanced',
	XpAwarded: 'AtlasXpAwarded',
	StreakUpdated: 'AtlasStreakUpdated',
	ChartOfTheWeekCompleted: 'AtlasChartOfTheWeekCompleted',
} as const;

// NotificationHub Methods

export const NotificationHubMethods = {
	ReceiveNotification: 'ReceiveNotification',
	NotificationRead: 'NotificationRead',
	AllNotificationsRead: 'AllNotificationsRead',
	NotificationDeleted: 'NotificationDeleted',
	// Canonical alert-firing event emitted by InboxChannelAdapter and
	// TransactionalEmailService — mirrors
	// SignalRMethods.Notification.AlertEventReceived on the backend.
	AlertEventReceived: 'AlertEventReceived',
	ReceivePriceAlert: 'ReceivePriceAlert',
	PriceDropAlert: 'PriceDropAlert',
	ReceiveLocationPriceAlert: 'ReceiveLocationPriceAlert',
	ReceivePriceRangeAlert: 'ReceivePriceRangeAlert',
	AlertTriggered: 'AlertTriggered',
	SmartAlertTriggered: 'SmartAlertTriggered',
	AlertHistoryUpdate: 'AlertHistoryUpdate',
	PriceAlertTriggered: 'PriceAlertTriggered',
	NewMatchingListings: 'NewMatchingListings',
	LogIntegrityStatus: 'LogIntegrityStatus',
	SecurityAlert: 'SecurityAlert',
	HotDealAlert: 'HotDealAlert',
	WatchedBoatDealUpdate: 'WatchedBoatDealUpdate',
	MarketTrendAlert: 'MarketTrendAlert',
	NewListingAlert: 'NewListingAlert',
	SystemMaintenance: 'SystemMaintenance',

	// Cross-tab favorite sync (W6-5)
	FavoriteUpdated: 'FavoriteUpdated',

	// Group management
	JoinUserGroup: 'JoinUserGroup',
	LeaveUserGroup: 'LeaveUserGroup'
} as const;

// PriceUpdateHub Methods

export const PriceUpdateHubMethods = {
	ReceivePriceUpdate: 'ReceivePriceUpdate',
	ReceiveMarketTrendUpdate: 'ReceiveMarketTrendUpdate',
	ReceiveMarketAlert: 'ReceiveMarketAlert'
} as const;

// RecommendationHub Methods

export const RecommendationHubMethods = {
	MarketTrendsUpdate: 'MarketTrendsUpdate',
	NewRecommendationsAvailable: 'NewRecommendationsAvailable',
	RecommendationScoreUpdate: 'RecommendationScoreUpdate',
	DealQualityUpdate: 'DealQualityUpdate',
	DealQualityError: 'DealQualityError',
	SeasonalInsightsUpdate: 'SeasonalInsightsUpdate',
	SimilarBoatsFound: 'SimilarBoatsFound',
	PersonalizedRecommendations: 'PersonalizedRecommendations',
	RecommendationError: 'RecommendationError',
	TrendingBoatsUpdate: 'TrendingBoatsUpdate',
	InteractionTracked: 'InteractionTracked',
	CacheCleared: 'CacheCleared',
	HotDealsUpdate: 'HotDealsUpdate',
	RecommendationsUpdated: 'RecommendationsUpdated',
	PreferencesUpdated: 'PreferencesUpdated'
} as const;

// SchedulingHub Methods

export const SchedulingHubMethods = {
	JobStatusChanged: 'JobStatusChanged',
	JobExecutionStarted: 'JobExecutionStarted',
	JobExecutionCompleted: 'JobExecutionCompleted',
	ConflictDetected: 'ConflictDetected',
	ConflictResolved: 'ConflictResolved',
	JobCreated: 'JobCreated',
	JobUpdated: 'JobUpdated',
	JobDeleted: 'JobDeleted',
	ScheduleOptimized: 'ScheduleOptimized',
	ScheduleUpdate: 'ScheduleUpdate',
	AnalyticsUpdated: 'AnalyticsUpdated',
	DashboardUpdated: 'DashboardUpdated'
} as const;

// SemanticIntelligenceHub Methods

export const SemanticIntelligenceHubMethods = {
	ConfigurationUpdated: 'ConfigurationUpdated',
	AnalysisStarted: 'AnalysisStarted',
	AnalysisFinished: 'AnalysisFinished',
	AnalysisCompleted: 'AnalysisCompleted',
	AnalysisError: 'AnalysisError',
	AnalysisProgressUpdate: 'AnalysisProgressUpdate',
	ClusteringUpdate: 'ClusteringUpdate',
	MarketIntelligenceUpdate: 'MarketIntelligenceUpdate',
	SemanticInsight: 'SemanticInsight',
	LearningOptimizationCompleted: 'LearningOptimizationCompleted',
	InsightGenerated: 'InsightGenerated',
	SystemHealthUpdate: 'SystemHealthUpdate',
	PerformanceMetrics: 'PerformanceMetrics',
	TrendAnalysis: 'TrendAnalysis',
	MarketTrendDetected: 'MarketTrendDetected',
	LearningEventOccurred: 'LearningEventOccurred',
	SemanticSystemHealthUpdate: 'SemanticSystemHealthUpdate',

	// Adaptive Learning closed-loop events (must mirror
	// Constants/SignalRMethods.cs::SemanticIntelligence on the backend)
	LearningRuleCreated: 'LearningRuleCreated',
	LearningRuleUpdated: 'LearningRuleUpdated',
	LearningRuleDeactivated: 'LearningRuleDeactivated',
	LearningRuleApplied: 'LearningRuleApplied',
	LearningOptimizationStarted: 'LearningOptimizationStarted',
	LearningOptimizationProgress: 'LearningOptimizationProgress',
	LearningOptimizationFinished: 'LearningOptimizationFinished',
	LearningConfigurationChanged: 'LearningConfigurationChanged',
	LearningRecommendationsRefreshed: 'LearningRecommendationsRefreshed',
	LearningInsightsRefreshed: 'LearningInsightsRefreshed',

	// Cluster admin lifecycle (Slice 7). Must mirror
	// Constants/SignalRMethods.cs::SemanticIntelligence on the backend.
	ClusteringStarted: 'ClusteringStarted',
	ClusteringProgress: 'ClusteringProgress',
	ClusteringFinished: 'ClusteringFinished',
	ClusterChanged: 'ClusterChanged',

	// Server-side method on SemanticIntelligenceHub the client calls to join
	// the broadcast group.
	SubscribeToClusterAdmin: 'SubscribeToClusterAdmin',
	UnsubscribeFromClusterAdmin: 'UnsubscribeFromClusterAdmin'
} as const;

// Hub Path Constants

export const HubPaths = {
	Scraper: '/hubs/scraper',
	Notification: '/hubs/notifications',
	PriceUpdate: '/hubs/price-updates',
	Recommendation: '/hubs/recommendations',
	Scheduling: '/hubs/scheduling',
	SemanticIntelligence: '/hubs/semantic-intelligence',
	LlmActivity: '/llmActivityHub'
} as const;

// LlmActivityHub Methods — LLM activity stream. Mirror of
// SignalRMethods.LlmActivity in Constants/SignalRMethods.cs.

export const LlmActivityHubMethods = {
	// Server → client broadcasts
	ActivityEvent: 'ActivityEvent',
	ServerSnapshot: 'ServerSnapshot',
	RoutingTopology: 'RoutingTopology',
	AggregatesUpdate: 'AggregatesUpdate',

	// Client → server invocations
	SubscribeAll: 'SubscribeAll',
	UnsubscribeAll: 'UnsubscribeAll',
	SubscribeServer: 'SubscribeServer',
	UnsubscribeServer: 'UnsubscribeServer',
	SubscribeCaller: 'SubscribeCaller',
	UnsubscribeCaller: 'UnsubscribeCaller'
} as const;

// Wire-stable kind values published by Python RouterObserver.
export const LlmActivityEventKinds = {
	RequestQueued: 'request_queued',
	RequestChosen: 'request_chosen',
	RequestStarted: 'request_started',
	TokenChunk: 'token_chunk',
	ToolCallStarted: 'tool_call_started',
	ToolCallCompleted: 'tool_call_completed',
	RequestCompleted: 'request_completed',
	RequestFailed: 'request_failed',
	RequestCancelled: 'request_cancelled',
	ServerStateChanged: 'server_state_changed',
	ServerLoadUpdate: 'server_load_update',
	CircuitTripped: 'circuit_tripped',
	CircuitClosed: 'circuit_closed',
	ModelLoading: 'model_loading',
	ModelReady: 'model_ready'
} as const;

export type LlmActivityEventKind =
	(typeof LlmActivityEventKinds)[keyof typeof LlmActivityEventKinds];

// Custom Window Event Names
// These are the camelCase versions dispatched via window.dispatchEvent()

export const WindowEvents = {
	scraperProgress: 'scraperProgress',
	scraperLog: 'scraperLog',
	scraperData: 'scraperData',
	scrapingStatusUpdate: 'scrapingStatusUpdate',
	scrapingProgress: 'scrapingProgress',
	scrapingDetailedProgress: 'scrapingDetailedProgress',
	extractionCaptureCreated: 'extractionCaptureCreated',
	reviewCreated: 'reviewCreated',
	reviewApproved: 'reviewApproved',
	reviewRejected: 'reviewRejected',
	pythonServiceLog: 'pythonServiceLog',
	workerStatusUpdate: 'workerStatusUpdate',
	refreshScraperStatus: 'refreshScraperStatus',
	llmRequestLog: 'llmRequestLog',
	llmServerMetricsUpdate: 'llmServerMetricsUpdate',
	llmServersConfigChanged: 'llmServersConfigChanged',
	llmServerHealthUpdated: 'llmServerHealthUpdated',
	managedInstanceStatusChanged: 'managedInstanceStatusChanged',
	managedInstanceLogLine: 'managedInstanceLogLine',
	managedInstanceStatsUpdate: 'managedInstanceStatsUpdate',
	managedInstanceDeleted: 'managedInstanceDeleted',
	modelDownloadProgress: 'modelDownloadProgress',
	modelDownloadCompleted: 'modelDownloadCompleted',
	modelDownloadFailed: 'modelDownloadFailed',
	modelFileDeleted: 'modelFileDeleted',
	engineCapacityUpdated: 'engineCapacityUpdated',
	engineProbeStarted: 'engineProbeStarted',
	engineProbeProgress: 'engineProbeProgress',
	engineProbeCompleted: 'engineProbeCompleted',
	newBoatListing: 'newBoatListing',
	semanticAnalysisProgress: 'semanticAnalysisProgress',
	analysisProgressUpdate: 'analysisProgressUpdate',
	clusteringUpdate: 'clusteringUpdate',
	marketIntelligenceUpdate: 'marketIntelligenceUpdate',
	adaptiveLearningEvent: 'adaptiveLearningEvent',
	// Adaptive Learning closed-loop window events. Fired by signalrService
	// when the matching SemanticIntelligenceHub event arrives so the
	// adaptiveLearningStore can patch state without polling.
	learningRuleCreated: 'learningRuleCreated',
	learningRuleUpdated: 'learningRuleUpdated',
	learningRuleDeactivated: 'learningRuleDeactivated',
	learningRuleApplied: 'learningRuleApplied',
	learningOptimizationStarted: 'learningOptimizationStarted',
	learningOptimizationProgress: 'learningOptimizationProgress',
	learningOptimizationFinished: 'learningOptimizationFinished',
	learningConfigurationChanged: 'learningConfigurationChanged',
	learningRecommendationsRefreshed: 'learningRecommendationsRefreshed',
	learningInsightsRefreshed: 'learningInsightsRefreshed',
	semanticInsight: 'semanticInsight',
	analysisCompleted: 'analysisCompleted',
	analysisError: 'analysisError',
	systemHealthUpdate: 'systemHealthUpdate',
	performanceMetrics: 'performanceMetrics',
	trendAnalysis: 'trendAnalysis',
	personalizedRecommendations: 'personalizedRecommendations',
	newRecommendationsAvailable: 'newRecommendationsAvailable',
	recommendationScoreUpdate: 'recommendationScoreUpdate',
	dealQualityUpdate: 'dealQualityUpdate',
	marketTrendsUpdate: 'marketTrendsUpdate',
	recommendationError: 'recommendationError',
	seasonalInsightsUpdate: 'seasonalInsightsUpdate',
	similarBoatsFound: 'similarBoatsFound',
	trendingBoatsUpdate: 'trendingBoatsUpdate',
	interactionTracked: 'interactionTracked',
	cacheCleared: 'cacheCleared',
	scraperRunCompleted: 'scraperRunCompleted'
} as const;
