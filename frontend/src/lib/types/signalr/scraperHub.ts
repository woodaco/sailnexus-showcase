// Auto-derived from Constants/SignalRMethods.cs (Scraper, Fixtures, AIAnalysis).
// Single source of truth for ScraperHub broadcast payloads on the frontend.
//
// Property names use camelCase to match the backend's JSON serialization
// (System.Text.Json + camelCase policy). Do NOT add adoption changes here —
// this module exclusively defines contracts.

// ─── Common scraper payloads ────────────────────────────────────────────────

export interface ScraperStatusUpdatePayload {
  scraperId: number;
  scraperName?: string;
  status: string;
  message?: string;
  timestamp: string;
}

export interface ScraperProgressPayload {
  runId: number;
  scraperId: number;
  progress: number;
  itemsProcessed: number;
  itemsTotal?: number;
  currentUrl?: string;
  status: string;
  estimatedTimeRemaining?: number;
  timestamp?: string;
}

export interface ScraperListingsProgressPayload {
  runId: number;
  scraperId: number;
  listingsFound: number;
  listingsProcessed: number;
  listingsTotal?: number;
  timestamp: string;
}

export interface ScraperHeartbeatPayload {
  runId: number;
  scraperId: number;
  timestamp: string;
}

export interface ScraperStuckAlertPayload {
  runId: number;
  scraperId: number;
  stuckSinceUtc: string;
  reason?: string;
}

