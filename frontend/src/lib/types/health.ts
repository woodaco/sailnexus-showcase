// Health type definitions for system health monitoring
// These match the C# DTOs from the backend

/**
 * Overall system health status
 */
export interface SystemHealthDto {
  status: HealthStatus;
  timestamp: string;
  uptime: number;
  uptimeFormatted: string;
  version: string;
  environment: string;
  components: HealthComponentDto[];
  metrics: SystemHealthMetrics;
  alerts: HealthAlert[];
  lastCheckTime: string;
  nextScheduledCheck?: string;
}

export type HealthStatus = 'healthy' | 'degraded' | 'unhealthy' | 'unknown';

export interface SystemHealthMetrics {
  cpuUsage: number;
  memoryUsage: number;
  diskUsage: number;
  activeConnections: number;
  requestsPerMinute: number;
  averageResponseTime: number;
  errorRate: number;
}

export interface HealthAlert {
  id: number;
  component: string;
  severity: 'info' | 'warning' | 'error' | 'critical';
  message: string;
  timestamp: string;
  isResolved: boolean;
  resolvedAt?: string;
}

/**
 * Individual health component status
 */
export interface HealthComponentDto {
  name: string;
  status: HealthStatus;
  description?: string;
  lastChecked: string;
  responseTime?: number;
  errorMessage?: string;
  details?: Record<string, unknown>;
  dependencies?: HealthComponentDependency[];
  metrics?: ComponentMetrics;
}

export interface HealthComponentDependency {
  name: string;
  status: HealthStatus;
  required: boolean;
}

export interface ComponentMetrics {
  uptime: number;
  successRate: number;
  averageResponseTime: number;
  errorCount: number;
  lastError?: string;
  lastErrorTime?: string;
}

/**
 * LLM health status
 */
export interface LlmHealthStatus {
  isAvailable: boolean;
  /** Backend sends isHealthy from C# LlmHealthStatus.IsHealthy */
  isHealthy?: boolean;
  status: string;
  endpoint: string;
  lastChecked: string;
  responseTime?: number;
  models: LlmModelInfo[];
  activeModel?: string;
  /** Backend sends configuredModel from C# LlmHealthStatus.ConfiguredModel */
  configuredModel?: string;
  version?: string;
  errorMessage?: string;
  capabilities: LlmCapabilities;
  /** Backend sends metadata with server details */
  metadata?: Record<string, string>;
}

export interface LlmModelInfo {
  name: string;
  size: string;
  modifiedAt: string;
  digest: string;
  isLoaded: boolean;
  parameters?: string;
  quantization?: string;
}

export interface LlmCapabilities {
  textGeneration: boolean;
  embeddings: boolean;
  vision: boolean;
  chat: boolean;
  maxContextLength: number;
}

/**
 * Scraper health status
 */
export interface ScraperHealthStatus {
  status: HealthStatus;
  totalScrapers: number;
  healthyScrapers: number;
  degradedScrapers: number;
  unhealthyScrapers: number;
  lastChecked: string;
  scraperStatuses: IndividualScraperHealth[];
  recentErrors: ScraperHealthError[];
  overallSuccessRate: number;
}

export interface IndividualScraperHealth {
  scraperId: number;
  scraperName: string;
  status: HealthStatus;
  lastRun?: string;
  lastSuccess?: string;
  lastError?: string;
  successRate: number;
  averageRunTime: number;
  consecutiveFailures: number;
  isStuck: boolean;
  errorMessage?: string;
}

export interface ScraperHealthError {
  scraperId: number;
  scraperName: string;
  errorType: string;
  message: string;
  timestamp: string;
  runId?: number;
}

/**
 * Database health status
 */
export interface DatabaseHealthDto {
  status: HealthStatus;
  connectionString: string;
  responseTime: number;
  lastChecked: string;
  tablesCount: number;
  recordsCount: number;
  databaseSize: string;
  isConnected: boolean;
  errorMessage?: string;
  migrations: MigrationInfo[];
  performance: DatabasePerformanceMetrics;
}

export interface MigrationInfo {
  migrationId: string;
  name: string;
  appliedAt: string;
  status: 'applied' | 'pending' | 'failed';
}

export interface DatabasePerformanceMetrics {
  queryResponseTime: number;
  connectionPoolSize: number;
  activeConnections: number;
  queryRate: number;
  slowQueries: number;
  deadlocks: number;
}

/**
 * Python scraper service health
 */
export interface PythonServiceHealthDto {
  status: HealthStatus;
  endpoint: string;
  isAvailable: boolean;
  lastChecked: string;
  responseTime?: number;
  version?: string;
  errorMessage?: string;
  workers: WorkerHealthInfo[];
  activeJobs: number;
  queuedJobs: number;
  completedJobs: number;
  failedJobs: number;
}

export interface WorkerHealthInfo {
  workerId: string;
  status: 'idle' | 'busy' | 'error';
  currentJob?: string;
  lastActivity: string;
  jobsCompleted: number;
  errorCount: number;
}

/**
 * External service health (FlareSolverr, Qdrant, etc.)
 */
export interface ExternalServiceHealthDto {
  serviceName: string;
  status: HealthStatus;
  endpoint: string;
  isAvailable: boolean;
  lastChecked: string;
  responseTime?: number;
  version?: string;
  errorMessage?: string;
  capabilities?: Record<string, boolean>;
}
