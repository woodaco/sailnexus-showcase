// SignalR Hub Method Interfaces and Types
// This file defines all hub methods and their signatures for type safety

import type {
  ScheduledJob,
  ScheduleConflict,
  JobStatusUpdate,
  ConflictNotification
} from './scheduling';

// PAYLOAD INTERFACES

// Scraper Event Payloads
export interface ScraperStatusPayload {
  scraperId: number;
  scraperName: string;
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
}

export interface ScraperLogEntryPayload {
  runId: number;
  scraperId: number;
  level: 'debug' | 'info' | 'warning' | 'error';
  message: string;
  timestamp: string;
  details?: Record<string, unknown>;
}

export interface ScraperDataSummaryPayload {
  runId: number;
  scraperId: number;
  itemsFound: number;
  itemsProcessed: number;
  itemsAdded: number;
  itemsUpdated: number;
  itemsSkipped: number;
  itemsErrored: number;
  duration: number;
}

// Worker Payloads
export interface WorkerMetricsPayload {
  workerId: string;
  scraperId: number;
  cpuUsage: number;
  memoryUsage: number;
  itemsPerMinute: number;
  errorRate: number;
  timestamp: string;
}

export interface WorkerStatsPayload {
  totalWorkers: number;
  activeWorkers: number;
  idleWorkers: number;
  erroredWorkers: number;
  totalItemsProcessed: number;
  averageSuccessRate: number;
}

// System Health Payloads
export interface SystemHealthPayload {
  overallStatus: string;
  components: ComponentHealthPayload[];
  timestamp: string;
  warnings: string[];
}

export interface ComponentHealthPayload {
  name: string;
  status: string;
  responseTime?: number;
  message?: string;
}

// Heartbeat Payload
export interface HeartbeatPayload {
  scraperId: number;
  runId?: number;
  status: string;
  itemsProcessed: number;
  lastActivity: string;
  isStuck: boolean;
}

// Reset/Alert Payloads
export interface ScraperAlertPayload {
  scraperId: number;
  alertType: string;
  severity: string;
  message: string;
  timestamp: string;
  details?: Record<string, unknown>;
}

export interface ScraperResetPayload {
  scraperId: number;
  resetType: string;
  reason: string;
  timestamp: string;
  previousState?: string;
}

// Notification Payloads
export interface NotificationPayload {
  id: number;
  type: string;
  title: string;
  message: string;
  severity: string;
  timestamp: string;
  actionUrl?: string;
  data?: Record<string, unknown>;
}

export interface PriceAlertPayload {
  id: number;
  boatId: number;
  boatTitle: string;
  previousPrice: number;
  newPrice: number;
  changePercent: number;
  alertType: string;
  timestamp: string;
}

// Price Update Payloads
export interface PriceUpdatePayload {
  listingId: number;
  previousPrice: number;
  newPrice: number;
  changePercent: number;
  timestamp: string;
}

export interface NewListingPayload {
  listingId: number;
  title: string;
  make?: string;
  model?: string;
  price: number;
  location?: string;
  source: string;
  timestamp: string;
}

export interface MarketTrendPayload {
  category: string;
  trendType: string;
  changePercent: number;
  averagePrice: number;
  listingCount: number;
  timestamp: string;
  insights?: string[];
}

// Scheduling Payloads
export interface JobStatusPayload {
  jobId: number;
  status: string;
  progress?: number;
  message?: string;
  timestamp: string;
}

export interface ConflictPayload {
  conflictId: number;
  jobId: number;
  conflictingJobId: number;
  type: string;
  severity: string;
  message: string;
}

export interface ScheduleOptimizationPayload {
  optimizedJobs: number;
  improvementScore: number;
  timestamp: string;
  suggestions?: string[];
}

export interface ScheduleUpdatePayload {
  updateType: string;
  data: ScheduledJob | ScheduleConflict | Record<string, unknown>;
  timestamp: string;
}

export interface AnalyticsPayload {
  totalJobs: number;
  activeJobs: number;
  completedJobs: number;
  failedJobs: number;
  averageExecutionTime: number;
  successRate: number;
  timestamp: string;
}

export interface DashboardPayload {
  stats: AnalyticsPayload;
  recentJobs: ScheduledJob[];
  activeConflicts: ConflictNotification[];
  systemHealth: SystemHealthPayload;
}

// Semantic Intelligence Payloads
export interface SemanticAnalysisPayload {
  analysisId: string;
  status: string;
  progress?: number;
  message?: string;
  timestamp: string;
}

export interface SemanticAnalysisResultPayload {
  analysisId: string;
  clustersGenerated: number;
  insightsGenerated: number;
  processingTime: number;
  timestamp: string;
  summary?: string;
}

