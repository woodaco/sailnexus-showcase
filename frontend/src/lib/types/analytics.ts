// Analytics type definitions for admin analytics dashboard
// These match the C# DTOs from the backend
//
// User-facing analytics store types (Pulse/Market/Deals/Near-Me tabs) are
// re-exported below from `$lib/stores/analytics/types` for convenience.

export type {
  PricePredictionSource,
  PricePredictionDto,
  PricePredictionModelCalibration,
  DealSummary,
  DealsResponse
} from '$lib/stores/analytics/types';

/**
 * Admin analytics — these mirror the backend DTOs in DTOs/Analytics/*.cs
 * field-for-field (camelCased by the JSON serializer). They are flat by
 * design: the store assigns response bodies directly with no mapping layer,
 * so any backend contract change surfaces as a compile error here instead
 * of silent undefined reads at runtime.
 */

/** Mirrors DTOs/Analytics/AdminAnalyticsOverview.cs. */
export interface AdminAnalyticsOverview {
  totalScrapers: number;
  activeScrapers: number;
  totalRuns: number;
  successfulRuns: number;
  successRate: number;
  totalItemsToday: number;
  itemsThisWeek: number;
  recentErrors: number;
  totalListings: number;
  newListingsToday: number;
  /** Backend vocabulary: good | degraded | warning | error | critical | unknown. */
  systemHealth: string;
  /** Success rate of runs in the last 24 h, percent. */
  uptime: number;
  dataQualityScore: number;
  totalItemsProcessed: number;
  /** Average completed-run duration in seconds (all time). */
  avgResponseTimeSeconds: number;
  runningScrapers: number;
  itemsYesterday: number;
  successRateLastWeek: number;
  alertsLastHour: number;
}

/** Per-scraper stats — mirrors DTOs/Analytics/ScraperAnalyticsDto.cs. */
export interface ScraperAnalyticsDto {
  scraperConfigurationId: number;
  scraperName: string;
  /** "Active" | "Inactive". */
  status: string;
  /** Average run duration in seconds over the last 7 days. */
  responseTime: number;
  /** Average items found per run over the last 7 days. */
  throughput: number;
  errorRate: number;
  totalRuns: number;
  successfulRuns: number;
  failedRuns: number;
  totalItemsScraped: number;
  lastRun?: string | null;
  nextRun?: string | null;
}

/** Mirrors DTOs/Analytics/DataQualityIssueSummary.cs. */
export interface DataQualityIssueSummary {
  type: string;
  count: number;
  severity: 'low' | 'medium' | 'high';
  description: string;
}

/** Mirrors DTOs/Analytics/DataQualityAnalyticsDto.cs. */
export interface DataQualityAnalyticsDto {
  totalRecords: number;
  validRecords: number;
  incompleteRecords: number;
  duplicateRecords: number;
  overallScore: number;
  dataCompleteness: number;
  dataAccuracy: number;
  dataConsistency: number;
  /** Only categories with at least one affected record, largest first. */
  issues: DataQualityIssueSummary[];
}

/** Mirrors DTOs/Analytics/ScraperPerformance.cs. */
export interface ScraperPerformanceDto {
  scraperConfigurationId: number;
  name: string;
  /** Average run duration in seconds over the window. */
  responseTime: number;
  /** Items processed per run-hour over the window. */
  throughput: number;
  errorRate: number;
  /** excellent | good | needs_attention | poor. */
  status: string;
}

/** Mirrors DTOs/Analytics/PerformanceMetrics.cs. */
export interface PerformanceAnalyticsDto {
  /** Aggregation window for the run statistics, e.g. "7d". */
  period: string;
  averageRunSeconds: number;
  p95RunSeconds: number;
  p99RunSeconds: number;
  /** Items processed per run-hour over the window. */
  throughput: number;
  /** Percentage of runs in the window that failed. */
  errorRate: number;
  runsPerDay: number;
  /** Backend process CPU %, averaged over process lifetime. */
  systemLoad: number;
  /** Backend process working set as % of available memory. */
  memoryUsage: number;
  /** Highest used-space % across fixed drives. */
  diskUsage: number;
  /** Backend process uptime in seconds. */
  uptimeSeconds: number;
  scraperPerformance: ScraperPerformanceDto[];
}

/**
 * Live stats for real-time dashboard updates
 */
export interface LiveStatsDto {
  timestamp: string;
  activeScrapers: number;
  runningJobs: number;
  queuedJobs: number;
  itemsScrapedLastHour: number;
  errorsLastHour: number;
  averageResponseTime: number;
  systemLoad: number;
  memoryUsage: number;
  diskUsage: number;
  recentErrors: RecentErrorDto[];
  activeJobs: ActiveJobDto[];
}

export interface RecentErrorDto {
  timestamp: string;
  scraperId: number;
  scraperName: string;
  errorType: string;
  message: string;
}

export interface ActiveJobDto {
  jobId: number;
  scraperId: number;
  scraperName: string;
  status: string;
  progress: number;
  startTime: string;
  itemsScraped: number;
}

// ---------------------------------------------------------------------------
// System metrics snapshot — /api/admin/analytics/system/metrics
// Matches DTOs/Analytics/SystemMetrics/*.cs on the backend.
// ---------------------------------------------------------------------------

export type ContainerCategory = 'Application' | 'Infrastructure' | 'ManagedLlm' | 'Other';

export interface ContainerMetric {
  name: string;
  state: string;
  cpuPercent: number;
  memoryBytes: number;
  /** Null when the container has no explicit cgroup memory cap. */
  memoryLimitBytes?: number | null;
  memoryPercent: number;
  networkRxBytes: number;
  networkTxBytes: number;
  category: ContainerCategory;
  composeProject?: string | null;
  composeService?: string | null;
  /** True when this is the backend's own container — UI hides Stop/Restart. */
  isSelf: boolean;
}

export interface ContainerMetrics {
  available: boolean;
  items: ContainerMetric[];
  /** Compose project this backend is scoped to (e.g. "sailnexus", "sailnexus-e2e"). */
  scope?: string | null;
  /** When false, the dashboard hides Start/Stop/Restart buttons. */
  actionsEnabled: boolean;
}

export interface FailedJobSummary {
  jobId: string;
  method: string;
  failedAt?: string;
  exceptionType?: string;
  exceptionMessage?: string;
}

export interface HangfireMetrics {
  enqueued: number;
  scheduled: number;
  processing: number;
  succeeded: number;
  failed: number;
  recentFailures: FailedJobSummary[];
}

export interface RedisMetrics {
  usedMemoryBytes: number;
  connectedClients: number;
  uptimeSeconds: number;
}

export interface SqlMetrics {
  connectionCount: number;
  sessionCount: number;
  transactionsPerSecond: number;
  totalLogicalReads: number;
}

export interface ProcessMetrics {
  processCpuPercent: number;
  processMemoryBytes: number;
  gcHeapBytes: number;
  threadCount: number;
  uptimeSeconds: number;
}

export interface SystemMetricsSnapshot {
  collectedAt: string;
  containers?: ContainerMetrics | null;
  hangfire?: HangfireMetrics | null;
  redis?: RedisMetrics | null;
  sql?: SqlMetrics | null;
  process?: ProcessMetrics | null;
}
