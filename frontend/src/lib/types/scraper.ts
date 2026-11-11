// Hand-written supplement to the OpenAPI codegen output. Mirrors backend
// JSON shape (camelCase). The codegen at scripts/generate-frontend-types.sh
// targets src/lib/types/generated/ and does not own this file.
export interface ScraperConfiguration {
  // Core properties from backend model (camelCase to match JSON serialization)
  id: number;
  name: string;
  description: string;
  targetUrl: string;
  isActive: boolean;
  scheduleCron?: string;
  intervalMinutes: number;
  lastRun?: string;
  nextRun?: string;
  status: string;
  lastError?: string;
  successfulRuns: number;
  failedRuns: number;
  totalItemsScraped: number;
  intelligentScrapingEnabled: boolean;
  dataType: string;
  autoCreateBoatModels: boolean;
  scraperTemplateId?: number;
  timeZone?: string;
  createdAt: string;
  updatedAt: string;
  createdBy: string;
  updatedBy?: string;
  llmGeneratedTemplateId?: number;
  boatSpecsEnabled: boolean;
  specsTargetSites?: string;
  boatSpecsDataType?: string;

  // Strongly-typed Crawl4AI configuration - matches JsonPropertyName attributes in backend
  browserConfig: {
    headless: boolean;
    java_script_enabled: boolean;
    user_agent: string;
  } | null;

  config: {
    wait_until: string;
    page_timeout: number;
    simulate_user: boolean;
    magic: boolean;
    screenshot: boolean;
    exclude_external_links: boolean;
    excluded_tags: string[];
    extraction_strategy: {
      provider: string;
      model: string;
      base_url: string;
      instruction: string;
      temperature: number;
      schema?: Record<string, unknown> | ExtractionSchema;
    };
  } | null;

  discoveryConfig: {
    url_patterns: string[];
    exclude_patterns: string[];
    keywords: string[];
    content_query: string;
    max_depth: number;
    max_pages: number;
    max_listings_to_process: number;
    score_threshold: number;
    relevance_threshold: number;
    fallback_patterns: string[];
    strategy: string;
    include_external: boolean;
    scorer_weight: number;
    page_timeout: number;
    simulate_user: boolean;
    magic: boolean;
    word_count_threshold: number;
    bypass_cache: boolean;
    use_sitemap_fallback: boolean;
    use_adaptive_fallback: boolean;
    min_results_threshold: number;
    adaptive_query: string;
    adaptive_confidence: number;
    adaptive_strategy: string;
    adaptive_max_pages: number;
    adaptive_top_k: number;
    verbose: boolean;
  } | null;

  domainConfig: {
    name: string;
    target_data_types: string[];
    target_domains: string[];
    url_patterns: string[];
    keywords: string[];
    enhanced_data_type?: string;
    extraction_strategy?: Record<string, unknown>;
  } | null;

  extractionConfig: {
    css_selectors: Record<string, string>;
    xpath_selectors: Record<string, string>;
    content_areas: string[];
    exclude_areas: string[];
    data_array_key?: string;
    data_type_mappings: Record<string, string>;
    url_fields: string[];
  } | null;

  boatSpecsSchema?: Record<string, unknown> | ExtractionSchema;
  // Navigation properties from backend
  scraperRuns?: ScraperRun[];
}

export interface ScraperRun {
  id: number;
  scraperConfigurationId: number;
  scraperName: string;
  startTime: string;
  endTime?: string;
  status: string;
  itemsFound: number;
  itemsProcessed: number;
  itemsAdded: number;
  itemsUpdated: number;
  itemsSkipped: number;
  itemsErrored: number;
  errorMessage?: string;
  duration?: DurationDto;
  httpRequests: number;
  httpErrors: number;
  bytesDownloaded: number;
  averageResponseTime: number;
  errors: string[];
  logOutput?: string;
}

/**
 * Synchronous scraper-run result returned from /api/scrapers/{id}/run,
 * /api/scrapers/run-all, and /api/scrapers/runs/{runId}/replay. Matches
 * the C# ScraperRunResultDto (a summary, not a full ScraperRun).
 */
export interface ScraperRunResult {
  scraperConfigurationId: number;
  scraperName: string;
  success: boolean;
  itemsAdded: number;
  itemsUpdated: number;
  itemsErrored: number;
  duration: string; // C# TimeSpan -> ISO 8601 duration
  errorMessage?: string;
  errors: string[];
}

export interface ScraperTemplate {
  id: number;
  name: string;
  description: string;
  settings: string;
  isBuiltIn: boolean;
  createdAt: string;
  updatedAt: string;
}

// Scraper creation/update - must include all config fields the backend accepts
export interface CreateScraperRequest {
  name: string;
  description: string;
  targetUrl: string;
  isActive?: boolean;
  scheduleCron?: string;
  intervalMinutes?: number;
  browserConfig?: ScraperConfiguration['browserConfig'];
  config?: ScraperConfiguration['config'];
  discoveryConfig?: ScraperConfiguration['discoveryConfig'];
  domainConfig?: ScraperConfiguration['domainConfig'];
  extractionConfig?: ScraperConfiguration['extractionConfig'];
  intelligentScrapingEnabled?: boolean;
  dataType?: string;
  autoCreateBoatModels?: boolean;
  boatSpecsEnabled?: boolean;
  specsTargetSites?: string;
  boatSpecsSchema?: ScraperConfiguration['boatSpecsSchema'];
  boatSpecsDataType?: string;
}