export interface SemanticProgressPayload {
  analysisId: string;
  stage: string;
  progress: number;
  itemsProcessed: number;
  totalItems: number;
  estimatedTimeRemaining?: number;
}

export interface SemanticErrorPayload {
  analysisId: string;
  errorType: string;
  message: string;
  timestamp: string;
  recoverable: boolean;
}

export interface MarketIntelligencePayload {
  analysisId: string;
  insights: MarketInsightPayload[];
  trends: MarketTrendPayload[];
  timestamp: string;
}

export interface MarketInsightPayload {
  type: string;
  title: string;
  description: string;
  confidence: number;
  relatedListings?: number[];
}

export interface RecommendationsPayload {
  userId?: string;
  recommendations: RecommendationItemPayload[];
  generatedAt: string;
  expiresAt?: string;
}

export interface RecommendationItemPayload {
  boatId: number;
  score: number;
  reason: string;
  matchFactors: string[];
}

export interface LearningAdaptationPayload {
  adaptationId: string;
  adaptationType: string;
  parametersAdjusted: string[];
  improvementPercent: number;
  timestamp: string;
}

export interface SystemLearningPayload {
  learningEventType: string;
  dataPointsProcessed: number;
  modelAccuracy: number;
  lastUpdated: string;
}

export interface SemanticHealthPayload {
  status: string;
  activeAnalyses: number;
  queuedAnalyses: number;
  errorCount: number;
  lastSuccessfulAnalysis?: string;
}

export interface ClusteringResultsPayload {
  analysisId: string;
  clusters: ClusterPayload[];
  totalItems: number;
  outliers: number;
}

export interface ClusterPayload {
  clusterId: string;
  name: string;
  itemCount: number;
  centroid: Record<string, number>;
  characteristics: string[];
}

export interface SemanticInsightsPayload {
  insights: SemanticInsightPayload[];
  generatedAt: string;
}

export interface SemanticInsightPayload {
  type: string;
  title: string;
  description: string;
  confidence: number;
  actionable: boolean;
  suggestedActions?: string[];
}

export interface AnomalyPayload {
  anomalyId: string;
  type: string;
  severity: string;
  affectedItems: number[];
  description: string;
  detectedAt: string;
}

export interface SemanticPerformancePayload {
  analysesPerHour: number;
  averageProcessingTime: number;
  cacheHitRate: number;
  modelLatency: number;
  timestamp: string;
}

export interface SemanticQueuePayload {
  queuedItems: number;
  processingItems: number;
  estimatedWaitTime: number;
  priorityItems: number;
}

export interface BatchProcessingPayload {
  batchId: string;
  itemsProcessed: number;
  successCount: number;
  errorCount: number;
  processingTime: number;
  results?: Record<string, unknown>[];
}

// Service Communication Payloads
export interface ServiceStatusPayload {
  serviceName: string;
  status: string;
  responseTime?: number;
  lastCheck: string;
  errorMessage?: string;
}

export interface ServiceHealthPayload {
  serviceName: string;
  isHealthy: boolean;
  status: string;
  responseTime: number;
  lastSuccessfulCall?: string;
  failureCount: number;
}

export interface ApiFailurePayload {
  endpoint: string;
  method: string;
  statusCode?: number;
  errorMessage: string;
  timestamp: string;
  retryable: boolean;
}

export interface CircuitBreakerPayload {
  serviceName: string;
  state: 'closed' | 'open' | 'half-open';
  failureCount: number;
  lastFailure?: string;
  resetTime?: string;
}

export interface RetryPayload {
  operation: string;
  attemptNumber: number;
  maxAttempts: number;
  delay: number;
  error: string;
  timestamp: string;
}

export interface CompressionPayload {
  originalSize: number;
  compressedSize: number;
  compressionRatio: number;
  algorithm: string;
  timestamp: string;
}

export interface AuthenticationStatusPayload {
  serviceName: string;
  isAuthenticated: boolean;
  tokenExpiresAt?: string;
  lastRefresh?: string;
  errorMessage?: string;
}

export interface SerializationErrorPayload {
  operation: string;
  dataType: string;
  errorMessage: string;
  timestamp: string;
  payload?: string;
}

export interface LargePayloadPayload {
  operation: string;
  payloadSize: number;
  chunked: boolean;
  chunksTotal?: number;
  chunksTransferred?: number;
  timestamp: string;
}

export interface ServiceDiagnosticsPayload {
  serviceName: string;
  uptime: number;
  requestsHandled: number;
  averageResponseTime: number;
  errorRate: number;
  memoryUsage: number;
  cpuUsage: number;
}