export interface ScrapingErrorPayload {
  runId?: number;
  scraperId: number;
  error: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface ScrapingLifecyclePayload {
  runId: number;
  scraperId: number;
  scraperName?: string;
  timestamp: string;
}

export interface ScraperResetNotificationPayload {
  scraperId: number;
  reason?: string;
  timestamp: string;
}

export interface BulkCancellationPayload {
  cancelledRunIds: number[];
  reason?: string;
  timestamp: string;
}

export interface LiveStatsUpdatePayload {
  totalActiveRuns: number;
  totalItemsPerMinute: number;
  successRate: number;
  errorRate: number;
  timestamp: string;
}

export interface ListingsProcessedPayload {
  runId: number;
  scraperId: number;
  added: number;
  updated: number;
  skipped: number;
  errored: number;
  timestamp: string;
}

export interface FixturePipelineCompletedPayload {
  runId: number;
  scraperId: number;
  fixturesProduced: number;
  timestamp: string;
}

export interface DiscoveredBoatsStoredPayload {
  runId: number;
  scraperId: number;
  count: number;
  timestamp: string;
}

export interface SeedDataRefreshedPayload {
  scraperId: number;
  timestamp: string;
}

// ─── Stale run recovery ─────────────────────────────────────────────────────

export interface StaleRunsCleanedUpPayload {
  cleanedRunIds: number[];
  timestamp: string;
}

export interface StaleEnrichmentJobsRecoveredPayload {
  recoveredJobIds: string[];
  timestamp: string;
}

export interface StaleListingsUpdatePayload {
  scraperId: number;
  updatedCount: number;
  timestamp: string;
}

// ─── Enrichment ─────────────────────────────────────────────────────────────

export interface EnrichmentJobStatusChangedPayload {
  jobId: string;
  scope: string;
  status: string;
  previousStatus?: string;
  message?: string;
  timestamp: string;
}

// ─── Extraction & review ────────────────────────────────────────────────────

export interface ExtractionCaptureCreatedPayload {
  captureId: string;
  scraperId: number;
  url: string;
  timestamp: string;
}

export interface ReviewLifecyclePayload {
  reviewId: string;
  scraperId?: number;
  reason?: string;
  reviewerId?: string;
  timestamp: string;
}

export interface RejectionRecordedPayload {
  url: string;
  reason: string;
  scraperId?: number;
  timestamp: string;
}

// ─── Semantic / market / recommendations (broadcast via ScraperHub) ────────

export interface SemanticAnalysisLifecyclePayload {
  analysisId: string;
  scraperId?: number;
  status?: string;
  message?: string;
  timestamp: string;
}

export interface SemanticProgressPayload {
  analysisId: string;
  progress: number;
  stage?: string;
  timestamp: string;
}

export interface SemanticErrorPayload {
  analysisId?: string;
  error: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface AnalyzeAllListingsLifecyclePayload {
  jobId?: string;
  scraperId?: number;
  totalListings?: number;
  timestamp: string;
}

export interface MarketIntelligencePayload {
  analysisId?: string;
  segment?: string;
  data: Record<string, unknown>;
  timestamp: string;
}

export interface MarketInsightPayload {
  insightId: string;
  type: string;
  message: string;
  data?: Record<string, unknown>;
  timestamp: string;
}

export interface RecommendationUpdatePayload {
  userId?: string;
  scraperId?: number;
  recommendations: unknown[];
  timestamp: string;
}

// ─── Adaptive learning ──────────────────────────────────────────────────────

export interface AdaptiveLearningPayload {
  scope?: string;
  ruleCount?: number;
  metrics?: Record<string, number>;
  timestamp: string;
}

export interface AdaptiveLearningEventPayload {
  eventType: string;
  scraperId?: number;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface AdaptiveLearningConfigurationPayload {
  configurationId: string;
  changes?: Record<string, unknown>;
  timestamp: string;
}

export interface QualityPredictionPayload {
  url: string;
  predictedQuality: number;
  confidence: number;
  timestamp: string;
}

// ─── LLM ────────────────────────────────────────────────────────────────────

export interface LlmRequestLogPayload {
  requestId: string;
  serverId?: string;
  model?: string;
  durationMs?: number;
  status: string;
  timestamp: string;
}

export interface LlmServerMetricsUpdatePayload {
  serverId: string;
  loadedModels?: string[];
  responseTimeMs?: number;
  metrics?: Record<string, number>;
  timestamp: string;
}

export interface LlmServersConfigChangedPayload {
  changeType: 'created' | 'updated' | 'deleted';
  serverId?: string;
  timestamp: string;
}

export interface LlmRouterStatusPayload {
  status: string;
  servers: unknown[];
  timestamp: string;
}

export interface LlmServerHealthUpdatedPayload {
  serverId: string;
  healthStatus: string;
  lastResponseTimeMs?: number;
  loadedModels?: string[];
  timestamp: string;
}

// ─── Managed LLM runtime ────────────────────────────────────────────────────

export interface ManagedInstanceStatusChangedPayload {
  instanceId: string;
  status: string;
  message?: string;
  timestamp: string;
}

export interface ManagedInstanceLogLinePayload {
  instanceId: string;
  stream: 'stdout' | 'stderr';
  line: string;
  timestamp: string;
}

export interface ManagedInstanceStatsUpdatePayload {
  instanceId: string;
  cpuPercent?: number;
  memoryBytes?: number;
  gpuMemoryBytes?: number;
  timestamp: string;
}

export interface ManagedInstanceDeletedPayload {
  instanceId: string;
  timestamp: string;
}

export interface ModelDownloadProgressPayload {
  modelId: string;
  bytesDownloaded: number;
  bytesTotal?: number;
  percent?: number;
  timestamp: string;
}

export interface ModelDownloadCompletedPayload {
  modelId: string;
  filePath: string;
  sizeBytes: number;
  sha256?: string;
  timestamp: string;
}

export interface ModelDownloadFailedPayload {
  modelId: string;
  error: string;
  timestamp: string;
}

export interface ModelFileDeletedPayload {
  modelId: string;
  filePath: string;
  timestamp: string;
}

// ─── Engine capacity / probes ───────────────────────────────────────────────

export interface EngineCapacityUpdatedPayload {
  engineId: string;
  cpuAvailable?: number;
  memoryAvailableBytes?: number;
  gpuAvailableBytes?: number;
  timestamp: string;
}

export interface EngineProbePayload {
  probeId: string;
  engineId: string;
  stage?: string;
  progress?: number;
  result?: Record<string, unknown>;
  timestamp: string;
}

// ─── Worker / service health ────────────────────────────────────────────────

export interface WorkerStatusUpdatePayload {
  workerId: string;
  status: string;
  metrics?: Record<string, number>;
  timestamp: string;
}

export interface PythonServiceLogPayload {
  level: string;
  message: string;
  timestamp: string;
  context?: Record<string, unknown>;
}

export interface ServiceCommunicationStatusPayload {
  service: string;
  status: string;
  message?: string;
  timestamp: string;
}

export interface ServiceDiagnosticsPayload {
  service: string;
  diagnostics: Record<string, unknown>;
  timestamp: string;
}

export interface ServiceHealthUpdatePayload {
  service: string;
  healthStatus: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface ApiCommunicationFailurePayload {
  endpoint: string;
  statusCode?: number;
  error: string;
  timestamp: string;
}

export interface SystemMetricsUpdatePayload {
  metrics: Record<string, number>;
  timestamp: string;
}

export interface SystemAlertPayload {
  severity: 'info' | 'warning' | 'error' | 'critical';
  message: string;
  source?: string;
  timestamp: string;
}

export interface MaintenanceCompletedPayload {
  task: string;
  durationMs: number;
  timestamp: string;
}

export interface BatchJobUpdatePayload {
  jobId: string;
  status: string;
  progress?: number;
  timestamp: string;
}

export interface RetryAttemptPayload {
  operation: string;
  attempt: number;
  maxAttempts: number;
  error?: string;
  timestamp: string;
}

export interface CircuitBreakerUpdatePayload {
  resource: string;
  state: 'open' | 'closed' | 'half-open';
  timestamp: string;
}

export interface LargePayloadStatusPayload {
  payloadId: string;
  sizeBytes: number;
  state: string;
  timestamp: string;
}

export interface PayloadCompressionStatusPayload {
  payloadId: string;
  originalBytes: number;
  compressedBytes: number;
  ratio: number;
  timestamp: string;
}

export interface SerializationErrorPayload {
  type: string;
  error: string;
  timestamp: string;
}

export interface AuthenticationStatusPayload {
  service: string;
  status: string;
  timestamp: string;
}

// ─── Clustering ─────────────────────────────────────────────────────────────

export interface BoatClusteringStartedPayload {
  scraperId: number;
  jobId: string;
  timestamp: string;
}

export interface NewClusterDiscoveredPayload {
  clusterId: string;
  label?: string;
  size: number;
  timestamp: string;
}

export interface ClusteringResultsPayload {
  jobId: string;
  clusters: unknown[];
  timestamp: string;
}

// ─── Fixture promotion ──────────────────────────────────────────────────────

export interface FixturePromotionPayload {
  fixtureId: string;
  status: string;
  reason?: string;
  timestamp: string;
}

// ─── AI analysis (per-listing pipeline) ─────────────────────────────────────

export interface AIAnalysisStartedPayload {
  analysisId: string;
  boatId: number;
  components: string[];
  timestamp: string;
}

export interface AIAnalysisComponentLifecyclePayload {
  analysisId: string;
  boatId: number;
  component: string;
  durationMs?: number;
  result?: unknown;
  timestamp: string;
}

export interface AIAnalysisComponentFailedPayload {
  analysisId: string;
  boatId: number;
  component: string;
  error: string;
  timestamp: string;
}

export interface AIAnalysisCompletedPayload {
  analysisId: string;
  boatId: number;
  durationMs: number;
  results: Record<string, unknown>;
  timestamp: string;
}

// ─── Event map ──────────────────────────────────────────────────────────────

export interface ScraperHubEvents {
  // Status & lifecycle
  ScrapingStarted: ScrapingLifecyclePayload;
  ScrapingCompleted: ScrapingLifecyclePayload;
  ScrapingError: ScrapingErrorPayload;
  ScrapingStatusUpdate: ScraperStatusUpdatePayload;
  ScrapingProgress: ScraperProgressPayload;
  ScrapingDetailedProgress: ScraperProgressPayload;
  ScrapingListingsProgress: ScraperListingsProgressPayload;
  ScraperStatusUpdate: ScraperStatusUpdatePayload;
  ScraperDataUpdate: ListingsProcessedPayload;
  ScraperStopped: ScrapingLifecyclePayload;
  ScraperResetNotification: ScraperResetNotificationPayload;
  ScraperHeartbeat: ScraperHeartbeatPayload;
  ScraperStuckAlert: ScraperStuckAlertPayload;
  RefreshScraperStatus: ScraperStatusUpdatePayload;
  BulkCancellation: BulkCancellationPayload;
  LiveStatsUpdate: LiveStatsUpdatePayload;