export interface UpdateScraperRequest extends CreateScraperRequest {
  id: number;
}

export interface ScraperStatistics {
  scraperId?: number;
  scraperConfigurationId?: number;
  date?: string;
  totalRuns: number;
  successfulRuns: number;
  failedRuns: number;
  totalItemsScraped: number;
  totalItemsAdded?: number;
  totalItemsUpdated?: number;
  averageRunTime?: number | DurationDto;
  averageRunTimeSeconds?: number;
  averageSuccessRate?: number;
  successRate?: number;
  lastRunTime?: string;
  dailyBreakdown?: DailyStat[];
}

export interface BulkScraperOperationRequest {
  scraperConfigurationIds: number[];
  operation: 'start' | 'stop' | 'enable' | 'disable';
}

export interface ScraperPerformanceMetrics {
  scraperId: number;
  averageResponseTime: number;
  throughput: number;
  errorRate: number;
  uptime: number;
  lastRunDuration: number;
  itemsPerMinute: number;
}

export interface DataQualityMetrics {
  totalRecords: number;
  validRecords: number;
  invalidRecords: number;
  duplicateRecords: number;
  missingDataCount: number;
  qualityScore: number;
  lastUpdated: string;
  issuesByCategory: Record<string, number>;
}

export interface AuditLogEntry {
  id: number;
  userId: string;
  userName: string;
  action: string;
  entityType: string;
  entityId: string;
  oldValues?: string;
  newValues?: string;
  timestamp: string;
  ipAddress: string;
  userAgent: string;
}

// Dashboard and worker status interfaces
export interface DashboardMetrics {
  totalScrapers: number;
  activeScrapers: number;
  totalRuns: number;
  successRate: number;
  totalListingsFound: number;
  averageRunTime: number;
  recentErrors: number;
  lastRunTime?: string;
  
  // Extended metrics for UI compatibility
  totalItems?: number;
  avgResponseTime?: number;
  dataQuality?: number;
  systemHealth?: number;
  todayRuns?: number;
  weeklyGrowth?: number;
  errorCount?: number;
}

export interface DashboardActivity {
  recentRuns: Array<{
    id: number;
    scraperId: number;
    scraperName: string;
    status: string;
    startTime: string;
    endTime?: string;
    newListings: number;
    errorCount: number;
  }>;
  activeScrapers: number;
  totalRuns: number;
  successfulRuns: number;
  failedRuns: number;
}

// Pure LLM - Simplified worker status (no complex config needed)
export interface WorkerStatus {
  run_id: number;
  job_id: number;
  status: string;  // running, completed, failed
  start_time: string;
  end_time?: string;
  items_scraped: number;
  error_message?: string;
}

// Pure LLM - Response shows active scraping runs
export interface PythonWorkersResponse {
  active_runs: WorkerStatus[];
  total_runs: number;
  running_count: number;
}

// Duration DTO for run duration
export interface DurationDto {
  hours?: number;
  minutes?: number;
  seconds?: number;
  milliseconds?: number;
  totalMilliseconds?: number;
  totalSeconds?: number;
  totalMinutes?: number;
}

// Extraction Schema interfaces
export interface ExtractionSchema {
  type: string;
  properties: Record<string, SchemaProperty>;
  required?: string[];
}

export interface SchemaProperty {
  type: string;
  description?: string;
  enum?: string[];
  items?: SchemaProperty;
  properties?: Record<string, SchemaProperty>;
}

// Scraper Test Result
export interface ScraperTestResult {
  success: boolean;
  message: string;
  responseTime: number;
  statusCode?: number;
  contentLength?: number;
  detectedAntiBot: boolean;
  cloudflareDetected: boolean;
  extractedSample?: Record<string, unknown>;
  error?: string;
  warnings?: string[];
}

// Website Exploration
export interface ExploreWebsiteOptions {
  maxPages?: number;
  maxDepth?: number;
  followExternal?: boolean;
  extractSample?: boolean;
}

export interface ExploreWebsiteResponse {
  success: boolean;
  pagesDiscovered: number;
  pagesAnalyzed: number;
  suggestedConfig: Partial<ScraperConfiguration>;
  detectedPatterns: DetectedPattern[];
  siteStructure: SiteStructureNode[];
  recommendations: string[];
  error?: string;
}

export interface DetectedPattern {
  type: string;
  pattern: string;
  confidence: number;
  examples: string[];
}

export interface SiteStructureNode {
  url: string;
  title?: string;
  depth: number;
  children: string[];
  contentType: string;
}