// Python Service Payloads
export interface PythonScraperStartPayload {
  scraperId: string;
  configName: string;
  targetUrl: string;
  startedAt: string;
}

export interface PythonScraperCompletePayload {
  scraperId: string;
  itemsProcessed: number;
  itemsAdded: number;
  itemsUpdated: number;
  duration: number;
  success: boolean;
  errorMessage?: string;
}

export interface PythonScraperErrorPayload {
  scraperId: string;
  errorType: string;
  message: string;
  stackTrace?: string;
  timestamp: string;
  recoverable: boolean;
}

export interface PythonServiceEventPayload {
  action: string;
  status: string;
  details: Record<string, unknown>;
  timestamp: string;
}

export interface PythonServiceLogPayload {
  level: 'DEBUG' | 'INFO' | 'WARNING' | 'ERROR' | 'CRITICAL';
  message: string;
  timestamp: string;
  module?: string;
  context?: Record<string, unknown>;
}

// Recommendation Hub Payloads
export interface PersonalizedRecommendationsPayload {
  userId: string;
  recommendations: RecommendationItemPayload[];
  generatedAt: string;
  algorithm: string;
}

export interface MarketTrendsUpdatePayload {
  trends: MarketTrendPayload[];
  generatedAt: string;
  period: string;
}

export interface DealQualityPayload {
  boatId: number;
  dealScore: number;
  marketValue: number;
  listingPrice: number;
  discount: number;
  quality: 'excellent' | 'good' | 'fair' | 'poor';
  factors: string[];
}

export interface SeasonalInsightsPayload {
  season: string;
  insights: SemanticInsightPayload[];
  recommendations: string[];
  priceProjections: Record<string, number>;
}

export interface SimilarBoatsPayload {
  originalBoatId: number;
  similarBoats: SimilarBoatPayload[];
  timestamp: string;
}

export interface SimilarBoatPayload {
  boatId: number;
  title: string;
  similarityScore: number;
  price: number;
  matchingFeatures: string[];
}

export interface TrendingBoatsPayload {
  boats: TrendingBoatPayload[];
  period: string;
  generatedAt: string;
}

export interface TrendingBoatPayload {
  boatId: number;
  title: string;
  viewCount: number;
  favoriteCount: number;
  trendScore: number;
}

// Generic Event Payloads
export interface GenericEventPayload {
  eventType: string;
  data: Record<string, unknown>;
  timestamp: string;
}

// SCRAPER HUB INTERFACES

export interface ScraperHubMethods {
  // Status updates
  SendScraperStatusUpdate(scraperId: string, status: string, details?: ScraperStatusPayload): Promise<void>;
  SendScraperProgress(scraperId: string, progress: ScraperProgressPayload): Promise<void>;
  SendScraperLog(scraperId: string, logEntry: ScraperLogEntryPayload): Promise<void>;
  SendScraperData(scraperId: string, dataSummary: ScraperDataSummaryPayload): Promise<void>;

  // Group management
  JoinMonitoringGroup(): Promise<void>;
  LeaveMonitoringGroup(): Promise<void>;
  JoinSemanticMonitoring(): Promise<void>;
  LeaveSemanticMonitoring(): Promise<void>;
  JoinMarketIntelligence(): Promise<void>;
  LeaveMarketIntelligence(): Promise<void>;
  JoinServiceMonitoring(): Promise<void>;
  LeaveServiceMonitoring(): Promise<void>;

  // Python service methods
  LogPythonScraperStarted(scraperId: string, details: PythonScraperStartPayload): Promise<void>;
  LogPythonScraperCompleted(scraperId: string, result: PythonScraperCompletePayload): Promise<void>;
  LogPythonScraperError(scraperId: string, error: PythonScraperErrorPayload): Promise<void>;
  LogPythonServiceEvent(action: string, details: PythonServiceEventPayload): Promise<void>;

  // Real-time monitoring
  SendScrapingProgress(progressData: ScraperProgressPayload): Promise<void>;
  SendSystemMetricsUpdate(metricsData: SystemMetricsPayload): Promise<void>;
  SendWorkerStatusUpdate(workerData: WorkerMetricsPayload): Promise<void>;
  SendLiveStatsUpdate(statsData: WorkerStatsPayload): Promise<void>;
  SendScraperHeartbeat(scraperId: string, heartbeatData: HeartbeatPayload): Promise<void>;
  SendScraperStuckAlert(scraperId: string, alertData: ScraperAlertPayload): Promise<void>;
  SendScraperResetNotification(scraperId: string, resetData: ScraperResetPayload): Promise<void>;