  // Listings & data processing
  ListingsProcessed: ListingsProcessedPayload;
  FixturePipelineCompleted: FixturePipelineCompletedPayload;
  DiscoveredBoatsStored: DiscoveredBoatsStoredPayload;
  SeedDataRefreshed: SeedDataRefreshedPayload;

  // Stale run recovery
  StaleRunsCleanedUp: StaleRunsCleanedUpPayload;
  StaleEnrichmentJobsRecovered: StaleEnrichmentJobsRecoveredPayload;
  StaleListingsUpdate: StaleListingsUpdatePayload;

  // Enrichment
  EnrichmentJobStatusChanged: EnrichmentJobStatusChangedPayload;

  // Extraction & review
  ExtractionCaptureCreated: ExtractionCaptureCreatedPayload;
  ReviewCreated: ReviewLifecyclePayload;
  ReviewApproved: ReviewLifecyclePayload;
  ReviewRejected: ReviewLifecyclePayload;
  RejectionRecorded: RejectionRecordedPayload;

  // Semantic analysis (via ScraperHub)
  SemanticAnalysisStarted: SemanticAnalysisLifecyclePayload;
  SemanticAnalysisTriggered: SemanticAnalysisLifecyclePayload;
  SemanticAnalysisCompleted: SemanticAnalysisLifecyclePayload;
  SemanticAnalysisFailed: SemanticAnalysisLifecyclePayload;
  SemanticProgress: SemanticProgressPayload;
  SemanticStatusResponse: SemanticAnalysisLifecyclePayload;
  SemanticError: SemanticErrorPayload;
  AnalyzeAllListingsStarted: AnalyzeAllListingsLifecyclePayload;
  AnalyzeAllListingsCompleted: AnalyzeAllListingsLifecyclePayload;
  AnalyzeAllListingsFailed: AnalyzeAllListingsLifecyclePayload;