// Scraper Run Options
export interface ScraperRunOptions {
  testMode?: boolean;
  maxPages?: number;
  startUrl?: string;
  targetUrls?: string[];
  priority?: 'low' | 'normal' | 'high';
  bypassCache?: boolean;
}

export interface RunStateChangeResponse {
  success: boolean;
  message: string;
  runId: number;
  previousStatus: string;
  newStatus: string;
  timestamp: string;
}

export interface BulkRunStateChangeResponse {
  success: boolean;
  message: string;
  affectedRuns: number;
  failedRuns: number;
  details: RunStateChangeResponse[];
}

// Import/Export
export interface ImportExportResponse {
  success: boolean;
  message: string;
  itemsProcessed: number;
  itemsSucceeded: number;
  itemsFailed: number;
  errors?: ImportExportError[];
}

export interface ImportExportError {
  item: string;
  error: string;
  details?: string;
}

// Bulk Worker Actions
export interface BulkWorkerActionResponse {
  success: boolean;
  message: string;
  successful: number;
  failed: number;
  total: number;
  action: string;
  details?: WorkerActionDetail[];
}

export interface WorkerActionDetail {
  workerId: string | number;
  success: boolean;
  message?: string;
  error?: string;
}

// Scraper Reset
export interface ScraperResetResponse {
  success: boolean;
  message: string;
  scraperId: number;
  previousStatus: string;
  clearedRuns: number;
  timestamp: string;
}

// Template Operations
export interface SearchTemplatesRequest {
  query?: string;
  scraperType?: string;
  isBuiltIn?: boolean;
  page?: number;
  pageSize?: number;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
}

export interface SearchTemplatesResponse {
  templates: ScraperTemplate[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
}

export interface CreateFromTemplateRequest {
  name: string;
  description?: string;
  targetUrl: string;
  overrides?: Partial<ScraperConfiguration>;
}

// Health and Analytics DTOs
export interface HealthComponentDto {
  name: string;
  status: 'healthy' | 'degraded' | 'unhealthy' | 'unknown';
  description?: string;
  responseTime?: number;
  lastChecked?: string;
  details?: Record<string, unknown>;
  dependencies?: HealthComponentDto[];
}

export interface LiveStatsDto {
  // Core stats
  activeScrapers?: number;
  runningJobs?: number;
  queuedJobs?: number;
  itemsScrapedToday?: number;
  itemsScrapedThisHour?: number;
  errorsToday?: number;
  averageResponseTime?: number;
  systemLoad?: number;
  memoryUsage?: number;
  cpuUsage?: number;
  lastUpdated?: string;
  activeRuns?: ScraperRunSummary[];

  // Alternative field names (for compatibility with different response formats)
  totalActiveRuns?: number;
  totalItemsPerMinute?: number;
  successRateToday?: number;
  errorCountToday?: number;
  peakThroughput?: number;
  systemHealth?: number;
  uptime?: string;
}

export interface ScraperRunSummary {
  runId: number;
  scraperId: number;
  scraperName: string;
  status: string;
  progress: number;
  itemsProcessed: number;
  startTime: string;
  elapsedTime: number;
}

// Extended statistics with daily breakdown for charts
export interface ScraperStatisticsExtended {
  scraperConfigurationId: number;
  totalRuns: number;
  successfulRuns: number;
  failedRuns: number;
  totalItemsScraped: number;
  totalItemsAdded?: number;
  totalItemsUpdated?: number;
  averageRunTimeSeconds: number;
  successRate: number;
  lastRunTime?: string;
  dailyBreakdown: DailyStat[];
  totalRunTime?: DurationDto;
  averageRunTime?: DurationDto;
}

export interface DailyStat {
  date: string;
  runs: number;
  itemsScraped: number;
  errors: number;
  successRate: number;
}

// Scraper activity log for detailed phase tracking
export interface ScraperActivityLog {
  id: number;
  scraperRunId: number;
  scraperConfigurationId: number;
  timestamp: string;
  phase: string;
  phaseDisplayName?: string;
  subPhase?: string;
  subPhaseDisplayName?: string;
  progressPercentage: number;
  phaseProgress: number;
  itemsFound: number;
  itemsProcessed: number;
  itemsSuccessful: number;
  itemsFailed: number;
  currentUrl?: string;
  currentAction?: string;
  currentElement?: string;
  phaseElapsedMs: number;
  estimatedRemainingMs?: number;
  totalElapsedMs: number;
  averageQualityScore: number;
  extractionConfidence: number;
  pagesLoaded: number;
  bytesDownloaded: number;
  requestsMade: number;
  errorsEncountered: number;
}

// Activity logs response wrapper
export interface ScraperActivityLogsResponse {
  logs: ScraperActivityLog[];
  totalCount: number;
  hasMore: boolean;
  message?: string;
}

export interface ScraperLogEntry {
  id: string;
  timestamp: string;
  level: 'DEBUG' | 'INFO' | 'WARN' | 'ERROR';
  message: string;
  source?: string;
  stackTrace?: string;
}

export interface ScraperLogsResponse {
  logs: ScraperLogEntry[];
  totalCount: number;
  hasMore: boolean;
  message?: string;
}