  // Semantic intelligence
  SendSemanticAnalysisStarted(analysisId: string, analysisData: SemanticAnalysisPayload): Promise<void>;
  SendSemanticAnalysisCompleted(analysisId: string, analysisResult: SemanticAnalysisResultPayload): Promise<void>;
  SendSemanticAnalysisProgress(analysisId: string, progressData: SemanticProgressPayload): Promise<void>;
  SendSemanticAnalysisError(analysisId: string, errorData: SemanticErrorPayload): Promise<void>;
  SendMarketIntelligenceGenerated(analysisId: string, intelligenceData: MarketIntelligencePayload): Promise<void>;
  SendMarketIntelligenceUpdate(marketData: MarketIntelligencePayload): Promise<void>;
  SendRecommendationsUpdated(analysisId: string, recommendationsData: RecommendationsPayload): Promise<void>;
  SendPersonalizedRecommendations(userId: string, recommendationsData: PersonalizedRecommendationsPayload): Promise<void>;
  SendLearningAdaptationApplied(adaptationId: string, adaptationData: LearningAdaptationPayload): Promise<void>;
  SendSystemLearningUpdate(learningData: SystemLearningPayload): Promise<void>;
  SendSemanticSystemHealthUpdate(healthData: SemanticHealthPayload): Promise<void>;
  SendClusteringResults(analysisId: string, clusteringData: ClusteringResultsPayload): Promise<void>;
  SendSemanticInsights(insightsData: SemanticInsightsPayload): Promise<void>;
  SendAnomalyDetected(anomalyData: AnomalyPayload): Promise<void>;
  SendSemanticUpdateToGroup(groupName: string, eventName: string, data: GenericEventPayload): Promise<void>;
  SendSemanticPerformanceMetrics(metricsData: SemanticPerformancePayload): Promise<void>;
  SendSemanticQueueStatus(queueData: SemanticQueuePayload): Promise<void>;
  SendBatchProcessingComplete(batchId: string, batchResults: BatchProcessingPayload): Promise<void>;

  // Service communication
  SendServiceCommunicationStatus(statusData: ServiceStatusPayload): Promise<void>;
  SendServiceHealthUpdate(serviceName: string, healthData: ServiceHealthPayload): Promise<void>;
  SendApiCommunicationFailure(endpoint: string, errorData: ApiFailurePayload): Promise<void>;
  SendCircuitBreakerUpdate(serviceName: string, circuitBreakerStatus: CircuitBreakerPayload): Promise<void>;
  SendRetryAttempt(operation: string, retryData: RetryPayload): Promise<void>;
  SendPayloadCompressionStatus(compressionData: CompressionPayload): Promise<void>;
  SendAuthenticationStatus(serviceName: string, authData: AuthenticationStatusPayload): Promise<void>;
  SendSerializationError(operation: string, errorData: SerializationErrorPayload): Promise<void>;
  SendLargePayloadStatus(payloadData: LargePayloadPayload): Promise<void>;
  SendServiceDiagnostics(serviceName: string, diagnosticsData: ServiceDiagnosticsPayload): Promise<void>;
  SendServiceCommunicationUpdateToMonitors(eventName: string, data: GenericEventPayload): Promise<void>;
}

// System Metrics Payload (for SendSystemMetricsUpdate)
export interface SystemMetricsPayload {
  cpuUsage: number;
  memoryUsage: number;
  diskUsage: number;
  networkIn: number;
  networkOut: number;
  activeConnections: number;
  requestsPerSecond: number;
  timestamp: string;
}

export interface ScraperHubEvents {
  // Status events
  ReceiveScraperStatusUpdate: (scraperId: string, status: string, details?: ScraperStatusPayload) => void;
  ReceiveScraperProgress: (scraperId: string, progress: ScraperProgressPayload) => void;
  ReceiveScraperLog: (scraperId: string, logEntry: ScraperLogEntryPayload) => void;
  ReceiveScraperData: (scraperId: string, dataSummary: ScraperDataSummaryPayload) => void;
  ReceiveScraperRunComplete: (scraperId: string, result: PythonScraperCompletePayload) => void;

  // Python service events
  ScrapingStarted: (data: PythonScraperStartPayload) => void;
  ScrapingCompleted: (data: PythonScraperCompletePayload) => void;
  ScrapingProgress: (data: ScraperProgressPayload) => void;
  ScrapingError: (data: PythonScraperErrorPayload) => void;
  PythonServiceLog: (logEntry: PythonServiceLogPayload) => void;
  WorkerStatusUpdate: (workerStatus: WorkerMetricsPayload) => void;