  // Market intelligence (via ScraperHub)
  MarketIntelligenceGenerated: MarketIntelligencePayload;
  MarketInsightsGenerated: MarketIntelligencePayload;
  MarketInsight: MarketInsightPayload;

  // Recommendations (via ScraperHub)
  RecommendationsCompleted: RecommendationUpdatePayload;
  RecommendationUpdate: RecommendationUpdatePayload;

  // Adaptive learning
  AdaptiveLearningCompleted: AdaptiveLearningPayload;
  AdaptiveLearningUpdate: AdaptiveLearningPayload;
  AdaptiveLearningEvent: AdaptiveLearningEventPayload;
  AdaptiveLearningConfigurationUpdated: AdaptiveLearningConfigurationPayload;
  AdaptiveLearningConfigurationReset: AdaptiveLearningConfigurationPayload;
  LearningRulesOptimized: AdaptiveLearningPayload;
  QualityPrediction: QualityPredictionPayload;

  // LLM
  // LlmRequestLog + LlmRouterStatus moved to the LlmActivityHub event surface
  // (LlmActivityEventMap in llmActivityHub.ts). Server-metrics + config-change
  // and health-updated remain on ScraperHub.
  LlmServerMetricsUpdate: LlmServerMetricsUpdatePayload;
  LlmServersConfigChanged: LlmServersConfigChangedPayload;
  LlmServerHealthUpdated: LlmServerHealthUpdatedPayload;

  // Managed LLM runtime
  ManagedInstanceStatusChanged: ManagedInstanceStatusChangedPayload;
  ManagedInstanceLogLine: ManagedInstanceLogLinePayload;
  ManagedInstanceStatsUpdate: ManagedInstanceStatsUpdatePayload;
  ManagedInstanceDeleted: ManagedInstanceDeletedPayload;
  ModelDownloadProgress: ModelDownloadProgressPayload;
  ModelDownloadCompleted: ModelDownloadCompletedPayload;
  ModelDownloadFailed: ModelDownloadFailedPayload;
  ModelFileDeleted: ModelFileDeletedPayload;

  // Engine capacity / probes
  EngineCapacityUpdated: EngineCapacityUpdatedPayload;
  EngineProbeStarted: EngineProbePayload;
  EngineProbeProgress: EngineProbePayload;
  EngineProbeCompleted: EngineProbePayload;

  // Worker
  WorkerStatusUpdate: WorkerStatusUpdatePayload;
  PythonServiceLog: PythonServiceLogPayload;

  // Service communication & diagnostics
  ServiceCommunicationStatus: ServiceCommunicationStatusPayload;
  ServiceDiagnostics: ServiceDiagnosticsPayload;
  ServiceHealthUpdate: ServiceHealthUpdatePayload;
  ApiCommunicationFailure: ApiCommunicationFailurePayload;
  SystemMetricsUpdate: SystemMetricsUpdatePayload;
  SystemAlert: SystemAlertPayload;
  MaintenanceCompleted: MaintenanceCompletedPayload;
  BatchJobUpdate: BatchJobUpdatePayload;
  RetryAttempt: RetryAttemptPayload;
  CircuitBreakerUpdate: CircuitBreakerUpdatePayload;
  LargePayloadStatus: LargePayloadStatusPayload;
  PayloadCompressionStatus: PayloadCompressionStatusPayload;
  SerializationError: SerializationErrorPayload;
  AuthenticationStatus: AuthenticationStatusPayload;

  // Clustering
  BoatClusteringStarted: BoatClusteringStartedPayload;
  NewClusterDiscovered: NewClusterDiscoveredPayload;
  ClusteringResults: ClusteringResultsPayload;

  // Fixture promotion (broadcast via ScraperHub)
  FixturePromotionQueued: FixturePromotionPayload;
  FixturePromotionComplete: FixturePromotionPayload;
  FixturePromotionInvalidated: FixturePromotionPayload;

  // AI analysis (per-listing)
  AIAnalysisStarted: AIAnalysisStartedPayload;
  AIAnalysisComponentStarted: AIAnalysisComponentLifecyclePayload;
  AIAnalysisComponentCompleted: AIAnalysisComponentLifecyclePayload;
  AIAnalysisComponentFailed: AIAnalysisComponentFailedPayload;
  AIAnalysisCompleted: AIAnalysisCompletedPayload;
}