  // Semantic intelligence events
  SemanticAnalysisStarted: (data: SemanticAnalysisPayload) => void;
  SemanticAnalysisProgress: (data: SemanticProgressPayload) => void;
  SemanticAnalysisCompleted: (data: SemanticAnalysisResultPayload) => void;
  SemanticAnalysisFailed: (data: SemanticErrorPayload) => void;
  MarketIntelligenceGenerated: (data: MarketIntelligencePayload) => void;
  MarketTrendDetected: (data: MarketTrendPayload) => void;
  RecommendationsUpdated: (data: RecommendationsPayload) => void;
  LearningEventOccurred: (data: LearningAdaptationPayload) => void;
  LearningOptimizationCompleted: (data: SystemLearningPayload) => void;
  InsightGenerated: (data: SemanticInsightPayload) => void;
  SemanticSystemHealthUpdate: (data: SemanticHealthPayload) => void;

  // General events
  scrapingstarted: (scraperId: string) => void;
  scrapingcompleted: (scraperId: string, result: PythonScraperCompletePayload) => void;
  ReceiveNewBoatListing: (boat: NewBoatListingEvent) => void;
  StaleRunsCleanedUp: (event: StaleRunsCleanedUpEvent) => void;
}

// NOTIFICATION HUB INTERFACES

export interface NotificationHubMethods {
  JoinUserGroup(userId: string): Promise<void>;
  LeaveUserGroup(userId: string): Promise<void>;
  JoinAdminGroup(): Promise<void>;
  LeaveAdminGroup(): Promise<void>;
  SubscribeToScraper(scraperId: number): Promise<void>;
  UnsubscribeFromScraper(scraperId: number): Promise<void>;
  UpdateNotificationPreferences(preferences: string): Promise<void>;
}

export interface NotificationHubEvents {
  ReceiveNotification: (notification: NotificationPayload) => void;
  ReceivePriceAlert: (alert: PriceAlertPayload) => void;
  NotificationRead: (notificationId: number) => void;
  AllNotificationsRead: () => void;
  PreferencesUpdated: (preferences: string) => void;
}

// PRICE UPDATE HUB INTERFACES

export interface PriceUpdateHubMethods {
  JoinBoatGroup(boatId: number): Promise<void>;
  LeaveBoatGroup(boatId: number): Promise<void>;
  JoinMarketCategoryGroup(category: string): Promise<void>;
  LeaveMarketCategoryGroup(category: string): Promise<void>;
}

export interface PriceUpdateHubEvents {
  ReceivePriceUpdate: (update: PriceUpdateEvent) => void;
  ReceiveMarketTrendUpdate: (trendUpdate: MarketTrendPayload) => void;
}

// RECOMMENDATION HUB INTERFACES

export interface RecommendationHubMethods {
  RequestRecommendationsRefresh(request: RecommendationRefreshRequest): Promise<void>;
  TrackInteraction(boatId: number, interactionType: string, details?: string): Promise<void>;
  GetTrendingBoats(count?: number): Promise<void>;
  MonitorDealQuality(boatId: number): Promise<void>;
  StopMonitoringDealQuality(boatId: number): Promise<void>;
}

export interface RecommendationRefreshRequest {
  userId: string;
  forceRefresh: boolean;
  categories?: string[];
}

export interface RecommendationHubEvents {
  PersonalizedRecommendations: (recommendations: PersonalizedRecommendationsPayload) => void;
  MarketTrendsUpdate: (trends: MarketTrendsUpdatePayload) => void;
  NewRecommendationsAvailable: (data: { count: number; message: string; timestamp: string }) => void;
  RecommendationScoreUpdate: (data: { boatId: number; newScore: number; reason: string; timestamp: string }) => void;
  DealQualityUpdate: (data: { boatId: number; dealQuality: DealQualityPayload; timestamp: string }) => void;
  SeasonalInsightsUpdate: (insights: SeasonalInsightsPayload) => void;
  SimilarBoatsFound: (data: { originalBoatId: number; similarBoats: SimilarBoatPayload[]; count: number; timestamp: string }) => void;
  RecommendationError: (error: { error: string; timestamp: string }) => void;
  InteractionTracked: (data: { boatId: number; interactionType: string; timestamp: string }) => void;
  TrendingBoatsUpdate: (trendingBoats: TrendingBoatsPayload) => void;
}

// SCHEDULING HUB INTERFACES

export interface SchedulingHubMethods {
  JoinJobGroup(jobId: number): Promise<void>;
  LeaveJobGroup(jobId: number): Promise<void>;
  JoinUserScheduleGroup(userId: number): Promise<void>;
  LeaveUserScheduleGroup(userId: number): Promise<void>;
}

export interface SchedulingHubEvents {
  JobStatusChanged: (statusUpdate: JobStatusUpdate) => void;
  JobExecutionStarted: (data: { JobId: number; ExecutionId: number; Timestamp: string }) => void;
  JobExecutionCompleted: (data: { JobId: number; ExecutionId: number; Success: boolean; Result?: string; Timestamp: string }) => void;
  ConflictDetected: (conflict: ConflictNotification) => void;
  ConflictResolved: (data: { ConflictId: number; ResolutionMethod: string; Timestamp: string }) => void;
  ScheduleOptimized: (data: ScheduleOptimizationPayload) => void;
  ScheduleUpdate: (data: ScheduleUpdatePayload) => void;
  SystemAlert: (alert: SystemAlertPayload) => void;
  JobCreated: (job: ScheduledJob) => void;
  JobUpdated: (job: ScheduledJob) => void;
  JobDeleted: (jobId: number) => void;
  AnalyticsUpdated: (analytics: AnalyticsPayload) => void;
  DashboardUpdated: (dashboard: DashboardPayload) => void;
}

export interface SystemAlertPayload {
  alertId: string;
  type: string;
  severity: 'info' | 'warning' | 'error' | 'critical';
  title: string;
  message: string;
  timestamp: string;
  actionRequired: boolean;
  dismissable: boolean;
}

// COMBINED SIGNALR SERVICE TYPES

export interface SignalRHubConnections {
  scraperHub: ScraperHubMethods & ScraperHubEvents;
  notificationHub: NotificationHubMethods & NotificationHubEvents;
  priceUpdateHub: PriceUpdateHubMethods & PriceUpdateHubEvents;
  recommendationHub: RecommendationHubMethods & RecommendationHubEvents;
  schedulingHub: SchedulingHubMethods & SchedulingHubEvents;
}

export interface ConnectionState {
  status: 'connected' | 'disconnected' | 'reconnecting';
  lastConnected?: Date;
  lastDisconnected?: Date;
  reconnectAttempts: number;
}

export interface SignalRServiceState {
  isStarted: boolean;
  isReconnecting: boolean;
  connections: {
    scraper: ConnectionState;
    notification: ConnectionState;
    priceUpdate: ConnectionState;
    recommendation: ConnectionState;
    scheduling: ConnectionState;
  };
}

// NEW BOAT LISTING EVENT TYPES

/** Data sent when a new boat listing is scraped and saved */
export interface NewBoatListingEvent {
  [key: string]: unknown;
  Id: number;
  Title: string;
  Make?: string;
  Model?: string;
  Year?: number;
  Price: number;
  LengthOverall?: number;
  City?: string;
  State?: string;
  Country?: string;
  MainImageUrl?: string;
  Source: string;
  SourceUrl: string;
  DealScore?: number;
  LastUpdatedDate: string;
  FirstSeenDate: string;
}

/** Data sent when a price update is detected */
export interface PriceUpdateEvent {
  boatId: number;
  boatName: string;
  oldPrice: number;
  newPrice: number;
  priceChange: number;
  percentChange: number;
}

/** Data sent when stale runs are cleaned up */
export interface StaleRunsCleanedUpEvent {
  cleanedCount: number;
  timestamp: string;
  message: string;
  isForceCleanup?: boolean;
}

// SCRAPING PROGRESS TYPES

export interface ScrapingProgress {
  scraperId: string;
  stage: string;
  progress: number;
  current_url?: string;
  items_processed?: number;
  total_items?: number;
  stage_progress?: number;
  estimated_completion?: string;
  error_count?: number;
  warnings?: string[];
}

export interface ScrapingStatus {
  scraperId: string;
  status: 'started' | 'completed' | 'failed' | 'blocked' | 'Running' | 'Success' | 'Failed';
  details?: {
    config_name?: string;
    target_url?: string;
    items_processed?: number;
    error?: string;
    block_type?: string;
  };
}

export interface ScrapingLogEntry {
  level: 'DEBUG' | 'INFO' | 'WARNING' | 'ERROR' | 'CRITICAL';
  message: string;
  timestamp: string;
  module?: string;
  context?: Record<string, unknown>;
}

export interface ScrapingDataSummary {
  data_count: number;
  data_type: string;
  quality_score?: number;
  extraction_method?: string;
  processing_time_ms?: number;
}

// SYSTEM HEALTH AND MONITORING

export interface SystemHealthData {
  isHealthy: boolean;
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  services: ServiceHealthStatus[];
  metrics: SystemMetrics;
  timestamp: string;
}

export interface ServiceHealthStatus {
  serviceName: string;
  status: 'Healthy' | 'Degraded' | 'Unhealthy';
  responseTime?: number;
  lastCheck: string;
  issues?: string[];
}

export interface SystemMetrics {
  cpuUsagePercent: number;
  memoryUsageMB: number;
  networkUsageKB: number;
  activeConnections: number;
  queueDepth: number;
  requestsPerSecond: number;
}

// ERROR HANDLING TYPES

export interface SignalRError {
  hubName: string;
  method?: string;
  error: Error;
  timestamp: Date;
  context?: Record<string, unknown>;
}

export interface ConnectionError extends SignalRError {
  connectionId?: string;
  reconnectAttempt: number;
  isReconnecting: boolean;
}

// EVENT HANDLER TYPES

export type SignalREventHandler<T = unknown> = (data: T) => void | Promise<void>;
export type SignalRErrorHandler = (error: SignalRError) => void | Promise<void>;
export type ConnectionEventHandler = (connectionId?: string) => void | Promise<void>;

// CONFIGURATION TYPES

export interface SignalRConfig {
  apiUrl: string;
  hubPaths: {
    scraperHub: string;
    notificationHub: string;
    priceUpdateHub: string;
    recommendationHub: string;
    schedulingHub: string;
  };
  options: {
    reconnectPolicy: {
      retryDelays: number[];
      maxRetries: number;
    };
    timeouts: {
      handshake: number;
      keepAlive: number;
      clientTimeout: number;
    };
    logging: {
      logLevel: 'Trace' | 'Debug' | 'Information' | 'Warning' | 'Error' | 'Critical' | 'None';
      enableDetailedErrors: boolean;
    };
  };
}

// PYTHON SERVICE EVENT TYPES

/** Scraper status details from Python service */
export interface ScraperStatusDetails {
  scraperName?: string;
  config_name?: string;
  target_url?: string;
  items_processed?: number;
  error?: string;
  block_type?: string;
}

/** Python scraper started event */
export interface PythonScrapingStartedEvent {
  scraperId: number;
  runId?: number;
  scraperName?: string;
  targetUrl?: string;
  pythonService?: boolean;
}

/** Python scraper completed event */
export interface PythonScrapingCompletedEvent {
  scraperId: number;
  runId?: number;
  scraperName?: string;
  success: boolean;
  newListings?: number;
  updatedListings?: number;
  errors?: number;
  pythonService?: boolean;
}

/** Python scraper progress event */
export interface PythonScrapingProgressEvent {
  scraperId: number;
  runId?: number;
  scraperName?: string;
  stage?: string;
  itemsScraped?: number;
  currentUrl?: string;
  progress?: number;
  startTime?: string;
  pythonService?: boolean;
}

/** Python scraper error event */
export interface PythonScrapingErrorEvent {
  scraperId: number;
  runId?: number;
  scraperName?: string;
  error?: string;
  pythonService?: boolean;
}

/** Scraper status update event (from backend, camelCase wire shape). */
export interface ScrapingStatusUpdateEvent {
  scraperId?: number;
  runId?: number;
  status?: string;
  message?: string;
  scraperName?: string;
  itemsScraped?: number;
  currentUrl?: string;
  progress?: number;
}

/** Detailed scraper progress event for full visibility */
export interface DetailedScrapingProgressEvent {
  runId: number;
  scraperId: number;
  scraperName: string;
  timestamp: string;
  phase: string;
  subPhase?: string;
  phaseDisplayName?: string;
  subPhaseDisplayName?: string;
  progressPercentage?: number;
  phaseProgress?: number;
  itemsFound?: number;
  itemsProcessed?: number;
  itemsSuccessful?: number;
  itemsFailed?: number;
  currentUrl?: string;
  currentAction?: string;
  currentElement?: string;
  phaseElapsedMs?: number;
  estimatedRemainingMs?: number;
  totalElapsedMs?: number;
  averageQualityScore?: number;
  extractionConfidence?: number;
  pagesLoaded?: number;
  bytesDownloaded?: number;
  requestsMade?: number;
  errorsEncountered?: number;
  browserState?: BrowserStatePayload;
  discoveryStats?: DiscoveryStatsPayload;
  status?: string;
  pythonService?: boolean;
}

export interface BrowserStatePayload {
  currentUrl?: string;
  pageTitle?: string;
  isLoading: boolean;
  hasPopups: boolean;
  cookiesAccepted: boolean;
  scrollPosition: number;
  pageHeight: number;
}

export interface DiscoveryStatsPayload {
  totalUrlsDiscovered: number;
  sailboatUrlsIdentified: number;
  listingPagesFound: number;
  detailPagesFound: number;
  duplicatesAvoided: number;
  urlsProcessed: number;
  urlsRemaining: number;
  currentDepth: number;
  maxDepth: number;
}

/** Extraction capture created event */
export interface ExtractionCaptureCreatedEvent {
  success: boolean;
  sourceUrl?: string;
  qualityScore?: number;
}

/** Scraper run result event broadcast via SignalR (camelCase wire shape). */
export interface ScraperRunResultEvent {
  success: boolean;
  itemsFound?: number;
  itemsAdded?: number;
  itemsUpdated?: number;
  message?: string;
  runId?: number;
  duration?: number;
  newListings?: number;
  updatedListings?: number;
  errorCount?: number;
}

// SEMANTIC INTELLIGENCE EVENT TYPES

/** Semantic analysis started event */
export interface SemanticAnalysisStartedEvent {
  [key: string]: unknown;
  analysisId: string;
  scraperId?: number;
  analysisType?: string;
}

/** Semantic analysis progress event */
export interface SemanticAnalysisProgressEvent {
  analysisId: string;
  progress: number;
}

/** Semantic analysis completed event */
export interface SemanticAnalysisCompletedEvent {
  [key: string]: unknown;
  analysisId: string;
  success: boolean;
  clustersFound?: number;
  confidenceScore?: number;
  processingTimeMs?: number;
  errorMessage?: string;
}

/** Market intelligence generated event */
export interface MarketIntelligenceGeneratedEvent {
  [key: string]: unknown;
  intelligenceId: string;
  category?: string;
  trendsFound?: number;
  opportunitiesFound?: number;
}

/** Market trend detected event */
export interface MarketTrendDetectedEvent {
  [key: string]: unknown;
  category: string;
  trend: string;
  description?: string;
  strength?: number;
}

/** Recommendations updated event */
export interface RecommendationsUpdatedEvent {
  [key: string]: unknown;
  count?: number;
}

/** Learning event occurred */
export interface LearningEventOccurredEvent {
  [key: string]: unknown;
  description?: string;
  impact?: 'low' | 'medium' | 'high';
}

/** Learning optimization completed event */
export interface LearningOptimizationCompletedEvent {
  [key: string]: unknown;
  rulesOptimized?: number;
  performanceImprovement?: number;
}

/** Insight generated event */
export interface InsightGeneratedEvent {
  [key: string]: unknown;
  title?: string;
  description?: string;
  priority?: 'low' | 'medium' | 'high' | 'critical';
}

/** Semantic system health update event */
export interface SemanticSystemHealthUpdateEvent {
  isHealthy: boolean;
}

// LLM SERVICE EVENT TYPES

/** LLM request log event */
export interface LlmRequestLogEvent {
  log?: {
    success: boolean;
    model?: string;
    errorCode?: string;
  };
}

/** LLM server metrics update event */
export interface LlmServerMetricsUpdateEvent {
  serverId?: string;
  metrics?: Record<string, unknown>;
}

/** LLM servers config changed event */
export interface LlmServersConfigChangedEvent {
  servers?: Array<{
    id: string;
    url: string;
    isActive: boolean;
  }>;
}

// NOTIFICATION EVENT TYPES

/** In-app notification */
export interface InAppNotification {
  id: number | string;
  userId: string;
  type: string;
  severity: string;
  title: string;
  message: string;
  createdAt: string;
  isRead: boolean;
  readAt?: string;
  category?: string;
  icon?: string;
  actionUrl?: string;
  data?: Record<string, unknown>;
}

/** Price alert triggered event */
export interface PriceAlertTriggeredEvent {
  [key: string]: unknown;
  alertName?: string;
  name?: string;
  matchingBoatCount?: number;
  boatCount?: number;
  boatId?: number;
  message?: string;
  triggerReason?: string;
}

// SCHEDULE EVENT TYPES (ADDITIONAL)

/** Schedule optimization result */
export interface ScheduleOptimizationResultEvent {
  improvements?: {
    conflictsReduced?: number;
  };
}

/** Conflict resolved event */
export interface ConflictResolvedEvent {
  [key: string]: unknown;
  conflictId: number;
  resolutionMessage?: string;
}

// PYTHON SERVICE LOG TYPES

/** Python service log entry */
export interface PythonServiceLogPayload {
  level: 'DEBUG' | 'INFO' | 'WARNING' | 'ERROR' | 'CRITICAL';
  message: string;
  timestamp: string;
  scraperId?: number;
  runId?: number;
  module?: string;
  context?: Record<string, unknown>;
}

/** Scraper configuration reference (minimal) */
export interface ScraperConfigurationRef {
  id: number;
  name: string;
  status?: string;
}
