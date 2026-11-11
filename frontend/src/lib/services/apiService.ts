import { notifications } from '../stores/toastStore.svelte';
import { config } from '../config';
import { LocalStorageKeys } from '../constants/localStorage';
import { logger } from '../utils/logger';

const log = logger.scoped('ApiService');
import {
  JourneyEventTypeNames,
  type JourneyInsights,
  type JourneyMilestone,
  type JourneyQueryParams,
  type JourneyResponse,
  type JourneySummary
} from '$lib/types/journey';
import type { DlqJobDto, DlqReplayResultDto } from '$lib/types/enrichment';
import type {
  ScraperConfiguration,
  ScraperRun,
  ScraperRunResult,
  ScraperTemplate,
  CreateScraperRequest,
  UpdateScraperRequest,
  ScraperStatistics,
  BulkScraperOperationRequest,
  ScraperPerformanceMetrics,
  DataQualityMetrics,
  ScraperTestResult,
  ExploreWebsiteOptions,
  ExploreWebsiteResponse,
  ScraperRunOptions,
  ImportExportResponse,
  BulkWorkerActionResponse,
  ScraperResetResponse,
  SearchTemplatesRequest,
  SearchTemplatesResponse,
  CreateFromTemplateRequest,
  DashboardMetrics,
  DashboardActivity,
  HealthComponentDto,
  LiveStatsDto
} from '../types/scraper';
import type { SystemSettings, UpdateSystemSettingsRequest } from '../types/systemSettings';
import type { SystemSettingsHistoryDto, SystemSettingsHistoryPagedResponse, VersionComparisonDto } from '../types/systemSettingsHistory';
import type { LlmConfiguration, UpdateLlmConfigurationRequest } from '../types/llmConfiguration';
import type { ServiceUrlConfiguration, UpdateServiceUrlConfigurationRequest } from '../types/serviceUrlConfiguration';
import type { ScraperServiceConfiguration, UpdateScraperServiceConfigurationRequest } from '../types/scraperServiceConfiguration';
import type { ImageProcessingConfiguration, UpdateImageProcessingConfigurationRequest } from '../types/imageProcessingConfiguration';
import type { QualityThresholdsConfiguration, UpdateQualityThresholdsConfigurationRequest } from '../types/qualityThresholdsConfiguration';
import type { ResilienceConfiguration, UpdateResilienceConfigurationRequest } from '../types/resilienceConfiguration';
import type { User, CreateUserRequest, UpdateUserRequest, BulkUserOperationResult, User2faStatusResponse, AdminUserActivityResponse, AdminUserFavoritesResponse, AdminUserAlert, PaginatedUsers, PaginatedUsersQuery } from '../types/user';
import type { Boat, BoatListing, BoatListingSearchRequest, BoatModelSearchCriteria, FavoriteBoatDto, FavoriteBoatModelDto, BoatFeatureFilter, FilterOptions, PriceHistory, BoatImage, DealAnalysisResult, DealAnalysisBatchResponse, BoatListingComparisonResult, ListingAnalysisTicket } from '../types/boat';
import type {
  LocationScoreDto,
  MarketHotspotDto,
  SeasonalLocationInsightsDto,
  TravelAnalysisDto,
  UserLocationPreferencesDto,
  GetMarketHotspotsRequest,
  GetSeasonalInsightsRequest,
  GetTravelAnalysisRequest
} from '../types/locationIntelligence';
import type {
  ScheduledJob,
  ScheduledJobExecution,
  ScheduleTemplate,
  ScheduleConflict,
  ScheduleAnalytics,
  CreateScheduledJobRequest,
  UpdateScheduledJobRequest,
  ScheduleFilterRequest,
  ConflictResolutionRequest,
  ScheduleDashboardData,
  ScheduleOptimizationResult
} from '../types/scheduling';
import type {
  SemanticClusterDto,
  SemanticAnalysisResultDto,
  MarketSegmentDto,
  MarketForecastDto,
  CompetitiveAnalysisDto,
  MarketIntelligenceResultDto,
  SemanticRecommendationItemDto,
  RecommendationPreferencesDto,
  RecommendationStatisticsDto,
  AdaptiveLearningRuleDto,
  AdaptiveLearningStatisticsDto,
  AdaptiveLearningConfigurationDto,
  LearningEventDto,
  ScraperLearningProfileDto,
  RulePerformanceDto,
  ScraperOptimizationResultDto,
  LearningRuleApplicationResultDto,
  SemanticIntelligenceHealthDto,
  SemanticIntelligenceDashboardRequest,
  SemanticIntelligenceDashboardDto,
  SemanticPerformanceMetricsDto,
  SemanticTrendAnalysisDto,
  SemanticInsightsReportDto,
  TriggerSemanticAnalysisResponse
} from '../types/semanticIntelligence';
import type {
  MarketSegmentSummary,
  SegmentDetail,
  SegmentBoat,
  BoatSegment,
  NearestNeighbor,
  FavoriteSegment,
  SegmentSearchQuery,
  ReclusterRequest,
  ReclusterResponse
} from '../types/marketMap';

import type {
  UserDashboard,
  UserAnalytics,
  UserPreferencesDto as DashboardUserPreferencesDto,
  RecentlyViewedBoatDto,
  DashboardActivityResponse,
  RecommendationDto as DashboardRecommendationDto
} from '../types/dashboard';

import type {
  AdminAnalyticsOverview,
  DataQualityAnalyticsDto,
  PerformanceAnalyticsDto,
  ScraperAnalyticsDto
} from '../types/analytics';

import type {
  SystemHealthDto,
  LlmHealthStatus
} from '../types/health';
import type {
  NotificationPreferencesDto,
  DeviceDto,
  DeviceRegistrationRequest,
  NotificationTestResponse,
  MonitoringSummary
} from '../types/notifications';

export interface ScraperHeartbeatStatus {
  scraperId: number;
  scraperName: string;
  status: string;
  lastHeartbeat?: string;
  runId?: number;
  itemsScraped: number;
  isStuck: boolean;
}

// Saved Search interfaces
/**
 * Wire shape for GET /api/saved-searches. Matches backend
 * DTOs/Search/SavedSearchSummaryDto.cs (camelCase). The backend serializes
 * `searchCriteria` as a JSON string blob; some consumers parse it
 * client-side and treat it as the structured request DTO.
 */
export interface SavedSearchDto {
  id: number;
  name: string;
  searchType: 'listings' | 'models';
  /** JSON-serialized BoatListingSearchRequest or BoatModelSearchCriteria.
   *  Consumers MUST JSON.parse this before treating it as an object. */
  searchCriteria?: string;
  createdDate: string;
  lastRunDate?: string;
  resultCount: number;
  alertEnabled: boolean;
  /** Alert frequency (number for legacy local consumers; backend wire is string). */
  alertFrequency?: number;
  alertId?: number | null;
  make?: string;
  model?: string;
  minLength?: number;
  maxLength?: number;
  minYear?: number;
  maxYear?: number;
  minPrice?: number;
  maxPrice?: number;
  location?: string;
}

export interface CreateSavedSearchRequest {
  name: string;
  /** Search criteria for boat listings (for sale). Used when searchType is "listings". */
  searchCriteria?: BoatListingSearchRequest;
  /** Search criteria for boat models/specifications. Used when searchType is "models". */
  boatModelCriteria?: BoatModelSearchCriteria;
  notificationEnabled: boolean;
  alertFrequency?: number;
  searchType: 'listings' | 'models';
}

// API service for backend communication
const API_BASE_URL = config.apiUrl;

/**
 * Standardized API response interface that matches the C# ApiResponse<T> structure.
 * All API responses should follow this format for consistency.
 */
export interface ApiResponse<T> {
  /** Whether the request was successful */
  success: boolean;
  /** Response data (only present on success) */
  data?: T;
  /** Error message (for backwards compatibility with simple error handling) */
  error?: string;
  /** HTTP status code */
  statusCode?: number;
  /** Detailed error object (matches C# ApiError) */
  errorDetails?: ApiErrorDetails;
  /** Response message */
  message?: string;
  /** Response metadata (pagination, timing, etc.) */
  metadata?: ApiResponseMetadata;
  /** ISO timestamp of when the response was generated */
  timestamp?: string;
}

/**
 * Detailed error information matching C# ApiError class
 */
export interface ApiErrorDetails {
  /** Error code (e.g., "NOT_FOUND", "VALIDATION_ERROR") */
  code: string;
  /** Human-readable error message */
  message: string;
  /** Additional error details */
  details?: unknown;
  /** Trace ID for debugging */
  traceId?: string;
}

/**
 * Response metadata for pagination, timing, etc.
 */
export interface ApiResponseMetadata {
  pagination?: ApiPaginationMetadata;
  timing?: ApiTimingMetadata;
  additional?: Record<string, unknown>;
}

/**
 * Pagination metadata
 */
export interface ApiPaginationMetadata {
  page: number;
  pageSize: number;
  totalPages: number;
  totalCount: number;
  hasNext: boolean;
  hasPrevious: boolean;
}

/**
 * Timing metadata for performance monitoring
 */
export interface ApiTimingMetadata {
  processingTimeMs: number;
  requestStartTime?: string;
  requestEndTime?: string;
}

/**
 * Structured error response from the backend API.
 */
export interface BackendErrorResponse {
  message?: string;
  error?: string | { message?: string; code?: string; details?: unknown };
  errorCode?: string;
  statusCode?: number;
  details?: string;
  data?: unknown;
  errors?: Record<string, string[]>;
}

/**
 * Custom API Error class that includes status code and structured error data.
 * Use this when you need to throw an error with full API response context.
 */
export class ApiError extends Error {
  public readonly statusCode: number;
  public readonly errorCode?: string;
  public readonly details?: string;
  public readonly validationErrors?: Record<string, string[]>;

  constructor(
    message: string,
    statusCode: number,
    options?: {
      errorCode?: string;
      details?: string;
      validationErrors?: Record<string, string[]>;
    }
  ) {
    super(message);
    this.name = 'ApiError';
    this.statusCode = statusCode;
    this.errorCode = options?.errorCode;
    this.details = options?.details;
    this.validationErrors = options?.validationErrors;
  }

  /**
   * Create an ApiError from an ApiResponse
   */
  static fromResponse<T>(response: ApiResponse<T>): ApiError {
    return new ApiError(
      response.error || 'Unknown error occurred',
      response.statusCode || 0
    );
  }
}

/**
 * Typed error for HTTP 429 (Too Many Requests) responses. Carries the
 * Retry-After value parsed from the response so callers can render a
 * countdown UI instead of a generic "request failed" message.
 *
 * The .request() pipeline does not throw this directly (it returns
 * ApiResponse to all callers); instead, it stashes the most recent
 * rate-limit event in `RateLimitError.latest` so the page that initiated
 * the request can pick it up after the wrapping auth flow returns its
 * `{ success: false, error }` result.
 *
 * Use `RateLimitError.consumeLatest(endpoint)` to read-and-clear the
 * stash. The endpoint argument scopes the read so unrelated 429s from
 * other endpoints don't leak into the login UI.
 */
export class RateLimitError extends Error {
  public readonly statusCode = 429 as const;
  public readonly retryAfterSeconds: number;
  public readonly retryAt: number; // epoch ms when retry is permitted
  public readonly endpoint: string;

  /**
   * Most recent rate-limit event. Cleared on consume. Module-singleton
   * because the login page can't easily intercept the 429 inside the
   * authStore call chain without modifying authStore.
   */
  private static _latest: RateLimitError | null = null;

  constructor(retryAfterSeconds: number, endpoint: string, message?: string) {
    super(message || `Rate limit exceeded. Retry in ${retryAfterSeconds}s.`);
    this.name = 'RateLimitError';
    this.retryAfterSeconds = Math.max(0, Math.floor(retryAfterSeconds));
    this.retryAt = Date.now() + this.retryAfterSeconds * 1000;
    this.endpoint = endpoint;
  }

  /**
   * Parse a Retry-After header value. Supports both delta-seconds and
   * HTTP-date formats per RFC 7231. Falls back to `fallbackSeconds`
   * (default 60) if the header is missing or unparseable.
   */
  static parseRetryAfter(headerValue: string | null, fallbackSeconds = 60): number {
    if (!headerValue) return fallbackSeconds;
    const trimmed = headerValue.trim();
    const asInt = Number.parseInt(trimmed, 10);
    if (Number.isFinite(asInt) && String(asInt) === trimmed) {
      return Math.max(0, asInt);
    }
    const dateMs = Date.parse(trimmed);
    if (Number.isFinite(dateMs)) {
      return Math.max(0, Math.ceil((dateMs - Date.now()) / 1000));
    }
    return fallbackSeconds;
  }

  /** Stash the latest rate-limit event for cross-call retrieval. */
  static record(error: RateLimitError): void {
    RateLimitError._latest = error;
  }

  /**
   * Read-and-clear the latest stashed rate-limit event. If `endpoint`
   * is supplied, only returns the event when its endpoint matches.
   * Stale entries (retryAt already elapsed by more than 5s) are
   * discarded.
   */
  static consumeLatest(endpoint?: string): RateLimitError | null {
    const e = RateLimitError._latest;
    if (!e) return null;
    if (endpoint && e.endpoint !== endpoint) {
      return null;
    }
    if (e.retryAt + 5000 < Date.now()) {
      RateLimitError._latest = null;
      return null;
    }
    RateLimitError._latest = null;
    return e;
  }
}

/** S17: the error code of a 403 from the server's role-hierarchy guard. */
export const ROLE_HIERARCHY_ERROR_CODE = 'ROLE_HIERARCHY';

/**
 * The canonical envelope's `error: { code, message, details }` of a failed response,
 * or undefined when the body carries no typed error.
 */
export function errorDetailsFromBody(errorData: BackendErrorResponse | unknown): ApiErrorDetails | undefined {
  const code = extractErrorCode(errorData);
  if (!code) return undefined;
  const error = (errorData as BackendErrorResponse).error;
  const typed = error && typeof error === 'object' ? error : undefined;
  return {
    code,
    message: typed?.message ?? extractErrorMessage(errorData, ''),
    details: typed?.details,
  };
}

/**
 * Extract a meaningful error message from various backend error response formats.
 */
export function extractErrorMessage(errorData: BackendErrorResponse | unknown, fallback: string = 'Unknown error occurred'): string {
  if (!errorData || typeof errorData !== 'object') {
    return fallback;
  }

  const data = errorData as BackendErrorResponse;

  if (typeof data.message === 'string' && data.message) {
    return data.message;
  }

  // Check for error field that might be string or object
  if (data.error) {
    if (typeof data.error === 'string') {
      return data.error;
    }
    if (typeof data.error === 'object' && data.error.message) {
      return data.error.message;
    }
  }

  if (typeof data.details === 'string' && data.details) {
    return data.details;
  }

  // Check for validation errors and format them
  if (data.errors && typeof data.errors === 'object') {
    const errorMessages = Object.entries(data.errors)
      .flatMap(([field, messages]) =>
        Array.isArray(messages) ? messages.map(m => `${field}: ${m}`) : []
      );
    if (errorMessages.length > 0) {
      return errorMessages.join('; ');
    }
  }

  return fallback;
}

/**
 * Extract error code from backend error response
 */
export function extractErrorCode(errorData: BackendErrorResponse | unknown): string | undefined {
  if (!errorData || typeof errorData !== 'object') {
    return undefined;
  }

  const data = errorData as BackendErrorResponse;
  return data.errorCode ||
    (typeof data.error === 'object' ? data.error.code : undefined);
}

/**
 * Extract validation errors from backend error response
 */
export function extractValidationErrors(errorData: BackendErrorResponse | unknown): Record<string, string[]> | undefined {
  if (!errorData || typeof errorData !== 'object') {
    return undefined;
  }

  const data = errorData as BackendErrorResponse;
  return data.errors;
}

// Enum metadata interfaces
export interface EnumValueDefinition {
  name: string;
  intValue: number;
  serializedName: string;
}

export interface EnumDefinition {
  name: string;
  values: EnumValueDefinition[];
}

// Utility function to handle nested C# ApiResponse<T> structure
/**
 * Minimal fetch helper that unwraps the ApiResponse envelope and
 * throws on non-success. Used by components that prefer to work
 * with raw data and try/catch. Routes through the shared apiService
 * instance so auth headers, base URL, and error handling stay
 * consistent.
 */
export async function fetchJson<T>(
  path: string,
  init?: { method?: 'GET' | 'POST' | 'PUT' | 'DELETE'; body?: unknown }
): Promise<T> {
  const method = init?.method ?? 'GET';
  let response: ApiResponse<T>;
  if (method === 'GET') {
    response = await apiService.get<T>(path);
  } else if (method === 'POST') {
    response = await apiService.post<T>(path, init?.body ?? {});
  } else if (method === 'PUT') {
    response = await apiService.put<T>(path, init?.body ?? {});
  } else {
    response = await apiService.delete<T>(path);
  }
  if (!response.success || response.data === undefined || response.data === null) {
    throw new Error(response.message || `Request to ${path} failed`);
  }
  return response.data as T;
}

export function extractResponseData<T>(response: ApiResponse<unknown>): T | null {
  if (!response.success || !response.data) {
    return null;
  }

  // Direct response data (the ApiResponse wrapper is already unwrapped
  // in the request() method)
  return response.data as T;
}

export interface PagedResult<T> {
  items?: T[];
  totalCount?: number;
  page?: number;
  pageSize?: number;
  totalPages?: number;
}

/**
 * One data point on the boat price-trends time series surfaced by
 * `GET /api/boats/price-trends`. Mirrors `PriceTrendPointDto` on the
 * backend (T-0677).
 */
export interface PriceTrendPoint {
  date: string;
  price: number;
}

/**
 * Canonical deal-score bucket served from /api/deal-score-thresholds.
 * Mirrors Constants/DealScoreThreshold (record).
 */
export interface DealScoreThreshold {
  value: number;
  label: string;
  badgeLabel: string | null;
  color: string | null;
}

export interface BoatSearchRequest {
  query?: string;
  model?: string;
  minPrice?: number;
  maxPrice?: number;
  minLength?: number;
  maxLength?: number;
  minYear?: number;
  maxYear?: number;
  minDisplacement?: number;
  maxDisplacement?: number;
  conditions?: string[];
  location?: string;
  radius?: number;
  sortBy?: string;
  sortDirection?: 'asc' | 'desc';
  page?: number;
  pageSize?: number;
  // Extended filter properties used by components
  makes?: string[];
  features?: BoatFeatureFilter[];
  rigTypes?: string[];
  hullTypes?: string[];
  hullMaterials?: string[];
  maxDistance?: number;
  bluewaterOnly?: boolean;
  minBluewaterRating?: number;
}

export interface MarketAnalysisRequest {
  make?: string;
  model?: string;
  minLength?: number;
  maxLength?: number;
  minYear?: number;
  maxYear?: number;
}

export interface MarketAnalysisResult {
  totalListings: number;
  averagePrice: number;
  medianPrice: number;
  minPrice: number;
  maxPrice: number;
  averageAge: number;
  averageLength?: number;
  averagePricePerFoot: number;
  averageDaysOnMarket?: number;
  priceDistribution: Record<string, number>;
  topMakes: Record<string, number>;
  locationDistribution: Record<string, number>;
  marketInsights: string;
  generatedAt: string;
}

// Market Statistics Response interfaces (matches backend MarketStatsResponse)
export interface MarketStatsResponse {
  totalListings: number;
  avgPrice: number;
  priceChange: number;
  newListings: number;
  avgDaysOnMarket: number;
  topMakes: TopMake[];
  priceRanges: PriceDistributionBucket[];
  regionData: RegionData[];
  priceHistory: MonthlyMarketTrend[];
  insights: MarketInsight[];
}

export interface TopMake {
  name: string;
  count: number;
  avgPrice: number;
  change: number;
}

export interface PriceDistributionBucket {
  range: string;
  count: number;
  percentage: number;
}

export interface RegionData {
  region: string;
  count: number;
  avgPrice: number;
}

export interface MonthlyMarketTrend {
  month: string;
  avgPrice: number;
  listings: number;
}

export interface MarketInsight {
  type: string;
  title: string;
  description: string;
  change: number;
  impact: string;
}

export interface BoatComparisonRequest {
  boatIds: number[];
  userLocation?: string;
}

export interface BoatComparisonResult {
  boats: BoatComparisonDto[];
  comparisonAnalysis: string;
  recommendedChoice: string;
  generatedAt: string;
}

/**
 * Real LLM-authored side-by-side comparison narrative returned by
 * POST /api/listings/compare/analysis (Pro-gated). Mirrors the backend
 * BoatListingComparisonAnalysis DTO.
 */
export interface BoatListingComparisonAnalysis {
  analysis: string;
  recommendedChoice: string;
  recommendedListingId?: number | null;
  keyDifferentiators: string[];
  generatedAt: string;
}

export interface BoatComparisonDto {
  id: number;
  title?: string;
  make?: string;
  model?: string;
  year?: number;
  price: number;
  pricePerFoot?: number;
  lengthOverall?: number;
  beam?: number;
  draft?: number;
  city?: string;
  state?: string;
  country?: string;
  latitude?: number;
  longitude?: number;
  source?: string;
  sourceUrl?: string;
  mainImageUrl?: string;
  imageCount?: number;
  blueWaterRating?: { overallScore: number; seakeeping: number; comfort: number; performance: number; };
  dealScore?: number;
  lastUpdatedDate?: string;
  brokerName?: string;
  brokerCompany?: string;
  hullMaterial?: string;
  rigType?: string;
  hasPriceReduction?: boolean;
  location?: { city?: string; state?: string; country?: string };
  features?: string[];
  condition?: string;
  isActive?: boolean;
  lastUpdated?: string;
  description?: string;
  displacement?: number;
  hullConfiguration?: string;
  keelType?: string;
  engineType?: string;
  engineHP?: number;
  engineHours?: number;
  engineYear?: number;
  fuelCapacity?: number;
  waterCapacity?: number;
  holdingCapacity?: number;
  berths?: number;
  heads?: number;
  cabins?: number;
  equipment?: string[];
  electronics?: string[];
  safety?: string[];
  brokerPhone?: string;
  brokerEmail?: string;
  firstSeenDate?: string;
  lastSeenDate?: string;
  images?: { originalUrl?: string; isMainImage: boolean; }[];
  estimatedTravelCost?: number;
  totalCostWithTravel?: number;
  daysOnMarket?: number;
}

export interface WatchScrapeStatus {
  boatListingId: number;
  lastScrapedAt: string | null;
  nextScrapeAt: string | null;
  watcherCount: number;
  priorityTier: string;
}

/**
 * Mirror of the C# AlertSubscriptionKind byte enum, but uses string values
 * because the backend serializes enums as strings via JsonStringEnumConverter
 * (see Program.cs). The string values are exactly the C# member names so the
 * round-trip is identical in both directions.
 */
export enum AlertSubscriptionKind {
  System = 'System',
  BoatWatch = 'BoatWatch',
  SavedSearchWatch = 'SavedSearchWatch',
  SimilarBoatWatch = 'SimilarBoatWatch',
  DealWatch = 'DealWatch',
  MarketWatch = 'MarketWatch',
  DreamBoatWatch = 'DreamBoatWatch'
}

export interface AlertSubscription {
  id: number;
  kind: AlertSubscriptionKind;
  kindLabel: string;
  name?: string;
  description?: string;
  isActive: boolean;
  requiresProTier: boolean;
  pausedUntil?: string | null;
  criteriaJson: string;
  preferencesOverrideJson?: string | null;
  lastMatchedAt?: string | null;
  matchCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface CreateAlertSubscriptionRequest {
  kind: AlertSubscriptionKind;
  name?: string;
  description?: string;
  criteria: Record<string, unknown>;
  preferencesOverride?: Record<string, unknown>;
}

/**
 * Mirrors backend `UpdateAlertFrequencyResultDto` (W6-8). The endpoint now
 * returns the canonical `ApiResponse<UpdateAlertFrequencyResultDto>` envelope
 * instead of the previous anonymous `{ success, frequency }` body.
 */
export interface UpdateAlertFrequencyResultDto {
  frequency: string;
}

export interface UpdateAlertSubscriptionRequest {
  name?: string;
  description?: string;
  criteria?: Record<string, unknown>;
  preferencesOverride?: Record<string, unknown>;
}

// Per-Kind criteria shapes — mirror backend Models/Alerts/Criteria.

export interface BoatWatchCriteria {
  boatListingId?: number;
  basisPrice?: number;
  priceDropAbs?: number;
  priceDropPct?: number;
  watchAnyPriceChange?: boolean;
  watchListingRemoved?: boolean;
  watchListingReturned?: boolean;
  watchSellerActivity?: boolean;
  mode?: 'default' | 'favorite' | 'model-favorite';
  favoriteId?: number;
  favoriteModelId?: number;
}

export interface SavedSearchWatchCriteria {
  savedSearchId?: number;
  makes?: string[];
  models?: string[];
  boatTypes?: string[];
  locations?: string[];
  hullMaterials?: string[];
  minYear?: number;
  maxYear?: number;
  minPrice?: number;
  maxPrice?: number;
  minLength?: number;
  maxLength?: number;
  requiredFeatures?: string[];
  minBluewaterRating?: number;
  keywords?: string;
  triggerOnNewListing?: boolean;
  triggerOnUpdatedListing?: boolean;
  triggerOnPriceChange?: boolean;
}

export type SimilarBoatSeed =
  | { $type: 'single'; boatListingId: number }
  | { $type: 'favorites' }
  | { $type: 'cluster'; semanticClusterId: number };

export interface SimilarBoatWatchCriteria {
  seed: SimilarBoatSeed;
  similarityThreshold?: number;
  maxMatchesPerEvent?: number;
  excludeBoatIds?: number[];
}

export interface DealWatchCriteria {
  minDealScore: number;
  minConditionScore?: number;
  marketPosition?: 'undervalued' | 'fair' | 'any';
  boatTypes?: string[];
  minPrice?: number;
  maxPrice?: number;
  minLength?: number;
  maxLength?: number;
  locations?: string[];
}

/**
 * MarketWatch targeting. Cluster-based targeting was dropped in the alert
 * pipeline completion round — the rolling-trend aggregation job emits
 * segment-keyed events only.
 */
export type MarketTarget = { $type: 'segment'; segmentKey: string };

export interface MarketWatchCriteria {
  target: MarketTarget;
  priceMovementThresholdPct: number;
  inventoryMovementThresholdPct: number;
  /** Aggregation lookback window. Accepts "30d" or "90d". */
  aggregationWindow: string;
}

/**
 * Lightweight market-segment row from /api/market/segments (the MarketWatch
 * picker source). Named with a `MarketWatch*` prefix to avoid colliding with
 * the broader `MarketSegmentDto` from the semantic-intelligence module.
 */
export interface MarketWatchSegmentDto {
  segmentKey: string;
  make: string;
  model: string;
  lengthRange: string | null;
  region: string | null;
  activeListingCount: number;
  latestTrendDate: string;
}

export interface DreamBoatWatchCriteria {
  userFavoriteBoatId?: number;
  make: string;
  model?: string;
  maxPrice?: number;
  minYear?: number;
  maxYear?: number;
  minLengthFeet?: number;
  maxLengthFeet?: number;
  region?: string;
}

/**
 * Safely parse `AlertSubscription.criteriaJson` into the typed shape for the
 * subscription's Kind. Returns null on parse failure (caller decides UX).
 * Component code should branch on `subscription.kind` and cast accordingly.
 */
export function parseCriteria<T = unknown>(subscription: AlertSubscription): T | null {
  try {
    return JSON.parse(subscription.criteriaJson) as T;
  } catch {
    return null;
  }
}

// DealAnalysisResult is imported from '../types/boat' (single source of truth)
// Re-export for backward compatibility
export type { DealAnalysisResult } from '../types/boat';

// LLM analysis interfaces

export interface BoatConditionAnalysis {
  overallCondition: string;
  conditionScore: number;
  hullCondition: {
    overallRating: string;
    rating: string;
    structuralIntegrity: number;
    cosmeticCondition: number;
    issues: string[];
    osmosisRisk?: string;
    estimatedRepairCost: number;
  };
  sailsRigging: {
    overallRating: string;
    rating: string;
    sailsCondition: number;
    riggingCondition: number;
    sailCondition?: string;
    riggingAge?: number;
    estimatedReplacementCost: number;
    issues: string[];
  };
  engineCondition: {
    overallRating: string;
    rating: string;
    mechanicalCondition: number;
    hoursEstimate: string | number;
    estimatedHours?: number;
    expectedLifeRemaining?: number;
    estimatedRepairCost: number;
    issues: string[];
  };
  electronics: {
    overallRating: string;
    rating: string;
    functionality: number;
    modernization: number;
    modernizationNeeded?: boolean;
    estimatedUpgradeCost: number;
    issues: string[];
  };
  interior: {
    overallRating: string;
    rating: string;
    refurbishmentNeeded?: boolean;
    estimatedCost: number;
    issues: string[];
  };
  systems: {
    overallRating: string;
    electrical: string;
    plumbing: string;
    estimatedSystemsCost: number;
    issues: string[];
  };
  estimatedMaintenanceCost: number;
  estimatedUpgradeCost: number;
  estimatedTotalMaintenanceCost?: number;
  estimatedTotalUpgradeCost?: number;
  priceAdjustmentRecommendation: number;
  dealQuality: string;
  redFlags: string[];
  hiddenCosts: string[];
  negotiationPoints: string[];
  inspectionRecommendations: string[];
  maintenanceSchedule: {
    immediate?: { task: string; estimatedCost: number; urgency: string; description: string; }[];
    within6Months?: { task: string; estimatedCost: number; urgency: string; description: string; }[];
    within1Year?: { task: string; estimatedCost: number; urgency: string; description: string; }[];
    totalEstimatedCost?: number;
  };
  confidenceScore: number;
  analysisDate?: string;
}

export interface NegotiationStrategy {
  targetPrice: number;
  marketValueUsed: number;
  strategy: {
    approachType?: string;
    walkAwayPrice?: number;
    openingOffer?: number;
    timeStrategy?: string;
    negotiationStyle?: string;
    relationshipApproach?: string;
    summary: string;
  };
  leveragePoints: {
    category: string;
    description: string;
    impact: string;
  }[];
  tactics: {
    name: string;
    description: string;
    priority: string;
    timing: string;
  }[];
  preparation: string[];
  riskMitigation: {
    risk: string;
    mitigation: string;
  }[];
  expectedOutcome: {
    successProbability: number;
    expectedSavings: number;
    timeframe: string;
    keyFactors?: string[];
    likelyFinalPrice?: number;
    negotiationDuration?: string;
    bestCaseScenario?: {
      finalPrice: number;
      concessions: string[];
      timeline: string;
    };
    worstCaseScenario?: {
      finalPrice: number;
      conditions: string[];
      timeline: string;
    };
    mostLikelyScenario?: {
      finalPrice: number;
      concessions: string[];
      timeline: string;
    };
  };
  phaseStrategy: {
    phases: {
      name: string;
      description: string;
      objectives: string[];
      keyPoints?: string[];
    }[];
  };
  contingencyPlans: {
    scenario: string;
    response: string;
  }[];
  communicationStrategy: {
    communicationStyle: string;
    keyMessages: string[];
    avoidPhrases?: string[];
    channelPreference?: string;
    timingStrategy?: string;
    tone: string;
  };
  analysisDate?: string;
}

export interface ListingAuthenticityScore {
  authenticityScore: number;
  overallAssessment: string;
  riskLevel: string;
  redFlags: {
    category: string;
    description: string;
    severity: string;
    recommendation?: string;
  }[];
  authenticityBreakdown: {
    [category: string]: {
      score: number;
      issues?: string[];
    };
  };
  recommendations: {
    action: string;
    description: string;
    priority?: string;
  }[];
  fraudIndicators: {
    type: string;
    description: string;
    likelihood: number;
    evidence?: string;
  }[];
  verificationResults: {
    check: string;
    result: string;
    status: string;
    confidence?: number;
  }[];
  marketContext: {
    listedPrice: number;
    marketAverage: number;
    priceVariance: number;
    photoQuality: number;
    descriptionQuality: number;
    contactQuality: number;
  };
  confidence: number;
  analysisDate?: string;
}

export interface NaturalLanguageSearchResult {
  originalQuery: string;
  extractedFilters: {
    minPrice?: number;
    maxPrice?: number;
    minLength?: number;
    maxLength?: number;
    minYear?: number;
    maxYear?: number;
    makes: string[];
    boatTypes: string[];
    locations: {
      type: string;
      value: string;
      radius?: number;
      priority: string;
    }[];
    features: {
      feature: string;
      importance: string;
      specificRequirements: string[];
    }[];
    intendedUse: string;
    experienceLevel: string;
    hullMaterials: string[];
    rigTypes: string[];
    keelTypes: string[];
    berths?: {
      minimum?: number;
      maximum?: number;
      flexibility: string;
    };
    condition: string[];
    budgetFlexibility: {
      flexibility: string;
      stretchBudget?: number;
      financingConsiderations: string[];
      hiddenCostTolerance: string;
    };
  };
  searchIntent: {
    primaryGoal: string;
    priorities: {
      criterion: string;
      importance: string;
      weight: number;
      reasoning: string;
    }[];
    dealBreakers: string[];
    flexibleCriteria: string[];
    urgency: string;
    timeline: {
      timeframe: string;
      flexibility: string;
      deadlines: string[];
    };
    motivations: string[];
    constraints: {
      type: string;
      description: string;
      workarounds: string[];
      impact: string;
    }[];
  };
  ambiguities: {
    term: string;
    possibleMeanings: {
      interpretation: string;
      confidence: number;
      implications: string[];
      examples: string[];
    }[];
    clarificationQuestion: string;
    defaultInterpretation: string;
  }[];
  suggestedRefinements: string[];
  alternativeSearches: string[];
  enhancedQuery: string;
  queryComplexity: string;
  extractionMetadata: {
    processingTimeMs: number;
    languageDetected: string;
    complexityScore: number;
    entityRecognition: {
      entity: string;
      type: string;
      confidence: number;
      position: number;
      length: number;
    }[];
    sentimentAnalysis: {
      overallSentiment: string;
      urgencyLevel: string;
      enthusiasmLevel: string;
      pricesensitivity: string;
      experienceIndicators: string[];
    };
  };
  confidence: number;
  semanticResults?: SemanticSearchResultItem[];
  semanticSearchUsed?: boolean;
  semanticConfidence?: number;
}

export interface HybridSearchRequest {
  query: string;
  structuredFilters?: BoatSearchRequest;
  /** Optional manual semantic-vs-SQL weight. Omit to let the backend pick dynamically. */
  semanticWeight?: number;
  maxResults?: number;
  page?: number;
  pageSize?: number;
  /**
   * Field names the user has removed from the LLM-extracted filters via the chip row.
   * Backend FilterMerger drops these so the user's removal sticks across re-searches.
   * Values match ExtractedSearchFilters property names: "MinPrice", "MaxPrice", "Makes",
   * "BoatTypes", "Features", "Locations", "HullMaterials", "RigTypes", "KeelTypes",
   * "Condition", "MinLength", "MaxLength", "MinYear", "MaxYear".
   */
  excludedExtractedFields?: string[];
}

export interface HybridSearchResponse {
  results: HybridSearchResultItem[];
  totalCount: number;
  totalResults: number;
  page: number;
  pageSize: number;
  query: string;
  semanticWeight: number;
  sqlResultCount: number;
  semanticResultCount: number;
  searchMode: string;
  semanticSearchAvailable: boolean;
  searchTimeMs: number;
  processingTimeMs: number;
  /** LLM-extracted filters from the natural-language query. Null when query was empty or LLM failed. */
  extractedFilters?: ExtractedSearchFiltersView;
  /** LLM-inferred search intent (primary goal, priorities, deal-breakers). */
  searchIntent?: SearchIntentView;
  /** LLM confidence in the filter extraction (0-100). */
  interpretationConfidence?: number;
  /** Optional SemanticSearchEvent ID for click-tracking telemetry. */
  searchEventId?: number;
}

export interface HybridSearchResultItem {
  boatId: number;
  title?: string;
  make?: string;
  model?: string;
  year?: number;
  price: number;
  lengthOverall?: number;
  location?: string;
  imageUrl?: string;
  condition?: string;
  hybridScore: number;
  sqlRank?: number;
  semanticRank?: number;
  semanticSimilarity?: number;
  source: string;
  /** Short human-readable match-reason tags: "Under budget", "Catamaran", "Has solar", etc. */
  matchReasons?: string[];
}

/**
 * LLM-extracted structured filters returned by the hybrid search endpoint.
 * Mirror of the backend ExtractedSearchFilters DTO; kept here so the UI can render
 * interpretation chips without pulling the full natural-language-search type tree.
 */
export interface ExtractedSearchFiltersView {
  minPrice?: number;
  maxPrice?: number;
  minLength?: number;
  maxLength?: number;
  minYear?: number;
  maxYear?: number;
  makes?: string[];
  boatTypes?: string[];
  locations?: Array<{ type: string; value: string; radius?: number; priority?: string }>;
  features?: Array<{ feature: string; importance?: string }>;
  intendedUse?: string;
  experienceLevel?: string;
  hullMaterials?: string[];
  rigTypes?: string[];
  keelTypes?: string[];
  condition?: string[];
}

export interface SearchIntentView {
  primaryGoal?: string;
  priorities?: Array<{ criterion: string; importance: string; weight: number }>;
  dealBreakers?: string[];
  flexibleCriteria?: string[];
  urgency?: string;
  motivations?: string[];
}

export interface SemanticSearchResultItem {
  boatId: number;
  similarityScore: number;
  title: string;
  make: string;
  model: string;
  year: number;
  price: number;
  location: string;
  imageUrl?: string;
}

export interface EmbeddingHealthResponse {
  healthy: boolean;
  success: boolean;
  mode: string;
  embeddingModel: string;
  embeddingDimension: number;
  collectionExists: boolean;
  collectionDimensionMatch: boolean;
  collectionPointCount: number;
  expectedDimension: number;
  actualDimension: number;
  status: string;
  message: string;
  collections?: Record<string, unknown>;
  errorMessage?: string;
}

export interface SemanticSimilarityResponse {
  success: boolean;
  boatId1: number;
  boatId2: number;
  similarityScore: number;
  interpretation: string;
}

export interface ConditionAnalysisRequest {
  imageUrls?: string[];
  description?: string;
}

export interface NegotiationStrategyRequest {
  marketValue?: number;
}

export interface NaturalLanguageSearchRequest {
  query: string;
}

export interface LLMHealthStatus {
  isHealthy: boolean;
  modelName: string;
  responseTime: string;
  lastTestResponse: string;
  status: string;
}

export interface ExportRequest {
  searchRequest: BoatSearchRequest;
  format: 'csv' | 'excel' | 'pdf';
}

export interface HourlyMetric {
  hour: number;
  itemsScraped: number;
  successRate: number;
  avgResponseTime: number;
  errorRate: number;
  runCount: number;
}

export interface DailyMetric {
  date: string;
  itemsScraped: number;
  avgResponseTime: number;
  successRate: number;
  runCount: number;
}

export interface PerformanceSummary {
  totalRuns: number;
  successfulRuns: number;
  totalItems: number;
  avgItemsPerRun: number;
  peakItems: number;
  avgResponseTime: number;
}

export interface ScraperPerformanceData {
  hourlyMetrics: HourlyMetric[];
  dailyMetrics: DailyMetric[];
  summary: PerformanceSummary;
}

export interface SystemMetrics {
  memoryUsageMB: number;
  cpuTimeSeconds: number;
  cpuUsagePercent: number;
  threadCount: number;
  uptimeSeconds: number;
  uptimeFormatted: string;
  memoryUsagePercent: number;
  diskUsagePercent: number;
  queuedJobs: number;
  failedJobs: number;
  collectedAt: string;
}

// Scheduling report interfaces

export interface ScheduleReportDto {
  reportType: string;
  fromDate: string;
  toDate: string;
  data: Record<string, unknown>;
  generatedAt: string;
}

export interface SystemCapacityDto {
  maxConcurrentJobs: number;
  currentActiveJobs: number;
  availableCapacity: number;
  cpuCapacity: number;
  memoryCapacity: number;
  estimatedWaitTime: number;
}

export interface OptimizationSuggestion {
  type: string;
  priority: string;
  description: string;
  expectedImprovement: string;
  affectedJobs: number[];
}

export interface JobStateChangeResponse {
  success: boolean;
  message: string;
  jobId: number;
  previousStatus: string;
  newStatus: string;
  timestamp: string;
}

export interface ConflictResolutionResponse {
  success: boolean;
  resolvedCount: number;
  failedCount: number;
  details: Array<{ conflictId: number; resolved: boolean; message: string }>;
}

export interface ScheduleIntegrityResult {
  isValid: boolean;
  totalJobsChecked: number;
  issuesFound: number;
  issues: Array<{
    jobId: number;
    issueType: string;
    description: string;
    severity: string;
  }>;
  lastValidatedAt: string;
}

export interface BulkWorkerActionResult {
  successful: number;
  failed: number;
  total: number;
  action: string;
  message: string;
}

export interface PythonWorkerSummary {
  total: number;
  running: number;
  idle: number;
  stopped: number;
  errored: number;
  totalItemsProcessed: number;
  totalErrors: number;
  averageSuccessRate: number;
}

// Boat specifications interfaces

export interface TriggerScrapingRequest {
  sources?: string[];
  priority?: string;
  forceRefresh?: boolean;
}

export interface BulkScrapingRequest {
  boatIds: number[];
  sources?: string[];
  priority?: string;
}

export interface BulkScrapingResponse {
  success: boolean;
  message: string;
  triggeredCount: number;
  failedCount: number;
  runs: ScraperRun[];
}

export interface DataCoverageDto {
  totalBoats: number;
  boatsWithSpecs: number;
  coveragePercentage: number;
  missingSpecsCount: number;
  byField: Record<string, { count: number; percentage: number }>;
}

// LLM recommendation interfaces

export interface BoatRecommendation {
  boatId: number;
  title: string;
  make?: string;
  model?: string;
  year?: number;
  price: number;
  matchScore: number;
  reasons: string[];
  imageUrl?: string;
}

// User submissions interfaces

/**
 * Request for finding matching boat models as user types make/model
 */
export interface BoatModelMatchRequest {
  make: string;
  model: string;
  year?: number;
  lengthOverall?: number;
  designer?: string;
  maxSuggestions?: number;
}

/**
 * A boat model suggestion returned from the matching engine
 */
export interface BoatModelSuggestionDto {
  boatId: number;
  make: string;
  model: string;
  fullName: string;
  confidenceScore: number;
  matchMethod: string;
  matchReason?: string;
  normalizationNote?: string;
  lengthOverall?: number;
  yearIntroduced?: number;
  yearDiscontinued?: number;
  designer?: string;
  primaryImageUrl?: string;
  rigType?: string;
  hullType?: string;
}

/**
 * Inline boat model creation during listing submission
 */
export interface InlineBoatModelRequest {
  make: string;
  model: string;
  lengthOverall: number;
  beam?: number;
  draft?: number;
  displacement?: number;
  designer?: string;
  yearIntroduced?: number;
  yearDiscontinued?: number;
  hullMaterial?: string;
  hullType?: string;
  rigType?: string;
  keelType?: string;
  berths?: number;
  cabins?: number;
  heads?: number;
}

/**
 * Request for submitting a new boat listing by a user
 */
export interface UserSubmittedListingRequest {
  // Basic Listing Info
  title: string;
  description: string;
  price: number;
  condition?: string;

  // Boat Identification
  make: string;
  model: string;
  year: number;
  matchedBoatId?: number;
  createNewModel?: boolean;
  newBoatModel?: InlineBoatModelRequest;

  // Dimensions
  lengthOverall: number;
  beam?: number;
  draft?: number;
  displacement?: number;

  // Engine Details
  engineType?: string;
  engineMake?: string;
  engineHorsepower?: number;
  engineHours?: number;
  engineYear?: number;

  // Hull and Rig
  hullMaterial?: string;
  hullConfiguration?: string;
  rigType?: string;
  keelType?: string;

  // Accommodations
  berths?: number;
  heads?: number;
  cabins?: number;

  // Capacities
  fuelCapacity?: number;
  waterCapacity?: number;
  holdingTankCapacity?: number;

  // Location
  city: string;
  state: string;
  country: string;
  marinaId?: number;

  // Seller Contact Info
  sellerType: string;
  contactName: string;
  contactEmail: string;
  contactPhone?: string;
  showContactPublicly?: boolean;

  // Additional Features (list of short strings, e.g. ["Windlass","Bimini"])
  equipment?: string[];
  electronics?: string[];
  safety?: string[];
}

/**
 * Request for submitting a new boat model by a user
 */
export interface UserSubmittedBoatModelRequest {
  // Primary Identity
  make: string;
  model: string;

  // Production Timeline
  yearIntroduced?: number;
  yearDiscontinued?: number;

  // Basic Dimensions
  lengthOverall: number;
  lengthWaterline?: number;
  beam?: number;
  draft?: number;
  draftMinimum?: number;
  draftMaximum?: number;

  // Weight
  displacement?: number;
  ballast?: number;
  ballastType?: string;

  // Hull Configuration
  hullType?: string;
  hullMaterial?: string;
  hullConfiguration?: string;
  keelType?: string;
  keelOptions?: string;
  hullTypeDetailed?: string;
  constructionMethod?: string;

  // Sail Configuration
  rigType?: string;
  riggingTypeDetailed?: string;
  sailAreaMain?: number;
  sailAreaJib?: number;
  sailAreaTotal?: number;
  sailAreaSpinnaker?: number;
  mastHeight?: number;

  // Engine Specifications
  engineStandard?: string;
  engineMakeModel?: string;
  engineHorsepowerStandard?: number;
  engineFuelType?: string;
  engineOptions?: string;

  // Accommodations
  berths?: number;
  cabins?: number;
  heads?: number;
  showers?: number;
  interiorLayout?: string;
  galleyType?: string;

  // Capacities
  fuelCapacity?: number;
  waterCapacity?: number;
  holdingTankCapacity?: number;

  // Performance
  maxSpeed?: number;
  cruisingSpeed?: number;
  motorRange?: number;
  phrfRating?: number;

  // Designer and Builder
  designer?: string;
  designerFull?: string;
  builder?: string;
  buildQuality?: string;
  unitsBuilt?: number;
  builderHistory?: string;

  // Classification
  category?: string;
  boatType?: string;
  intendedUse?: string;
  ceCategory?: string;

  // External Data Sources
  sailboatDataUrl?: string;
  wikipediaUrl?: string;
  officialWebsite?: string;

  // Additional Notes
  historicalNotes?: string;
  notes?: string;
}

/**
 * Status information for a user submission. Backend serializes camelCase
 * (JsonNamingPolicy.CamelCase).
 */
export interface SubmissionStatusDto {
  status: string;
  submittedDate: string;
  approvedDate?: string;
  moderationNotes?: string;
  canEdit: boolean;
  canDelete: boolean;
  statusMessage?: string;
}

/**
 * User's submission summary for dashboard
 */
export interface UserSubmissionSummaryDto {
  totalListings: number;
  approvedListings: number;
  pendingListings: number;
  rejectedListings: number;
  totalBoatModels: number;
  approvedBoatModels: number;
  isVerifiedSubmitter: boolean;
  approvalsUntilTrusted: number;
}

/**
 * Response when a submission is created. Backend serializes camelCase
 * (JsonNamingPolicy.CamelCase).
 */
export interface SubmissionResultDto {
  success: boolean;
  entityId?: number;
  status?: SubmissionStatusDto;
  message: string;
  validationErrors?: Record<string, string[]>;
}

/**
 * Request for admin moderation actions
 */
export interface ModerationRequest {
  entityId: number;
  isListing?: boolean;
  notes?: string;
}

class ApiService {
  private authToken: string | null = null;
  private refreshPromise: Promise<boolean> | null = null;
  private tokenRefreshHandler: (() => Promise<boolean>) | null = null;
  // CSRF token for X-XSRF-TOKEN header on state-changing requests. Backend
  // (CsrfProtectionMiddleware) requires it on every POST/PUT/PATCH/DELETE
  // that isn't Bearer-authed and isn't on the excluded-paths list. Acquired
  // lazily from GET /api/auth/csrf-token, which sets the XSRF-TOKEN cookie
  // and returns the matching request token in the body. Cached for the
  // session; invalidated on 403 CSRF response so the next request refetches.
  private csrfToken: string | null = null;
  private csrfFetchPromise: Promise<string | null> | null = null;

  /**
   * Register a token refresh handler (called by authStore to avoid circular imports).
   * The handler should perform the actual token refresh and update all auth state.
   */
  registerTokenRefreshHandler(handler: () => Promise<boolean>) {
    this.tokenRefreshHandler = handler;
  }

  constructor() {
    if (typeof window !== 'undefined') {
      this.authToken = localStorage.getItem(LocalStorageKeys.AuthToken);
    }
  }

  /**
   * Get the fetch function - must be called at request time, not stored
   * to avoid SSR/hydration issues
   */
  private getFetch(): typeof fetch {
    if (typeof window === 'undefined') {
      throw new Error('fetch is not available during server-side rendering');
    }
    return window.fetch.bind(window);
  }

  public setAuthToken(token: string | null) {
    this.authToken = token;
    if (token) {
      localStorage.setItem(LocalStorageKeys.AuthToken, token);
      // Mirror to cookie so SSR layouts (admin/+layout.server.ts) see the JWT
      // on hard nav before client-side hydration writes the mirror.
      if (typeof document !== 'undefined') {
        document.cookie = `auth_token=${token}; path=/; samesite=strict; max-age=86400`;
      }
    } else {
      localStorage.removeItem(LocalStorageKeys.AuthToken);
      if (typeof document !== 'undefined') {
        document.cookie = 'auth_token=; path=/; max-age=0; samesite=strict';
      }
    }
  }

  public getAuthToken(): string | null {
    // Always check localStorage for the latest token as a fallback
    return this.authToken || (typeof window !== 'undefined' ? localStorage.getItem(LocalStorageKeys.AuthToken) : null);
  }

  public clearAuthToken() {
    // Drop in-memory token first so any in-flight code paths reading it
    // immediately see "logged out".
    this.authToken = null;

    // Cancel any in-flight token refresh so a stale refresh response
    // can't repopulate auth state after logout has begun. The pending
    // promise itself can still resolve, but callers won't observe it
    // through this.refreshPromise, and the registered handler is the
    // one responsible for not re-writing storage post-logout.
    this.refreshPromise = null;

    if (typeof window !== 'undefined') {
      // Clear every persisted auth artifact, not just the access token.
      localStorage.removeItem(LocalStorageKeys.AuthToken);
      localStorage.removeItem(LocalStorageKeys.RefreshToken);
      localStorage.removeItem(LocalStorageKeys.UserData);

      // Clear the auth_token cookie that admin routes mirror (see
      // routes/admin/+layout.svelte) so server-side admin guards can't
      // see a stale token after logout. Set on both root and admin
      // paths because cookies are scoped by path on read.
      document.cookie = 'auth_token=; path=/; max-age=0; samesite=strict';
      document.cookie = 'auth_token=; path=/admin; max-age=0; samesite=strict';
      // Also clear any XSRF token the backend may have issued — harmless
      // if the cookie wasn't set.
      document.cookie = 'XSRF-TOKEN=; path=/; max-age=0; samesite=strict';
    }
    // Drop the cached CSRF request token; the cookie was cleared above
    // and the next state-changing request will refetch a new pair.
    this.invalidateCsrfToken();
    // Drop every cached GET response so the next user's mount fires fresh
    // network requests instead of seeing the previous user's data.
    this.invalidateCachedGets();
  }

  public getAuthHeaders(): Record<string, string> {
    // Always check localStorage for the latest token as a fallback
    const token = this.authToken || (typeof window !== 'undefined' ? localStorage.getItem(LocalStorageKeys.AuthToken) : null);
    if (token) {
      return {
        Authorization: `Bearer ${token}`,
      };
    }
    return {};
  }

  /**
   * Lazily fetches a CSRF token from /api/auth/csrf-token and caches it.
   * Concurrent callers share the same in-flight fetch. Returns null if the
   * fetch fails — caller should still send the request and let the server
   * decide (matches backend behaviour: excluded paths + Bearer-authed
   * requests skip CSRF, so a missing token is only fatal where it is
   * required).
   *
   * Public so direct-fetch call sites (imageService, recommendationService,
   * locationIntelligenceService, pushNotifications, miscApiService,
   * authService.exportData) can attach the X-XSRF-TOKEN header without
   * routing through `request<T>`. Prefer `getCsrfHeaders()` at the call
   * site for ergonomics.
   */
  public async ensureCsrfToken(): Promise<string | null> {
    if (this.csrfToken) return this.csrfToken;
    if (this.csrfFetchPromise) return this.csrfFetchPromise;

    this.csrfFetchPromise = (async () => {
      try {
        const url = `${API_BASE_URL}/api/auth/csrf-token`;
        // The double-submit token is a plain random value, not tied to the
        // authenticated identity, so no Authorization header is needed here.
        // credentials:'same-origin' lets the browser store the XSRF-TOKEN
        // cookie the endpoint sets and echo it back on subsequent requests.
        const response = await this.getFetch()(url, {
          method: 'GET',
          credentials: 'same-origin',
          headers: { 'Accept': 'application/json' },
        });
        if (!response.ok) return null;
        const body = await response.json() as
          { success: boolean; data?: { token: string; headerName?: string } };
        if (body.success && body.data?.token) {
          this.csrfToken = body.data.token;
          return this.csrfToken;
        }
        return null;
      } catch {
        return null;
      } finally {
        this.csrfFetchPromise = null;
      }
    })();

    return this.csrfFetchPromise;
  }

  /**
   * Drop the cached CSRF token so the next state-changing request refetches.
   * Called on a 403 CSRF response so a stale cached token is replaced.
   */
  public invalidateCsrfToken(): void {
    this.csrfToken = null;
  }

  /**
   * Returns the headers a direct-fetch caller should merge into a
   * state-changing request: Authorization (if present) + X-XSRF-TOKEN
   * (if available). Awaitable; lazy-fetches the CSRF token on first use.
   * Use this from any module that bypasses `request<T>` and calls
   * `fetch()` directly — otherwise the request fails CSRF in production
   * for any cookie-authed or pre-auth flow.
   */
  public async getCsrfHeaders(): Promise<Record<string, string>> {
    const headers: Record<string, string> = {};
    const token = await this.ensureCsrfToken();
    if (token) headers['X-XSRF-TOKEN'] = token;
    return headers;
  }

  private static readonly STATE_CHANGING_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE']);

  public async request<T>(
    endpoint: string,
    options: RequestInit & { silent?: boolean } = {}
  ): Promise<ApiResponse<T>> {
    const { silent, ...fetchOptions } = options;
    // Ensure we're in browser context
    if (typeof window === 'undefined') {
      return {
        success: false,
        error: 'API calls not available during server-side rendering'
      };
    }
    
    const authHeaders = this.getAuthHeaders();

    // Don't set Content-Type for FormData - browser will set it with boundary
    const isFormData = fetchOptions.body instanceof FormData;
    const defaultHeaders: Record<string, string> = isFormData ? {} : { 'Content-Type': 'application/json' };

    const combinedHeaders: Record<string, string> = {
      ...defaultHeaders,
      ...authHeaders,
      ...(fetchOptions.headers as Record<string, string> || {}),
    };

    // For state-changing requests, attach the CSRF token. W2-4: the
    // backend now validates X-XSRF-TOKEN on EVERY state-changing call
    // regardless of auth scheme (Bearer included). The prior Bearer-bypass
    // made the defense theatre. SPA already sent the token unconditionally
    // so this is a zero-runtime-impact tightening for any caller that goes
    // through this method. Direct `fetch()` callers (see audit Wave 3) must
    // use `getCsrfHeaders()` or migrate to `request<T>`.
    const method = (fetchOptions.method ?? 'GET').toUpperCase();
    if (ApiService.STATE_CHANGING_METHODS.has(method) && !combinedHeaders['X-XSRF-TOKEN']) {
      const csrfToken = await this.ensureCsrfToken();
      if (csrfToken) {
        combinedHeaders['X-XSRF-TOKEN'] = csrfToken;
      }
    }

    // Inject a correlation id on every outgoing request so backend logs and
    // frontend error reports can be stitched together. If the caller already
    // threaded one in via options.headers (e.g. continuing a parent op) we
    // preserve it; otherwise generate a fresh one. crypto.randomUUID is
    // available in every browser we support; fall back defensively just in
    // case (older Safari before randomUUID landed).
    const CORRELATION_HEADER = 'X-Correlation-Id';
    if (!combinedHeaders[CORRELATION_HEADER]) {
      const cryptoObj: Crypto | undefined =
        typeof crypto !== 'undefined' ? crypto : undefined;
      const correlationId =
        cryptoObj && typeof cryptoObj.randomUUID === 'function'
          ? cryptoObj.randomUUID()
          : `cid-${Date.now().toString(16)}-${Math.random().toString(16).slice(2, 10)}`;
      combinedHeaders[CORRELATION_HEADER] = correlationId;
    }
    const correlationIdForLogs = combinedHeaders[CORRELATION_HEADER];

    try {
      const url = `${API_BASE_URL}${endpoint}`;

      // Retry on connection failures (502 from proxy = backend down).
      // This handles the common case where the frontend loads before the
      // backend is fully ready after a restart or database reset.
      const MAX_RETRIES = 2;
      let lastError: unknown;
      let response: Response | undefined;

      for (let attempt = 0; attempt <= MAX_RETRIES; attempt++) {
        try {
          response = await this.getFetch()(url, {
            ...fetchOptions,
            headers: combinedHeaders,
          });
          // If we got an actual HTTP response (even 502), break out of retry loop
          // Only retry on true network failures (TypeError/NetworkError)
          if (response.status !== 502 || attempt === MAX_RETRIES) break;
          // 502 = proxy couldn't reach backend, wait and retry
          await new Promise(r => setTimeout(r, 1000 * (attempt + 1)));
        } catch (fetchError) {
          lastError = fetchError;
          if (attempt < MAX_RETRIES) {
            await new Promise(r => setTimeout(r, 1000 * (attempt + 1)));
            continue;
          }
          throw fetchError;
        }
      }

      if (!response) throw lastError;

      if (!response.ok) {
        // Handle 429 Too Many Requests: parse Retry-After and stash a typed
        // RateLimitError for the initiating page to consume. Done before
        // the JSON body parse so we always capture the header even if the
        // body is empty/non-JSON (rate limiters often send empty bodies).
        if (response.status === 429) {
          const retryAfterSeconds = RateLimitError.parseRetryAfter(
            response.headers.get('Retry-After')
          );
          const rateLimitError = new RateLimitError(
            retryAfterSeconds,
            endpoint,
            `Too many requests. Try again in ${retryAfterSeconds} seconds.`
          );
          RateLimitError.record(rateLimitError);

          // Suppress the generic API-error toast for rate-limit responses;
          // callers (e.g. /login) render their own dedicated UI from the
          // stashed RateLimitError. Other callers still get statusCode 429
          // in the returned ApiResponse if they want to react.
          return {
            success: false,
            error: rateLimitError.message,
            statusCode: 429,
          };
        }

        const errorData = await response.json().catch(() => ({ message: response.statusText })) as BackendErrorResponse;
        const errorMessage = extractErrorMessage(errorData, `HTTP ${response.status}: ${response.statusText}`);
        // Prefer the server-echoed correlation id (proxies/load balancers can
        // rewrite or originate one); fall back to what we sent.
        const responseCorrelationId =
          response.headers.get(CORRELATION_HEADER) || correlationIdForLogs;
        log.error(
          `${response.status} ${endpoint} (correlationId=${responseCorrelationId}): ${errorMessage}`
        );

        if (response.status === 401) {
          // Try to refresh token if this is the first 401 and not a refresh attempt
          if (!endpoint.includes('/auth/refresh-token')) {
            const refreshSuccess = await this.attemptTokenRefresh();

            if (refreshSuccess) {
              // Retry the original request with the new token
              const retryHeaders = { ...combinedHeaders };
              const newToken = this.getAuthToken();
              if (newToken) {
                retryHeaders['Authorization'] = `Bearer ${newToken}`;
              }

              const retryResponse = await this.getFetch()(`${API_BASE_URL}${endpoint}`, {
                ...fetchOptions,
                headers: retryHeaders,
              });

              if (retryResponse.ok) {
                const retryData = await retryResponse.json();
                // Unwrap the backend's ApiResponse<T> envelope, matching the normal path (FIND-087).
                const responseData = (retryData as Record<string, unknown>)?.data;
                return {
                  success: true,
                  data: responseData as T,
                  statusCode: retryResponse.status,
                };
              }
              // If retry also fails, fall through to return error (don't force logout —
              // let the authStore's refresh retry logic handle session expiry properly)
            }
          }
          // Don't force logout or hard-redirect here — return the 401 error to the caller.
          // The authStore's proactive refresh and visibility handler will manage session lifecycle.
          // Hard redirects from here bypass authStore cleanup (SignalR, analytics, etc.)
        } else if (response.status === 403) {
          // CSRF validation failure — drop the cached token so the next
          // state-changing request refetches a fresh one from the cookie.
          if (errorData.error === 'CSRF_VALIDATION_FAILED') {
            this.invalidateCsrfToken();
          }
          // Check if this is a subscription limit error
          if (errorData.errorCode === 'subscription_limit_reached') {
            // Import the subscriptionStore dynamically to avoid circular dependency
            const { subscriptionStore } = await import('../stores/subscriptionStore.svelte');
            const limitData = errorData.data as {
              feature?: string;
              currentUsage?: number;
              limit?: number;
              suggestedPlan?: string;
              suggestedPlanName?: string;
            } | undefined;
            if (limitData && limitData.feature && typeof limitData.currentUsage === 'number' && typeof limitData.limit === 'number' && limitData.suggestedPlan) {
              subscriptionStore.handleLimitError({
                success: false,
                error: 'subscription_limit_reached',
                data: {
                  feature: limitData.feature,
                  currentUsage: limitData.currentUsage,
                  limit: limitData.limit,
                  suggestedPlan: limitData.suggestedPlan,
                  suggestedPlanName: limitData.suggestedPlanName
                }
              });
            }
          } else if (!silent) {
            // S17: a role-hierarchy denial (ROLE_HIERARCHY) carries the rule that refused
            // the action; say it instead of the generic text.
            notifications.add({
              type: 'error',
              title: 'Permission Denied',
              message: extractErrorCode(errorData) === ROLE_HIERARCHY_ERROR_CODE
                ? errorMessage
                : 'You do not have permission to perform this action.',
              duration: 5000
            });
          }
        } else {
          // Only show notification if not in silent mode
          if (!silent) {
            notifications.add({
              type: 'error',
              title: 'API Error',
              message: errorMessage,
              duration: 5000
            });
          }
        }

        // Carry the envelope's typed error (code + details) so callers can branch on
        // a machine-readable code (e.g. 409 SUBSCRIPTION_EXISTS) instead of message text.
        const errorDetails = errorDetailsFromBody(errorData);
        return {
          success: false,
          error: errorMessage,
          statusCode: response.status,
          ...(errorDetails ? { errorDetails } : {}),
        };
      }

      // Handle 204 No Content and other empty responses
      const contentType = response.headers.get('content-type');
      if (response.status === 204 || !contentType?.includes('application/json')) {
        // Catch the SvelteKit SPA-fallback trap: when the requested URL has
        // no matching backend route, the host returns 200 + text/html (the
        // `index.html` shell). Treating that as success silently masks
        // entire dead pages (the admin subscriptions panels were three
        // such pages — they rendered zeroed counters with no error toast).
        // Real backend endpoints never return text/html, so flag it loudly.
        if (response.status !== 204 && contentType?.includes('text/html')) {
          const message = `API endpoint not found (server returned SPA HTML fallback): ${endpoint}`;
          log.error(`endpoint-not-found ${endpoint} (correlationId=${correlationIdForLogs}): ${message}`);
          return {
            success: false,
            error: message,
            errorDetails: {
              code: 'ENDPOINT_NOT_FOUND',
              message,
            },
            statusCode: response.status,
          };
        }
        return {
          success: true,
          data: undefined as unknown as T,
          statusCode: response.status,
        };
      }

      const data = await response.json();

      // Handle backend's ApiResponse<T> wrapper structure
      if (response.ok && data && typeof data === 'object') {
        const hasSuccess = 'success' in data;
        const hasData = 'data' in data;

        if (hasSuccess && hasData) {
          const isSuccess = data.success;
          const responseData = data.data;
          const responseMessage = data.message;
          const responseError = data.error;
          const responseMetadata = data.metadata;
          const responseTimestamp = data.timestamp;

          let errorDetails: ApiErrorDetails | undefined;
          if (responseError && typeof responseError === 'object') {
            errorDetails = {
              code: responseError.code ?? 'UNKNOWN_ERROR',
              message: responseError.message ?? '',
              details: responseError.details,
              traceId: responseError.traceId
            };
          }

          return {
            success: isSuccess,
            data: responseData as T,
            message: responseMessage,
            error: isSuccess ? undefined : extractErrorMessage(data, response.statusText),
            errorDetails: isSuccess ? undefined : errorDetails,
            metadata: responseMetadata,
            timestamp: responseTimestamp,
            statusCode: response.status,
          };
        }
      }

      // Fallback for direct responses or non-ApiResponse structures
      return {
        success: response.ok,
        data: data as T,
        error: response.ok ? undefined : extractErrorMessage(data, response.statusText),
        statusCode: response.status,
      };
    } catch (error) {
      const message = error instanceof Error ? error.message : 'Unknown error occurred';
      log.error(
        `network failure ${endpoint} (correlationId=${correlationIdForLogs}): ${message}`
      );
      return {
        success: false,
        error: message,
        statusCode: 0,
      };
    }
  }

  // GET dedupe with a short TTL hold on resolved responses. The duplicate
  // fan-out on /app/dashboard and /app/boat-listings (T-0106) comes from
  // distinct widgets — UserMenu in AppNavbar, SavedSearchesSidebar (mounted
  // twice for desktop+mobile), the dashboard page itself — all firing the
  // same GET inside the same paint cycle but not strictly the same
  // event-loop tick. Pure in-flight dedupe missed those because the first
  // call settled before the second registered.
  //
  // The cache holds resolved promises for GET_DEDUPE_TTL_MS after settle
  // (default 5s) so the second/third caller within that window shares the
  // result. Writes invalidate via `invalidateCachedGets()` so a mutation
  // never returns stale data to a follow-up read.
  //
  // Keyed on the fully-resolved endpoint so query-string variants stay
  // distinct. Only GETs are cached — mutations always hit the network.
  private static readonly GET_DEDUPE_TTL_MS = 5_000;
  private _cachedGets: Map<string, { promise: Promise<ApiResponse<unknown>>; expiresAt: number | null }> = new Map();

  public async get<T>(endpoint: string, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    // Skip dedupe if the caller passed an AbortSignal — they expect their
    // own controller to own the request lifecycle — or asked for
    // `cache: 'no-store'`: the standard RequestInit opt-out, used for GETs
    // whose response must be minted fresh every call (an MFA setup that
    // issues a new secret, for instance). Sharing a resolved promise for
    // those would hand a second caller the first caller's secret.
    if (options?.signal || options?.cache === 'no-store') {
      return this.request<T>(endpoint, { method: 'GET', ...options });
    }

    const key = endpoint;
    const now = Date.now();
    const existing = this._cachedGets.get(key);
    if (existing) {
      // In-flight (expiresAt === null) — always join. Resolved within TTL — share.
      if (existing.expiresAt === null || existing.expiresAt > now) {
        return existing.promise as Promise<ApiResponse<T>>;
      }
      // Expired — drop and refetch.
      this._cachedGets.delete(key);
    }

    const entry: { promise: Promise<ApiResponse<unknown>>; expiresAt: number | null } = {
      promise: Promise.resolve({ success: false } as ApiResponse<unknown>),
      expiresAt: null,
    };
    const promise = this.request<T>(endpoint, { method: 'GET', ...options })
      .then((response) => {
        // Only cache successful responses. A 401/500 must not be served to
        // the next caller from cache — that would mask transient failures
        // and prevent retry-on-mount patterns from recovering.
        if (response.success) {
          entry.expiresAt = Date.now() + ApiService.GET_DEDUPE_TTL_MS;
        } else {
          this._cachedGets.delete(key);
        }
        return response;
      })
      .catch((err) => {
        this._cachedGets.delete(key);
        throw err;
      });
    entry.promise = promise as Promise<ApiResponse<unknown>>;
    this._cachedGets.set(key, entry);
    return promise;
  }

  /**
   * Drop cached GET responses whose key matches the predicate. Call after a
   * mutation so the next read fires a fresh request. Pass no argument to
   * clear the entire cache (used by auth state changes / logout).
   */
  public invalidateCachedGets(predicate?: (endpoint: string) => boolean): void {
    if (!predicate) {
      this._cachedGets.clear();
      return;
    }
    for (const key of Array.from(this._cachedGets.keys())) {
      if (predicate(key)) {
        this._cachedGets.delete(key);
      }
    }
  }

  public async post<T>(endpoint: string, data?: unknown, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.mutate<T>(endpoint, {
      method: 'POST',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async put<T>(endpoint: string, data?: unknown, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.mutate<T>(endpoint, {
      method: 'PUT',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async patch<T>(endpoint: string, data?: unknown, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.mutate<T>(endpoint, {
      method: 'PATCH',
      body: data ? JSON.stringify(data) : undefined,
      ...options,
    });
  }

  public async delete<T>(endpoint: string, options?: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    return this.mutate<T>(endpoint, { method: 'DELETE', ...options });
  }

  /**
   * Sends a state-changing request and drops every deduped GET afterwards,
   * success or failure. The 5 s dedupe window otherwise outlives a write:
   * favoriting on the listings page and opening the detail page inside
   * that window re-served the pre-write favorites list and rendered the
   * boat as not saved. Dropping on failure too is deliberate — a 4xx from
   * a conflicting write means the cached view is already stale.
   */
  private async mutate<T>(endpoint: string, options: RequestInit & { silent?: boolean }): Promise<ApiResponse<T>> {
    try {
      return await this.request<T>(endpoint, options);
    } finally {
      this.invalidateCachedGets();
    }
  }

  /**
   * Canonical reader for paged-list endpoints — per T-0677, every
   * `/api/boats/*` and `/api/listings/*` list endpoint returns
   * `ApiResponse<PagedResult<T>>`. `getPaged<T>` performs the GET, unwraps
   * the envelope, and throws an `ApiError` when `success` is false. Callers
   * see a clean `PagedResult<T>` and can treat empty results uniformly via
   * `result.items` / `result.totalCount`.
   *
   * Use this helper for any paged-list consumer. Do NOT pair it with
   * defensive "shape detect both bare and wrapped" branches — the backend
   * contract is the canonical envelope.
   */
  public async getPaged<T>(
    endpoint: string,
    params?: Record<string, string | number | boolean | string[] | number[] | undefined | null>,
    options?: RequestInit & { silent?: boolean }
  ): Promise<PagedResult<T>> {
    let url = endpoint;
    if (params) {
      const search = new URLSearchParams();
      for (const [key, value] of Object.entries(params)) {
        if (value === undefined || value === null || value === '') continue;
        if (Array.isArray(value)) {
          // Multi-select filter params (makes, hullMaterials, ...) are sent
          // as repeated `key=v1&key=v2` so model binding picks up
          // `List<string>` correctly on the backend (T-W6-3).
          for (const item of value) {
            if (item === undefined || item === null || item === '') continue;
            search.append(key, String(item));
          }
        } else {
          search.append(key, String(value));
        }
      }
      const qs = search.toString();
      if (qs) {
        url = endpoint.includes('?') ? `${endpoint}&${qs}` : `${endpoint}?${qs}`;
      }
    }

    const response = await this.get<PagedResult<T>>(url, options);
    if (!response.success || !response.data) {
      const message =
        response.errorDetails?.message ||
        response.error ||
        `Paged request to ${endpoint} failed`;
      throw new ApiError(message, response.statusCode ?? 0, {
        errorCode: response.errorDetails?.code,
      });
    }
    return response.data;
  }

  // Sailboat listings endpoints

  /**
   * Search boat listings (actual boats for sale) - uses /api/listings
   * For simple query parameter search
   */
  async searchBoatListings(
    searchRequest: BoatSearchRequest,
    options?: { signal?: AbortSignal }
  ): Promise<ApiResponse<PagedResult<BoatListing>>> {
    const params = new URLSearchParams();

    Object.entries(searchRequest).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        if (Array.isArray(value)) {
          // Handle array parameters
          value.forEach(item => params.append(key, item.toString()));
        } else {
          params.append(key, value.toString());
        }
      }
    });

    // Threading the AbortSignal through bypasses the GET dedupe cache so an
    // aborted-then-resuperseded fetch never serves a stale cached promise to
    // a follow-up search (T-0446).
    return this.get<PagedResult<BoatListing>>(
      `/api/listings?${params.toString()}`,
      options?.signal ? { signal: options.signal } : undefined
    );
  }

  /**
   * Advanced search for boat listings with comprehensive filtering (POST request)
  /**
   * Search boat models/specifications - uses /api/boats
   */
  async searchBoats(searchRequest: BoatSearchRequest): Promise<ApiResponse<PagedResult<Boat>>> {
    const params = new URLSearchParams();

    Object.entries(searchRequest).forEach(([key, value]) => {
      if (value !== undefined && value !== null && value !== '') {
        if (Array.isArray(value)) {
          // Handle array parameters
          value.forEach(item => params.append(key, item.toString()));
        } else {
          params.append(key, value.toString());
        }
      }
    });

    // The server reads the text-search term as `search` (BoatSearchRequest.Search);
    // callers pass it as `query`/`searchTerm`, which the backend silently ignored.
    const rawSearch = (searchRequest as Record<string, unknown>).query ?? (searchRequest as Record<string, unknown>).searchTerm;
    if (typeof rawSearch === 'string' && rawSearch !== '' && !params.has('search')) {
      params.delete('query');
      params.delete('searchTerm');
      params.append('search', rawSearch);
    }

    // Per T-0677: /api/boats returns the canonical ApiResponse<PagedResult<Boat>>
    // envelope. The shared get() method auto-unwraps it via the request() layer.
    return this.get<PagedResult<Boat>>(`/api/boats?${params.toString()}`);
  }

  /**
   * Get a specific sailboat listing by ID
   */
  async getBoatListing(id: number, userLocation?: string): Promise<ApiResponse<BoatListing>> {
    const params = userLocation ? `?userLocation=${encodeURIComponent(userLocation)}` : '';
    return this.get<BoatListing>(`/api/listings/${id}${params}`);
  }

  async getBoat(id: number, userLocation?: string): Promise<ApiResponse<Boat>> {
    const params = userLocation ? `?userLocation=${encodeURIComponent(userLocation)}` : '';
    return this.get<Boat>(`/api/boats/${id}${params}`);
  }

  /**
   * Get images for a specific boat model
   */
  async getBoatModelImages(boatId: number): Promise<ApiResponse<PagedResult<BoatImage>>> {
    return this.get<PagedResult<BoatImage>>(`/api/boats/${boatId}/images`);
  }

  /**
   * Get all current listings for a specific boat model - Discovery feature
   */
  async getBoatListings(boatId: number, page = 1, pageSize = 20): Promise<ApiResponse<PagedResult<BoatListing>>> {
    const params = new URLSearchParams({
      page: page.toString(),
      pageSize: pageSize.toString()
    });
    return this.get<PagedResult<BoatListing>>(`/api/boats/${boatId}/listings?${params.toString()}`);
  }

  /**
   * Search listings by make and model with optional fuzzy matching
   * Used by Find Listings feature to find both linked and unlinked listings
   */
  async searchListingsByMakeModel(
    make: string,
    model: string,
    page = 1,
    pageSize = 20,
    includeFuzzy = true
  ): Promise<ApiResponse<PagedResult<BoatListing>>> {
    const params = new URLSearchParams({
      make,
      model,
      page: page.toString(),
      pageSize: pageSize.toString(),
      includeFuzzy: includeFuzzy.toString()
    });
    return this.get<PagedResult<BoatListing>>(`/api/boats/search-listings?${params.toString()}`);
  }

  /**
   * Get filter options for boat listings (makes, locations, etc.)
   */
  async getBoatListingFilterOptions(): Promise<ApiResponse<FilterOptions>> {
    return this.get<FilterOptions>('/api/listings/filter-options');
  }

  // Comparison endpoints
  async compareBoats(request: BoatComparisonRequest): Promise<ApiResponse<BoatComparisonResult>> {
    return this.post<BoatComparisonResult>('/api/boats/compare', request);
  }

  // Compare boat listings (for BoatListings, not Boat models)
  async compareListings(boatIds: number[], userLocation?: string): Promise<ApiResponse<BoatListingComparisonResult>> {
    return this.post<BoatListingComparisonResult>('/api/listings/compare', { boatIds, userLocation });
  }

  // Real LLM-generated comparison narrative (Pro-gated)
  async getListingComparisonAnalysis(boatIds: number[]): Promise<ApiResponse<BoatListingComparisonAnalysis>> {
    return this.post<BoatListingComparisonAnalysis>('/api/listings/compare/analysis', { boatIds });
  }

  // Market analysis endpoints
  async getMarketAnalysis(request: MarketAnalysisRequest): Promise<ApiResponse<MarketAnalysisResult>> {
    return this.post<MarketAnalysisResult>('/api/boats/market-analysis', request);
  }

  // Deal analysis endpoints
  async getDealAnalysis(boatId: number): Promise<ApiResponse<DealAnalysisResult>> {
    return this.get<DealAnalysisResult>(`/api/listings/${boatId}/deal-analysis`);
  }

  /**
   * Batch deal-analysis lookup. Replaces the N+1 fan-out previously fired
   * by /app/deals (one GET per visible listing). One POST, per-id access
   * status so the UI can distinguish:
   *   - Allowed     → render the deal card
   *   - DeniedTier  → render upgrade CTA instead of "no deals"
   *   - NotFound    → listing disappeared between search and analysis
   * The backend performs one auth check + one DB roundtrip for the batch.
   */
  async getDealAnalysesBatch(listingIds: number[]): Promise<ApiResponse<DealAnalysisBatchResponse>> {
    return this.post<DealAnalysisBatchResponse>('/api/listings/deal-analyses-batch', { listingIds });
  }

  /**
   * Canonical deal-score buckets sourced from the backend
   * (Constants/DealScoreThresholds.cs). Drives the /app/deals filter dropdown
   * and the BoatCard deal-score badge so thresholds stay in lockstep with the
   * deal-analysis engine and search filters. Result is cached for the lifetime
   * of the SPA — these values are static config, not per-request data.
   */
  async getDealScoreThresholds(): Promise<ApiResponse<DealScoreThreshold[]>> {
    if (this._dealScoreThresholdsPromise) return this._dealScoreThresholdsPromise;
    // Backend returns ApiResponse<PagedResult<DealScoreThreshold>>; unwrap to the
    // items array so the /app/deals filter dropdown + BoatCard badge work.
    const p = this.get<PagedResult<DealScoreThreshold>>('/api/deal-score-thresholds')
      .then((r) => ({ ...r, data: r.data?.items ?? (r.success ? [] : undefined) }) as ApiResponse<DealScoreThreshold[]>);
    this._dealScoreThresholdsPromise = p;
    // Drop the cache if the request fails so a later caller can retry.
    p.then((r) => { if (!r.data) this._dealScoreThresholdsPromise = null; })
     .catch(() => { this._dealScoreThresholdsPromise = null; });
    return p;
  }
  private _dealScoreThresholdsPromise: Promise<ApiResponse<DealScoreThreshold[]>> | null = null;

  // Boat specifications endpoints

  /**
   * Update boat specifications manually (Admin only)
   */
  async updateBoatSpecs(id: number, specs: Partial<Boat>): Promise<ApiResponse<Boat>> {
    return this.put<Boat>(`/api/boats/specifications/${id}`, specs);
  }

  /**
   * Trigger boat specifications scraping for a specific boat model
   */
  async triggerBoatSpecsScraping(id: number, request: TriggerScrapingRequest): Promise<ApiResponse<ScraperRun>> {
    return this.post<ScraperRun>(`/api/boats/specifications/${id}/scrape`, request);
  }

  /**
   * Bulk trigger boat specifications scraping for multiple boat models
   */
  async bulkTriggerBoatSpecsScraping(request: BulkScrapingRequest): Promise<ApiResponse<BulkScrapingResponse>> {
    return this.post<BulkScrapingResponse>('/api/boats/specifications/bulk-scrape', request);
  }

  // Price history endpoints
  async getPriceHistory(boatId: number): Promise<ApiResponse<PagedResult<PriceHistory>>> {
    return this.get<PagedResult<PriceHistory>>(`/api/listings/${boatId}/price-history`);
  }

  async getWatchScrapeStatus(boatId: number): Promise<ApiResponse<WatchScrapeStatus>> {
    return this.get<WatchScrapeStatus>(`/api/listings/${boatId}/watch-status`);
  }

  async forceRescrape(boatId: number): Promise<ApiResponse<{ message: string }>> {
    return this.post<{ message: string }>(`/api/listings/${boatId}/force-rescrape`);
  }

  // Similar boats endpoints
  async getSimilarBoats(boatId: number): Promise<ApiResponse<PagedResult<BoatListing>>> {
    return this.get<PagedResult<BoatListing>>(`/api/listings/${boatId}/similar`);
  }

  async pauseAlertSubscription(id: number, until?: string | null): Promise<ApiResponse<AlertSubscription>> {
    const result = await this.post<AlertSubscription>(`/api/alert-subscriptions/${id}/pause`, { until });
    this.invalidateCachedGets((key) => key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  async resumeAlertSubscription(id: number): Promise<ApiResponse<AlertSubscription>> {
    const result = await this.post<AlertSubscription>(`/api/alert-subscriptions/${id}/resume`, {});
    this.invalidateCachedGets((key) => key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  // Travel cost calculation
  async calculateTravelCost(boatId: number, travelRequest: GetTravelAnalysisRequest): Promise<ApiResponse<TravelAnalysisDto>> {
    return this.post<TravelAnalysisDto>(`/api/boats/${boatId}/travel-cost`, travelRequest);
  }

  // Favorites management
  async addToFavorites(boatListingId: number, notes?: string): Promise<ApiResponse<{ success: boolean; message: string }>> {
    // Always send a body - ASP.NET Core requires it when Content-Type is application/json
    const bodyContent = notes && notes.trim() !== '' ? notes : null;

    return this.request<{ success: boolean; message: string }>(`/api/listings/${boatListingId}/favorite`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(bodyContent),
    });
  }

  async removeFromFavorites(boatListingId: number): Promise<ApiResponse<{ success: boolean; message: string }>> {
    return this.delete<{ success: boolean; message: string }>(`/api/listings/${boatListingId}/favorite`);
  }

  // Boat model favorites (for boat models/specifications, not listings)
  async addBoatModelToFavorites(boatId: number, notes?: string): Promise<ApiResponse<{ success: boolean; message: string }>> {
    // Always send a body - ASP.NET Core requires it when Content-Type is application/json
    const bodyContent = notes && notes.trim() !== '' ? notes : null;

    return this.request<{ success: boolean; message: string }>(`/api/boats/${boatId}/favorite`, {
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
      },
      body: JSON.stringify(bodyContent),
    });
  }

  async removeBoatModelFromFavorites(boatId: number): Promise<ApiResponse<{ success: boolean; message: string }>> {
    return this.delete<{ success: boolean; message: string }>(`/api/boats/${boatId}/favorite`);
  }

  async getFavoriteBoatModels(page: number = 1, pageSize: number = 20): Promise<ApiResponse<PagedResult<FavoriteBoatModelDto>>> {
    const params = new URLSearchParams({
      page: page.toString(),
      pageSize: pageSize.toString(),
    });

    return this.request<PagedResult<FavoriteBoatModelDto>>(`/api/favorites/models?${params.toString()}`, {
      method: 'GET'
    });
  }

  /**
   * Authenticated binary download. Unlike request()/get() (which parse the
   * canonical JSON envelope), this returns the raw response body as a Blob —
   * for File()-returning endpoints (PDF / Excel / CSV exports, invoices). It
   * carries the Bearer token + CSRF, so it works for [Authorize] routes where
   * a bare window.open() would 401. On a non-2xx it reads the JSON error body.
   * Callers trigger the actual download (createObjectURL + anchor click).
   */
  async downloadFile(
    endpoint: string,
    options?: { method?: string; body?: unknown }
  ): Promise<ApiResponse<Blob>> {
    if (typeof window === 'undefined') {
      return { success: false, error: 'API calls not available during server-side rendering' };
    }
    try {
      const method = (options?.method ?? 'GET').toUpperCase();
      const headers: Record<string, string> = { ...this.getAuthHeaders() };
      const init: RequestInit = { method, headers, credentials: 'same-origin' };
      if (options?.body !== undefined) {
        headers['Content-Type'] = 'application/json';
        init.body = JSON.stringify(options.body);
      }
      if (ApiService.STATE_CHANGING_METHODS.has(method)) {
        const csrf = await this.ensureCsrfToken();
        if (csrf) headers['X-XSRF-TOKEN'] = csrf;
      }
      const response = await this.getFetch()(`${API_BASE_URL}${endpoint}`, init);
      if (!response.ok) {
        const errorData = await response.json().catch(() => ({ message: response.statusText })) as BackendErrorResponse;
        return {
          success: false,
          error: extractErrorMessage(errorData, `HTTP ${response.status}: ${response.statusText}`),
          statusCode: response.status,
        };
      }
      return { success: true, data: await response.blob(), statusCode: response.status };
    } catch (error) {
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Unknown error occurred',
        statusCode: 0,
      };
    }
  }

  // Export functionality
  async exportBoats(request: ExportRequest): Promise<ApiResponse<Blob>> {
    return this.downloadFile('/api/listings/export', { method: 'POST', body: request });
  }

  // Price trending and historical data
  // Per T-0677: backend now returns ApiResponse<PagedResult<PriceTrendPoint>>.
  // Callers receive a PagedResult<PriceTrendPoint> via getPaged().
  async getPriceTrends(
    make?: string,
    model?: string,
    lengthRange?: string,
    timeRange?: string
  ): Promise<PagedResult<PriceTrendPoint>> {
    return this.getPaged<PriceTrendPoint>('/api/boats/price-trends', {
      make,
      model,
      lengthRange,
      timeRange,
    });
  }

  // Market statistics and insights
  async getMarketStats(): Promise<ApiResponse<unknown>> {
    return this.get<unknown>('/api/listings/market-stats');
  }

  // Market analysis endpoints
  async getMarketTrends(days: number, segment?: string, location?: string): Promise<ApiResponse<unknown>> {
    const params = new URLSearchParams({ days: days.toString() });
    if (segment) params.append('segment', segment);
    if (location) params.append('location', location);
    return this.get<unknown>(`/api/market/trends?${params.toString()}`);
  }

  async getPricePredictions(request: { make?: string; model?: string; lengthFeet?: number; year?: number; timeHorizon?: string; boatListingId?: number }): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/market/price-predictions', request);
  }

  async getMarketSegmentsWithMetrics(): Promise<ApiResponse<unknown>> {
    return this.get<unknown>('/api/market/segment-metrics?includeMetrics=true');
  }

  async getDemandAnalysis(request: { category?: string; timeRangeMonths?: number; includeTrends?: boolean }): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/market/demand-analysis', request);
  }

  async getCompetitiveAnalysisMarket(request: { make?: string; category?: string; location?: string; topCompetitors?: number }): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/market/competitive-analysis', request);
  }

  async getInventoryAnalysis(location?: string, manufacturer?: string): Promise<ApiResponse<unknown>> {
    const params = new URLSearchParams();
    if (location) params.append('location', location);
    if (manufacturer) params.append('manufacturer', manufacturer);
    const query = params.toString();
    return this.get<unknown>(`/api/market/inventory-analysis${query ? '?' + query : ''}`);
  }

  async getSeasonalPatterns(years: string = '3', category?: string): Promise<ApiResponse<unknown>> {
    const params = new URLSearchParams({ years });
    if (category) params.append('category', category);
    return this.get<unknown>(`/api/market/seasonal-patterns?${params.toString()}`);
  }

  async getMarketOpportunities(request: { category?: string; location?: string; budget?: number; budgetRange?: number; investmentType?: string }): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/market/opportunities', request);
  }

  async getMarketSentiment(days: number, category?: string): Promise<ApiResponse<unknown>> {
    const params = new URLSearchParams({ days: days.toString() });
    if (category) params.append('category', category);
    return this.get<unknown>(`/api/market/sentiment?${params.toString()}`);
  }

  async exportMarketReport(request: { format: 'pdf' | 'excel' | 'csv'; includeCharts?: boolean; includeForecasts?: boolean; timeRangeMonths?: number }): Promise<ApiResponse<Blob>> {
    // /api/market/export returns File() bytes — use the blob path, not post()
    // which routes through request()'s JSON parser and discards the body.
    return this.downloadFile('/api/market/export', { method: 'POST', body: request });
  }

  // Dashboard endpoints
  async getDashboard(silent = true): Promise<ApiResponse<UserDashboard>> {
    return this.get<UserDashboard>('/api/dashboard', { silent });
  }

  async getFavorites(page: number = 1, pageSize: number = 20): Promise<ApiResponse<PagedResult<FavoriteBoatDto>>> {
    const params = new URLSearchParams({
      page: page.toString(),
      pageSize: pageSize.toString(),
    });

    return this.get<PagedResult<FavoriteBoatDto>>(`/api/favorites?${params.toString()}`);
  }

  async getSavedSearches(silent = true): Promise<ApiResponse<PagedResult<SavedSearchDto>>> {
    return this.get<PagedResult<SavedSearchDto>>('/api/saved-searches', { silent });
  }

  async createSavedSearch(request: CreateSavedSearchRequest): Promise<ApiResponse<SavedSearchDto>> {
    const result = await this.post<SavedSearchDto>('/api/saved-searches', request);
    this.invalidateCachedGets((key) => key.startsWith('/api/saved-searches'));
    return result;
  }

  async updateSavedSearch(id: number, request: CreateSavedSearchRequest): Promise<ApiResponse<SavedSearchDto>> {
    const result = await this.put<SavedSearchDto>(`/api/saved-searches/${id}`, request);
    this.invalidateCachedGets((key) => key.startsWith('/api/saved-searches'));
    return result;
  }

  async runSavedSearch(id: number, page = 1, pageSize = 20): Promise<ApiResponse<PagedResult<BoatListing>>> {
    return this.post<PagedResult<BoatListing>>(`/api/saved-searches/${id}/run?page=${page}&pageSize=${pageSize}`);
  }

  async deleteSavedSearch(id: number): Promise<ApiResponse<string>> {
    const result = await this.delete<string>(`/api/saved-searches/${id}`);
    this.invalidateCachedGets((key) => key.startsWith('/api/saved-searches'));
    return result;
  }

  async toggleSavedSearchAlert(searchId: number, enabled: boolean, frequency?: string): Promise<ApiResponse<{ success: boolean; alertEnabled: boolean; alertId?: number; message?: string }>> {
    const result = await this.post<{ success: boolean; alertEnabled: boolean; alertId?: number; message?: string }>(`/api/saved-searches/${searchId}/alerts`, { enabled, frequency: frequency || 'daily' });
    this.invalidateCachedGets((key) => key.startsWith('/api/saved-searches') || key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  async updateSavedSearchAlertFrequency(searchId: number, frequency: string): Promise<ApiResponse<UpdateAlertFrequencyResultDto>> {
    const result = await this.patch<UpdateAlertFrequencyResultDto>(`/api/saved-searches/${searchId}/alerts/frequency`, { frequency });
    this.invalidateCachedGets((key) => key.startsWith('/api/saved-searches') || key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  async getUserAnalytics(silent = true): Promise<ApiResponse<UserAnalytics>> {
    return this.get<UserAnalytics>('/api/dashboard/analytics', { silent });
  }

  async getRecommendations(silent = true): Promise<ApiResponse<DashboardRecommendationDto[]>> {
    // Backend returns ApiResponse<PagedResult<RecommendationDto>>; unwrap to the
    // items array so the dashboard store's array consumption keeps working.
    const r = await this.get<PagedResult<DashboardRecommendationDto>>('/api/dashboard/recommendations', { silent });
    return { ...r, data: r.data?.items ?? (r.success ? [] : undefined) } as ApiResponse<DashboardRecommendationDto[]>;
  }

  async getRecentViews(limit: number = 5, silent = true): Promise<ApiResponse<RecentlyViewedBoatDto[]>> {
    return this.get<RecentlyViewedBoatDto[]>(`/api/dashboard/recent-views?limit=${limit}`, { silent });
  }

  async getDashboardActivityTimeline(limit: number = 10, silent = true): Promise<ApiResponse<DashboardActivityResponse>> {
    return this.get<DashboardActivityResponse>(`/api/dashboard/activity?limit=${limit}`, { silent });
  }

  // Journey / The Voyage
  // See DTOs/Journey/*.cs on the backend. Phase 1 exposes the paginated feed;
  // later phases add /summary, /milestones, /insights, /thread/{key}, /boat/{id}.

  async getJourney(
    params: JourneyQueryParams = {},
    silent = true
  ): Promise<ApiResponse<JourneyResponse>> {
    const qs = new URLSearchParams();
    if (params.since) qs.set('since', params.since);
    if (params.until) qs.set('until', params.until);
    if (params.types && params.types.length > 0) {
      // Backend parses JourneyEventType by name (case-insensitive), so send names.
      const names = params.types
        .map((t) => JourneyEventTypeNames[t])
        .filter(Boolean)
        .join(',');
      if (names) qs.set('types', names);
    }
    if (params.threadKey) qs.set('threadKey', params.threadKey);
    if (typeof params.boatId === 'number') qs.set('boatId', String(params.boatId));
    if (params.cursor) qs.set('cursor', params.cursor);
    if (typeof params.limit === 'number') qs.set('limit', String(params.limit));
    const query = qs.toString();
    return this.get<JourneyResponse>(`/api/journey${query ? '?' + query : ''}`, { silent });
  }

  async getJourneySummary(silent = true): Promise<ApiResponse<JourneySummary>> {
    return this.get<JourneySummary>('/api/journey/summary', { silent });
  }

  async getJourneyMilestones(silent = true): Promise<ApiResponse<JourneyMilestone[]>> {
    return this.get<JourneyMilestone[]>('/api/journey/milestones', { silent });
  }

  async getJourneyInsights(silent = true): Promise<ApiResponse<JourneyInsights>> {
    return this.get<JourneyInsights>('/api/journey/insights', { silent });
  }

  async getJourneyThread(threadKey: string, silent = true): Promise<ApiResponse<JourneyResponse>> {
    return this.get<JourneyResponse>(`/api/journey/thread/${encodeURIComponent(threadKey)}`, { silent });
  }

  async getJourneyForBoat(boatId: number, silent = true): Promise<ApiResponse<JourneyResponse>> {
    return this.get<JourneyResponse>(`/api/journey/boat/${boatId}`, { silent });
  }

  async createVoyageShare(
    displayName?: string | null,
    silent = true
  ): Promise<ApiResponse<import('../types/journey').VoyageShareResponse>> {
    return this.post<import('../types/journey').VoyageShareResponse>(
      '/api/journey/share',
      { displayName: displayName ?? null },
      { silent }
    );
  }

  async revokeVoyageShare(token: string, silent = true): Promise<ApiResponse<boolean>> {
    return this.delete<boolean>(`/api/journey/share/${encodeURIComponent(token)}`, { silent });
  }

  async getPublicVoyageSnapshot(
    token: string,
    silent = true
  ): Promise<ApiResponse<import('../types/journey').VoyageSnapshotPayload>> {
    return this.get<import('../types/journey').VoyageSnapshotPayload>(
      `/api/journey/public/${encodeURIComponent(token)}`,
      { silent }
    );
  }

  // Sailing Atlas
  // Knowledge codex, glossary, interactive labs, historical atlas, and the
  // rank / XP progression layer. See DTOs/Atlas/*.cs on the backend.
  // Phase 0 exposes pillars + topics + progress. Later phases add entry
  // reader, quiz grading, mark-as-read, and the Ask-the-Bosun semantic Q&A.

  async getAtlasPillars(silent = true): Promise<ApiResponse<import('../types/atlas').PillarDto[]>> {
    return this.get<import('../types/atlas').PillarDto[]>('/api/atlas/pillars', { silent });
  }

  async getAtlasTopics(
    pillarSlug: string,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').TopicDto[]>> {
    return this.get<import('../types/atlas').TopicDto[]>(
      `/api/atlas/pillars/${encodeURIComponent(pillarSlug)}/topics`,
      { silent }
    );
  }

  async getAtlasProgress(
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').UserAtlasProgressDto>> {
    return this.get<import('../types/atlas').UserAtlasProgressDto>('/api/atlas/progress', { silent });
  }

  async getAtlasPillar(
    pillarSlug: string,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').PillarDto>> {
    return this.get<import('../types/atlas').PillarDto>(
      `/api/atlas/pillars/${encodeURIComponent(pillarSlug)}`,
      { silent }
    );
  }

  async getAtlasEntries(
    pillarSlug: string,
    opts: { topicSlug?: string; limit?: number } = {},
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').CodexEntryCardDto[]>> {
    const qs = new URLSearchParams();
    if (opts.topicSlug) qs.set('topicSlug', opts.topicSlug);
    if (typeof opts.limit === 'number') qs.set('limit', String(opts.limit));
    const query = qs.toString();
    return this.get<import('../types/atlas').CodexEntryCardDto[]>(
      `/api/atlas/pillars/${encodeURIComponent(pillarSlug)}/entries${query ? '?' + query : ''}`,
      { silent }
    );
  }

  async getAtlasEntry(
    slug: string,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').CodexEntryDto>> {
    return this.get<import('../types/atlas').CodexEntryDto>(
      `/api/atlas/entries/${encodeURIComponent(slug)}`,
      { silent }
    );
  }

  async markAtlasEntryRead(
    slug: string,
    secondsSpent: number
  ): Promise<ApiResponse<import('../types/atlas').MarkReadResultDto>> {
    return this.post<import('../types/atlas').MarkReadResultDto>(
      `/api/atlas/entries/${encodeURIComponent(slug)}/read`,
      { secondsSpent }
    );
  }

  async toggleAtlasBookmark(
    slug: string
  ): Promise<ApiResponse<{ isBookmarked: boolean }>> {
    return this.post<{ isBookmarked: boolean }>(
      `/api/atlas/entries/${encodeURIComponent(slug)}/bookmark`,
      {}
    );
  }

  async getAtlasGlossary(
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').GlossaryTermDto[]>> {
    return this.get<import('../types/atlas').GlossaryTermDto[]>('/api/atlas/glossary', { silent });
  }

  async recordAtlasGlossaryHover(
    termSlug: string
  ): Promise<ApiResponse<{ newlyLearned: boolean }>> {
    return this.post<{ newlyLearned: boolean }>(
      `/api/atlas/glossary/${encodeURIComponent(termSlug)}/hover`,
      {}
    );
  }

  async getAtlasQuiz(
    quizSlug: string,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').QuizDto>> {
    return this.get<import('../types/atlas').QuizDto>(
      `/api/atlas/quizzes/${encodeURIComponent(quizSlug)}`,
      { silent }
    );
  }

  async gradeAtlasQuiz(
    quizSlug: string,
    submission: import('../types/atlas').QuizSubmissionDto
  ): Promise<ApiResponse<import('../types/atlas').QuizGradeResultDto>> {
    return this.post<import('../types/atlas').QuizGradeResultDto>(
      `/api/atlas/quizzes/${encodeURIComponent(quizSlug)}/grade`,
      submission
    );
  }

  async getAtlasLoreForBoat(
    boatId: number,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').BoatLoreDto>> {
    return this.get<import('../types/atlas').BoatLoreDto>(
      `/api/atlas/for-boat/${boatId}`,
      { silent }
    );
  }

  async getAtlasConstellation(
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').ConstellationEntryDto[]>> {
    return this.get<import('../types/atlas').ConstellationEntryDto[]>(
      '/api/atlas/entries/all',
      { silent }
    );
  }

  async getAtlasHistoryData(
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').HistoryAtlasDataDto>> {
    return this.get<import('../types/atlas').HistoryAtlasDataDto>(
      '/api/atlas/history',
      { silent }
    );
  }

  async completeAtlasLab(
    labSlug: string,
    scorePct: number
  ): Promise<ApiResponse<import('../types/atlas').LabCompletionResultDto>> {
    return this.post<import('../types/atlas').LabCompletionResultDto>(
      `/api/atlas/labs/${encodeURIComponent(labSlug)}/complete`,
      { scorePct }
    );
  }

  /** W9-1: list all published interactive labs (paged envelope). */
  async getAtlasLabs(
    page = 1,
    pageSize = 50
  ): Promise<PagedResult<import('../types/atlas').AtlasLabSummaryDto>> {
    return this.getPaged<import('../types/atlas').AtlasLabSummaryDto>(
      '/api/atlas/labs',
      { page, pageSize }
    );
  }

  /** W9-1: fetch a single lab by slug, including caller's per-lab state. */
  async getAtlasLab(
    slug: string,
    silent = true
  ): Promise<ApiResponse<import('../types/atlas').AtlasLabDetailDto>> {
    return this.get<import('../types/atlas').AtlasLabDetailDto>(
      `/api/atlas/labs/${encodeURIComponent(slug)}`,
      { silent }
    );
  }

  async dockAtHistoricalPort(
    portId: number
  ): Promise<ApiResponse<import('../types/atlas').HistoryInteractionResultDto>> {
    return this.post<import('../types/atlas').HistoryInteractionResultDto>(
      `/api/atlas/history/ports/${portId}/dock`,
      {}
    );
  }

  async exploreHistoricalVoyage(
    voyageId: number
  ): Promise<ApiResponse<import('../types/atlas').HistoryInteractionResultDto>> {
    return this.post<import('../types/atlas').HistoryInteractionResultDto>(
      `/api/atlas/history/voyages/${voyageId}/explore`,
      {}
    );
  }

  async askBosun(
    question: string
  ): Promise<ApiResponse<{
    question: string;
    answer: string;
    citations: Array<{
      codexEntryId: number;
      slug: string;
      title: string;
      summary: string;
      relevanceScore: number;
    }>;
  }>> {
    return this.post('/api/atlas/bosun/ask', { question });
  }

  async recordBoatView(boatListingId: number): Promise<ApiResponse<object>> {
    return this.post<object>(`/api/listings/${boatListingId}/view`);
  }

  async updateUserPreferences(preferences: DashboardUserPreferencesDto): Promise<ApiResponse<DashboardUserPreferencesDto>> {
    // Dedicated settings endpoint (returns the saved state). NOT the flat
    // /api/dashboard/preferences binder, which only accepts search-filter fields
    // and silently dropped this nested payload.
    return this.put<DashboardUserPreferencesDto>('/api/dashboard/preferences/settings', preferences);
  }

  async getSettingsPreferences(): Promise<ApiResponse<DashboardUserPreferencesDto>> {
    return this.get<DashboardUserPreferencesDto>('/api/dashboard/preferences/settings');
  }

  /**
   * Create a "boats similar to my favorites" alert (Pro+ feature). The backend computes
   * semantic similarity against the user's favorited listings above the given threshold.
   */
  async createSimilarToFavoritesAlert(
    similarityThreshold: number
  ): Promise<ApiResponse<{ success: boolean; message?: string; alertId?: number }>> {
    return this.post<{ success: boolean; message?: string; alertId?: number }>(
      '/api/listings/favorites/alerts/similar',
      { similarityThreshold }
    );
  }

  // Admin endpoints

  async testScraper(id: number, testUrl?: string): Promise<ApiResponse<ScraperTestResult>> {
    return this.post<ScraperTestResult>(`/api/scrapers/${id}/test`, { testUrl });
  }

  async testScraperUrl(scraperId: number, url: string): Promise<ApiResponse<ScraperTestResult>> {
    return this.post<ScraperTestResult>(`/api/scrapers/${scraperId}/test`, { testUrl: url });
  }

  async runScraper(id: number, options?: ScraperRunOptions): Promise<ApiResponse<ScraperRunResult>> {
    return this.post<ScraperRunResult>(`/api/scrapers/${id}/run`, { Options: options });
  }

  async runAllScrapers(options?: ScraperRunOptions): Promise<ApiResponse<ScraperRunResult[]>> {
    return this.post<ScraperRunResult[]>('/api/scrapers/run-all', { options });
  }

  async toggleScraper(id: number, isActive: boolean): Promise<ApiResponse<ScraperConfiguration>> {
    return this.post<ScraperConfiguration>(`/api/scrapers/${id}/toggle`, { isActive });
  }

  async getScraperHealth(id: number): Promise<ApiResponse<HealthComponentDto>> {
    return this.get<HealthComponentDto>(`/api/scrapers/${id}/health`);
  }

  async autoDetectScraper(websiteUrl: string): Promise<ApiResponse<ScraperConfiguration>> {
    return this.post<ScraperConfiguration>('/api/scrapers/auto-detect', { websiteUrl });
  }

  async exploreWebsite(startingUrl: string, options?: ExploreWebsiteOptions): Promise<ApiResponse<ExploreWebsiteResponse>> {
    return this.post<ExploreWebsiteResponse>('/api/scrapers/explore', { startingUrl, ...options });
  }

  async getScraperRuns(
    scraperId: number,
    page: number = 1,
    pageSize: number = 20
  ): Promise<ApiResponse<PagedResult<ScraperRun>>> {
    const params = new URLSearchParams({
      page: String(page),
      pageSize: String(pageSize)
    });
    return this.get<PagedResult<ScraperRun>>(`/api/scrapers/${scraperId}/runs?${params.toString()}`);
  }

  async getScraperRun(runId: number): Promise<ApiResponse<ScraperRun>> {
    return this.get<ScraperRun>(`/api/scrapers/runs/${runId}`);
  }

  async getScraperTemplates(): Promise<ApiResponse<ScraperTemplate[]>> {
    return this.get<ScraperTemplate[]>('/api/scrapers/templates');
  }

  async createScraperTemplate(template: Omit<ScraperTemplate, 'id' | 'createdAt' | 'updatedAt'>): Promise<ApiResponse<ScraperTemplate>> {
    return this.post<ScraperTemplate>('/api/scrapers/templates', template);
  }

  async updateScraperTemplate(id: number, template: Partial<ScraperTemplate>): Promise<ApiResponse<ScraperTemplate>> {
    return this.put<ScraperTemplate>(`/api/scrapers/templates/${id}`, template);
  }

  async deleteScraperTemplate(id: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/scrapers/templates/${id}`);
  }

  async getScraperStatistics(scraperId: number, days: number = 30): Promise<ApiResponse<ScraperStatistics[]>> {
    return this.get<ScraperStatistics[]>(`/api/scrapers/${scraperId}/statistics?days=${days}`);
  }

  async getScraperPerformanceMetrics(scraperId: number): Promise<ApiResponse<ScraperPerformanceMetrics>> {
    return this.get<ScraperPerformanceMetrics>(`/api/scrapers/${scraperId}/performance`);
  }

  async bulkScraperOperation(request: BulkScraperOperationRequest): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/scrapers/bulk', request);
  }

  // Legacy scheduling endpoints removed - use enhanced versions in ENHANCED SCHEDULING SYSTEM ENDPOINTS section

  async getDataQualityMetrics(): Promise<ApiResponse<DataQualityMetrics>> {
    return this.get<DataQualityMetrics>('/api/admin/analytics/quality');
  }

  /**
   * List alert subscriptions for the current user, optionally filtered by kind.
   */
  async getAlertSubscriptions(kind?: AlertSubscriptionKind, silent = true): Promise<ApiResponse<PagedResult<AlertSubscription>>> {
    const params = kind != null ? `?kind=${kind}` : '';
    return this.get<PagedResult<AlertSubscription>>(`/api/alert-subscriptions${params}`, { silent });
  }

  /**
   * Alert trigger/match history (newest first), optionally scoped to a single
   * subscription. Backs the alerts page "Match History" view + CSV export.
   */
  async getAlertHistory(
    alertId?: number,
    page = 1,
    pageSize = 50
  ): Promise<PagedResult<import('../types/notifications').PriceAlertHistoryDto>> {
    return this.getPaged<import('../types/notifications').PriceAlertHistoryDto>(
      '/api/alert-subscriptions/history',
      { alertId, page, pageSize }
    );
  }

  async createAlertSubscription(request: CreateAlertSubscriptionRequest): Promise<ApiResponse<AlertSubscription>> {
    const result = await this.post<AlertSubscription>('/api/alert-subscriptions', request);
    this.invalidateCachedGets((key) => key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  async getAlertSubscription(id: number): Promise<ApiResponse<AlertSubscription>> {
    return this.get<AlertSubscription>(`/api/alert-subscriptions/${id}`);
  }

  async updateAlertSubscription(id: number, request: UpdateAlertSubscriptionRequest): Promise<ApiResponse<AlertSubscription>> {
    const result = await this.patch<AlertSubscription>(`/api/alert-subscriptions/${id}`, request);
    this.invalidateCachedGets((key) => key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  async deleteAlertSubscription(id: number): Promise<ApiResponse<string>> {
    const result = await this.delete<string>(`/api/alert-subscriptions/${id}`);
    this.invalidateCachedGets((key) => key.startsWith('/api/alert-subscriptions'));
    return result;
  }

  /**
   * Monitoring summary for the alerts page header: grouped counts of
   * watched boats / saved searches / smart-discovery subscriptions,
   * 7-day rolling match count, and the caller's effective tier limits.
   *
   * The backend populates {@link TierLimits.smartDiscoveriesEnabled} from
   * {@link SubscriptionLimits.CanUseAI}, which is true for admins, Pro,
   * and Enterprise tiers. Admin/Pro callers see `null` for the
   * `maxWatchedBoats` / `maxSavedSearches` unlimited markers.
   */
  async getMonitoringSummary(): Promise<ApiResponse<MonitoringSummary>> {
    return this.get<MonitoringSummary>('/api/alert-subscriptions/summary', { silent: true });
  }

  // Favorite alert endpoints

  /**
   * Create a price drop alert for a favorite boat
   */
  async createFavoriteAlert(favoriteId: number): Promise<ApiResponse<{ alertId: number; message?: string }>> {
    return this.post<{ alertId: number; message?: string }>(`/api/listings/favorites/${favoriteId}/alert`);
  }

  /**
   * Delete the alert associated with a favorite boat
   */
  async deleteFavoriteAlert(favoriteId: number): Promise<ApiResponse<void>> {
    return this.delete<void>(`/api/listings/favorites/${favoriteId}/alert`);
  }

  // Notification Preferences
  async getNotificationPreferences(): Promise<ApiResponse<NotificationPreferencesDto>> {
    return this.get<NotificationPreferencesDto>('/api/notifications/preferences');
  }

  /**
   * PUT preferences. The backend handler (UpdateNotificationPreferencesRequest)
   * binds to a request DTO where every field is nullable, so callers can send
   * partial updates — flipping a single toggle (e.g. autoWatchFavorites)
   * doesn't require resending the whole preferences blob.
   */
  async updateNotificationPreferences(
    preferences: Partial<NotificationPreferencesDto>
  ): Promise<ApiResponse<NotificationPreferencesDto>> {
    return this.put<NotificationPreferencesDto>('/api/notifications/preferences', preferences);
  }

  // Push Subscription Management. Routes through /api/push/* — the canonical
  // surface in PushSubscriptionController. The wire shape on
  // /api/push/subscribe and /api/push/subscriptions is PushSubscriptionResponse;
  // DeviceDto mirrors that shape (id, endpoint, userAgent, isActive,
  // lastSeenAt, createdAt) so UI fields render correctly.
  async registerDevice(request: DeviceRegistrationRequest): Promise<ApiResponse<DeviceDto>> {
    return this.post<DeviceDto>('/api/push/subscribe', request);
  }

  async getUserDevices(): Promise<ApiResponse<DeviceDto[]>> {
    return this.get<DeviceDto[]>('/api/push/subscriptions');
  }

  /**
   * Unsubscribe a Web Push subscription. The backend's DELETE /api/push/unsubscribe
   * endpoint expects a JSON body with the subscription's `endpoint` URL — not a
   * subscriptionId query param.
   */
  async removeDeviceByEndpoint(endpoint: string): Promise<ApiResponse<{ disabled: number }>> {
    return this.delete<{ disabled: number }>('/api/push/unsubscribe', {
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ endpoint })
    });
  }

  async testDeviceNotification(_deviceId: number): Promise<ApiResponse<NotificationTestResponse>> {
    return this.post<NotificationTestResponse>('/api/push/test');
  }

  async testPushNotification(_message: string): Promise<ApiResponse<NotificationTestResponse>> {
    return this.post<NotificationTestResponse>('/api/push/test');
  }

  // Admin Analytics endpoints
  async getAdminOverview(): Promise<ApiResponse<AdminAnalyticsOverview>> {
    return this.get<AdminAnalyticsOverview>('/api/admin/analytics/overview');
  }

  async getAdminScraperAnalytics(): Promise<ApiResponse<ScraperAnalyticsDto[]>> {
    return this.get<ScraperAnalyticsDto[]>('/api/admin/analytics/scrapers');
  }

  async getAdminQualityAnalytics(): Promise<ApiResponse<DataQualityAnalyticsDto>> {
    return this.get<DataQualityAnalyticsDto>('/api/admin/analytics/quality');
  }

  async getAdminPerformanceAnalytics(): Promise<ApiResponse<PerformanceAnalyticsDto>> {
    return this.get<PerformanceAnalyticsDto>('/api/admin/analytics/performance');
  }

  async getScraperPerformance(scraperId: number, hours: number = 24): Promise<ApiResponse<ScraperPerformanceData>> {
    return this.get<ScraperPerformanceData>(`/api/admin/analytics/scrapers/${scraperId}/performance?hours=${hours}`);
  }

  async getSystemMetrics(): Promise<ApiResponse<import('$lib/types/analytics').SystemMetricsSnapshot>> {
    return this.get<import('$lib/types/analytics').SystemMetricsSnapshot>(
      '/api/admin/analytics/system/metrics'
    );
  }

  async getAdminSystemStatusSidebar(): Promise<
    ApiResponse<import('$lib/types/adminSystemStatus').SidebarSystemStatus>
  > {
    return this.get<import('$lib/types/adminSystemStatus').SidebarSystemStatus>(
      '/api/admin/system-status/sidebar'
    );
  }

  // Scheduling system endpoints

  // Job Management
  async getScheduledJobs(filters?: ScheduleFilterRequest): Promise<ApiResponse<PagedResult<ScheduledJob>>> {
    const queryString = filters ? '?' + new URLSearchParams(filters as Record<string, string>).toString() : '';
    return this.get<PagedResult<ScheduledJob>>(`/api/admin/schedule/jobs${queryString}`);
  }

  async getScheduledJob(jobId: number): Promise<ApiResponse<ScheduledJob>> {
    return this.get<ScheduledJob>(`/api/admin/schedule/jobs/${jobId}`);
  }

  async createScheduledJob(job: CreateScheduledJobRequest): Promise<ApiResponse<ScheduledJob>> {
    // Ensure startTime is set - backend requires it (non-nullable DateTime)
    const jobWithDefaults = {
      ...job,
      startTime: job.startTime || new Date().toISOString()
    };
    return this.post<ScheduledJob>('/api/admin/schedule/jobs', jobWithDefaults);
  }

  async updateScheduledJob(jobId: number, job: UpdateScheduledJobRequest): Promise<ApiResponse<ScheduledJob>> {
    return this.put<ScheduledJob>(`/api/admin/schedule/jobs/${jobId}`, job);
  }

  async deleteScheduledJob(jobId: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/admin/schedule/jobs/${jobId}`);
  }

  async executeJobNow(jobId: number): Promise<ApiResponse<string>> {
    return this.post<string>(`/api/admin/schedule/jobs/${jobId}/start`);
  }

  // Batch Operations
  async updateJobStatuses(jobIds: number[], status: string): Promise<ApiResponse<string>> {
    return this.put<string>('/api/admin/schedule/jobs/bulk-update', { jobIds, status });
  }

  async bulkDeleteJobs(jobIds: number[]): Promise<ApiResponse<string>> {
    return this.delete<string>('/api/admin/schedule/jobs/bulk-delete', {
      body: JSON.stringify({ jobIds }),
      headers: { 'Content-Type': 'application/json' }
    });
  }

  async bulkRescheduleJobs(jobIds: number[], newTime: string): Promise<ApiResponse<string>> {
    return this.put<string>('/api/admin/schedule/jobs/bulk-reschedule', { jobIds, newTime });
  }

  // Job Executions
  async getJobExecutions(jobId?: number): Promise<ApiResponse<PagedResult<ScheduledJobExecution>>> {
    const endpoint = jobId ? `/api/admin/schedule/executions?jobId=${jobId}` : '/api/admin/schedule/executions';
    return this.get<PagedResult<ScheduledJobExecution>>(endpoint);
  }

  async getJobExecution(executionId: number): Promise<ApiResponse<ScheduledJobExecution>> {
    return this.get<ScheduledJobExecution>(`/api/admin/schedule/executions/${executionId}`);
  }

  async cancelJobExecution(executionId: number): Promise<ApiResponse<string>> {
    return this.post<string>(`/api/admin/schedule/executions/${executionId}/cancel`);
  }

  async stopJobExecution(executionId: number, reason?: string): Promise<ApiResponse<{ success: boolean; message: string }>> {
    const endpoint = reason
      ? `/api/admin/schedule/executions/${executionId}/stop?reason=${encodeURIComponent(reason)}`
      : `/api/admin/schedule/executions/${executionId}/stop`;
    return this.post<{ success: boolean; message: string }>(endpoint);
  }

  async clearStaleExecutions(jobId: number): Promise<ApiResponse<{ success: boolean; clearedCount: number; message: string }>> {
    return this.post<{ success: boolean; clearedCount: number; message: string }>(`/api/admin/schedule/jobs/${jobId}/clear-stale`);
  }

  // Template Management
  async getScheduleTemplates(includeSystem?: boolean): Promise<ApiResponse<ScheduleTemplate[]>> {
    const endpoint = includeSystem !== undefined ? `/api/admin/schedule/templates?includeSystem=${includeSystem}` : '/api/admin/schedule/templates';
    return this.get<ScheduleTemplate[]>(endpoint);
  }

  async getScheduleTemplate(templateId: number): Promise<ApiResponse<ScheduleTemplate>> {
    return this.get<ScheduleTemplate>(`/api/admin/schedule/templates/${templateId}`);
  }

  async createScheduleTemplate(template: Omit<ScheduleTemplate, 'id' | 'createdAt' | 'createdDate' | 'modifiedDate'>): Promise<ApiResponse<ScheduleTemplate>> {
    return this.post<ScheduleTemplate>('/api/admin/schedule/templates', template);
  }

  async updateScheduleTemplate(templateId: number, template: Partial<ScheduleTemplate>): Promise<ApiResponse<ScheduleTemplate>> {
    return this.put<ScheduleTemplate>(`/api/admin/schedule/templates/${templateId}`, template);
  }

  async deleteScheduleTemplate(templateId: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/admin/schedule/templates/${templateId}`);
  }

  async createJobFromTemplate(templateId: number, overrides: Partial<CreateScheduledJobRequest>): Promise<ApiResponse<ScheduledJob>> {
    return this.post<ScheduledJob>(`/api/admin/schedule/templates/${templateId}/create-job`, overrides);
  }

  // Conflict Detection and Resolution
  async getScheduleConflicts(includeResolved?: boolean): Promise<ApiResponse<PagedResult<ScheduleConflict>>> {
    const endpoint = includeResolved !== undefined ? `/api/admin/schedule/conflicts?includeResolved=${includeResolved}` : '/api/admin/schedule/conflicts';
    return this.get<PagedResult<ScheduleConflict>>(endpoint);
  }

  async resolveConflict(conflictId: number, resolution: ConflictResolutionRequest): Promise<ApiResponse<string>> {
    return this.post<string>(`/api/admin/schedule/conflicts/${conflictId}/resolve`, resolution);
  }

  async autoResolveConflicts(jobId?: number): Promise<ApiResponse<ConflictResolutionResponse>> {
    const endpoint = jobId ? `/api/admin/schedule/conflicts/auto-resolve?jobId=${jobId}` : '/api/admin/schedule/conflicts/auto-resolve';
    return this.post<ConflictResolutionResponse>(endpoint);
  }

  // Analytics and Reporting
  async getScheduleAnalytics(fromDate?: string, toDate?: string): Promise<ApiResponse<ScheduleAnalytics>> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const queryString = params.toString();
    return this.get<ScheduleAnalytics>(`/api/admin/schedule/analytics${queryString ? '?' + queryString : ''}`);
  }

  async getScheduleHealthStatus(): Promise<ApiResponse<SystemHealthDto>> {
    return this.get<SystemHealthDto>('/api/admin/schedule/health');
  }

  async getPerformanceMetrics(jobId?: number, days?: number): Promise<ApiResponse<PerformanceAnalyticsDto>> {
    const params = new URLSearchParams();
    if (jobId) params.append('jobId', jobId.toString());
    if (days) params.append('days', days.toString());
    const queryString = params.toString();
    return this.get<PerformanceAnalyticsDto>(`/api/admin/schedule/performance${queryString ? '?' + queryString : ''}`);
  }

  async getScheduleReports(reportType: string, fromDate?: string, toDate?: string): Promise<ApiResponse<ScheduleReportDto>> {
    const params = new URLSearchParams({ reportType });
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    return this.get<ScheduleReportDto>(`/api/admin/schedule/reports?${params.toString()}`);
  }

  async getSystemCapacity(): Promise<ApiResponse<SystemCapacityDto>> {
    return this.get<SystemCapacityDto>('/api/admin/schedule/system/capacity');
  }

  // Schedule Management
  async optimizeSchedule(request?: ScheduleOptimizationResult): Promise<ApiResponse<ScheduleOptimizationResult>> {
    return this.post<ScheduleOptimizationResult>('/api/admin/schedule/optimize', request || {});
  }

  // Dashboard Data
  async getScheduleDashboard(): Promise<ApiResponse<ScheduleDashboardData>> {
    return this.get<ScheduleDashboardData>('/api/admin/schedule/dashboard');
  }

  // Full Job Details (includes execution history and metrics)
  async getScheduledJobWithDetails(jobId: number): Promise<ApiResponse<ScheduledJob>> {
    return this.get<ScheduledJob>(`/api/admin/schedule/jobs/${jobId}/enhanced`);
  }

  // Job Control Operations
  async startJob(jobId: number): Promise<ApiResponse<JobStateChangeResponse>> {
    return this.post<JobStateChangeResponse>(`/api/admin/schedule/jobs/${jobId}/start`);
  }

  async pauseJob(jobId: number): Promise<ApiResponse<JobStateChangeResponse>> {
    return this.post<JobStateChangeResponse>(`/api/admin/schedule/jobs/${jobId}/pause`);
  }

  async resumeJob(jobId: number): Promise<ApiResponse<JobStateChangeResponse>> {
    return this.post<JobStateChangeResponse>(`/api/admin/schedule/jobs/${jobId}/resume`);
  }

  async cancelJob(jobId: number): Promise<ApiResponse<JobStateChangeResponse>> {
    return this.post<JobStateChangeResponse>(`/api/admin/schedule/jobs/${jobId}/cancel`);
  }

  async retryJob(jobId: number): Promise<ApiResponse<JobStateChangeResponse>> {
    return this.post<JobStateChangeResponse>(`/api/admin/schedule/jobs/${jobId}/retry`);
  }

  // Conflict Resolution (enhanced)
  async resolveScheduleConflict(conflictId: number, request: ConflictResolutionRequest): Promise<ApiResponse<ConflictResolutionResponse>> {
    return this.post<ConflictResolutionResponse>(`/api/admin/schedule/conflicts/${conflictId}/resolve`, request);
  }

  // Real-time Operations
  async getLiveScheduleStatus(): Promise<ApiResponse<ScheduleDashboardData>> {
    return this.get<ScheduleDashboardData>('/api/admin/schedule/live-status');
  }

  async getJobProgress(jobId: number): Promise<ApiResponse<{ jobId: number; progress: number; status: string; message?: string }>> {
    return this.get<{ jobId: number; progress: number; status: string; message?: string }>(`/api/admin/schedule/jobs/${jobId}/progress`);
  }

  // Maintenance and Utilities
  async cleanupCompletedJobs(olderThanDays: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/admin/schedule/cleanup/completed?days=${olderThanDays}`);
  }

  async archiveOldJobs(olderThanDays: number): Promise<ApiResponse<string>> {
    return this.post<string>(`/api/admin/schedule/archive?days=${olderThanDays}`);
  }

  async recalculateJobMetrics(jobId?: number): Promise<ApiResponse<string>> {
    const endpoint = jobId ? `/api/admin/schedule/recalculate-metrics?jobId=${jobId}` : '/api/admin/schedule/recalculate-metrics';
    return this.post<string>(endpoint);
  }

  async rebuildScheduleIndex(): Promise<ApiResponse<string>> {
    return this.post<string>('/api/admin/schedule/rebuild-index');
  }

  async validateScheduleIntegrity(): Promise<ApiResponse<ScheduleIntegrityResult>> {
    return this.get<ScheduleIntegrityResult>('/api/admin/schedule/validate-integrity');
  }

  // Health System endpoints
  async getSystemHealth(): Promise<ApiResponse<SystemHealthDto>> {
    return this.get<SystemHealthDto>('/api/health/system');
  }

  async getDatabaseHealth(): Promise<ApiResponse<HealthComponentDto>> {
    return this.get<HealthComponentDto>('/api/health/database');
  }

  async getScrapersHealth(): Promise<ApiResponse<HealthComponentDto>> {
    return this.get<HealthComponentDto>('/api/health/scrapers');
  }

  // Health check endpoint
  async healthCheck(): Promise<ApiResponse<{ status: string; timestamp: string }>> {
    return this.get<{ status: string; timestamp: string }>('/api/health');
  }

  async getLlmHealth(): Promise<ApiResponse<LlmHealthStatus>> {
    return this.get<LlmHealthStatus>('/api/health/llm');
  }

  // LLM analysis endpoints

  /**
   * Analyze boat condition using AI from images and description
   */
  async analyzeBoatCondition(
    boatId: number,
    request: ConditionAnalysisRequest
  ): Promise<ApiResponse<BoatConditionAnalysis | ListingAnalysisTicket>> {
    return this.post<BoatConditionAnalysis | ListingAnalysisTicket>(`/api/boats/${boatId}/condition-analysis`, request);
  }

  /**
   * Generate comprehensive market prediction analysis for a boat. Returns
   * a DealAnalysisResult on 200 (cached) or a ListingAnalysisTicket on 202
   * (analysis enqueued; subscribe via SignalR for completion).
   */
  async generateMarketPrediction(boatId: number): Promise<ApiResponse<DealAnalysisResult | ListingAnalysisTicket>> {
    return this.post<DealAnalysisResult | ListingAnalysisTicket>(`/api/boats/${boatId}/market-prediction`, {});
  }

  /**
   * Generate intelligent negotiation strategy for boat purchase
   */
  async generateNegotiationStrategy(
    boatId: number,
    request: NegotiationStrategyRequest
  ): Promise<ApiResponse<NegotiationStrategy | ListingAnalysisTicket>> {
    return this.post<NegotiationStrategy | ListingAnalysisTicket>(`/api/boats/${boatId}/negotiation-strategy`, request);
  }

  /**
   * Verify listing authenticity and detect potential fraud
   */
  async checkListingAuthenticity(boatId: number): Promise<ApiResponse<ListingAuthenticityScore | ListingAnalysisTicket>> {
    return this.post<ListingAuthenticityScore | ListingAnalysisTicket>(`/api/boats/${boatId}/authenticity-check`, {});
  }

  /**
   * Process natural language search query with intelligent parsing
   */
  async processNaturalLanguageSearch(
    request: NaturalLanguageSearchRequest
  ): Promise<ApiResponse<NaturalLanguageSearchResult>> {
    return this.post<NaturalLanguageSearchResult>('/api/boats/natural-language-search', request);
  }

  /**
   * Check LLM service health and model availability
   */
  async checkLLMHealth(): Promise<ApiResponse<LLMHealthStatus>> {
    return this.get<LLMHealthStatus>('/api/boats/llm/health');
  }

  async attemptTokenRefresh(): Promise<boolean> {
    // Deduplicate concurrent refresh attempts - if a refresh is already in-flight,
    // all callers share the same promise instead of firing parallel refresh requests
    if (this.refreshPromise) {
      return this.refreshPromise;
    }

    if (!this.tokenRefreshHandler) {
      return false;
    }

    this.refreshPromise = this.tokenRefreshHandler();
    try {
      return await this.refreshPromise;
    } finally {
      this.refreshPromise = null;
    }
  }

  // Python Scraper Service API methods
  
  /**
   * Get Python scraper service health status
   */
  async getPythonServiceHealth(): Promise<ApiResponse<{
    service: string;
    timestamp: string;
    version: string;
    overallStatus: string;
    components: {
      database: { status: string; details: string };
      flaresolverr: { status: string; details: string };
      llm: { status: string; details: string };
      scrapers: { status: string; activeRuns: number; details: string };
    };
  }>> {
    return this.get('/api/scrapers/python-health');
  }

  /**
   * Get Python service logs with filtering
   */
  async getPythonServiceLogs(filters: {
    level?: string;
    logger?: string;
    runId?: string;
    workerId?: string;
    timeRange?: string;
    search?: string;
    maxEntries?: number;
  } = {}): Promise<ApiResponse<{
    logs: Array<{
      id: string;
      timestamp: string;
      level: string;
      message: string;
      logger: string;
      runId?: number;
      workerId?: string;
      extra?: Record<string, unknown>;
    }>;
    total: number;
    filtered: number;
  }>> {
    const params = new URLSearchParams();
    Object.entries(filters).forEach(([key, value]) => {
      if (value !== undefined && value !== null) {
        params.append(key, value.toString());
      }
    });
    
    const queryString = params.toString();
    const endpoint = `/api/scrapers/python-logs${queryString ? `?${queryString}` : ''}`;
    
    return this.get<{
      logs: Array<{
        id: string;
        timestamp: string;
        level: string;
        message: string;
        logger: string;
        runId?: number;
        workerId?: string;
        extra?: Record<string, unknown>;
      }>;
      total: number;
      filtered: number;
    }>(endpoint);
  }

  /**
   * Get Python workers status. Backend returns a `{ workers: [...] }` envelope
   * with snake_case fields per ScraperPythonController.cs.
   */
  async getPythonWorkers(): Promise<ApiResponse<{
    workers: Array<{
      worker_id: string;
      scraper_id: number;
      status: string;
      created_at: string;
      last_used: string;
      total_requests: number;
      successful_requests: number;
      failed_requests: number;
      current_url: string;
      session_type: string;
    }>;
  }>> {
    return this.get('/api/scrapers/python-workers');
  }

  /**
   * Start a Python worker for a specific scraper. Backend returns snake_case
   * session metadata for SignalR subscription.
   */
  async startPythonWorker(scraperId: number, targetUrls: string[]): Promise<ApiResponse<{
    success: boolean;
    message: string;
    session_id?: string;
    worker_id?: string;
    scraper_id?: number;
  }>> {
    return this.post(
      `/api/scrapers/python-workers/${scraperId}/start`,
      { targetUrls }
    );
  }

  /**
   * Stop a Python worker for a specific scraper
   */
  async stopPythonWorker(scraperId: number): Promise<ApiResponse<{
    success: boolean;
    message: string;
  }>> {
    return this.post<{
      success: boolean;
      message: string;
    }>(`/api/scrapers/python-workers/${scraperId}/stop`);
  }

  /**
   * Get Python worker status for a specific scraper
   */
  async getPythonWorkerStatus(scraperId: number): Promise<ApiResponse<{
    workerId?: string;
    status: string;
    runId?: number;
    currentUrl?: string;
    itemsProcessed: number;
    errorCount: number;
    startTime?: string;
    lastActivity?: string;
  }>> {
    return this.get<{
      workerId?: string;
      status: string;
      runId?: number;
      currentUrl?: string;
      itemsProcessed: number;
      errorCount: number;
      startTime?: string;
      lastActivity?: string;
    }>(`/api/scrapers/python-workers/${scraperId}/status`);
  }

  /**
   * Test LLM text generation via Python service
   */
  async testPythonLlmTextGeneration(request: {
    prompt: string;
    maxTokens?: number;
    temperature?: number;
  }): Promise<ApiResponse<{
    response: string;
    model: string;
    tokens_used: number;
    response_time: number;
    error?: string;
  }>> {
    return this.post<{
      response: string;
      model: string;
      tokens_used: number;
      response_time: number;
      error?: string;
    }>('/api/scrapers/python-llm/generate-text', request);
  }

  /**
   * Test LLM data extraction via Python service
   */
  async testPythonLlmDataExtraction(request: {
    html: string;
    extractionTemplate: string;
  }): Promise<ApiResponse<{
    extracted_data: Record<string, unknown>;
    confidence: number;
    model: string;
    tokens_used: number;
    response_time: number;
    error?: string;
  }>> {
    return this.post<{
      extracted_data: Record<string, unknown>;
      confidence: number;
      model: string;
      tokens_used: number;
      response_time: number;
      error?: string;
    }>('/api/scrapers/python-llm/extract-data', request);
  }

  /**
   * Export Python service logs
   */
  async exportPythonServiceLogs(filters: {
    level?: string;
    logger?: string;
    runId?: string;
    workerId?: string;
    timeRange?: string;
    search?: string;
    format?: 'json' | 'txt';
  } = {}): Promise<ApiResponse<Blob>> {
    const params = new URLSearchParams();
    Object.entries(filters).forEach(([key, value]) => {
      if (value !== undefined && value !== null) {
        params.append(key, value.toString());
      }
    });
    
    const queryString = params.toString();
    const endpoint = `/api/scrapers/python-logs/export${queryString ? `?${queryString}` : ''}`;
    
    return this.request<Blob>(endpoint, {
      method: 'GET',
      headers: {
        'Accept': filters.format === 'txt' ? 'text/plain' : 'application/json'
      }
    });
  }

  async pauseScraperRun(runId: number): Promise<ApiResponse<{ success: boolean; message: string }>> {
    return this.post<{ success: boolean; message: string }>(`/api/scrapers/runs/${runId}/pause`);
  }

  async resumeScraperRun(runId: number): Promise<ApiResponse<{ success: boolean; message: string }>> {
    return this.post<{ success: boolean; message: string }>(`/api/scrapers/runs/${runId}/resume`);
  }

  async stopScraperRun(runId: number): Promise<ApiResponse<{ success: boolean; runId: number; status: string; message: string }>> {
    return this.post<{ success: boolean; runId: number; status: string; message: string }>(`/api/scrapers/runs/${runId}/cancel`);
  }

  async cancelAllRuns(): Promise<ApiResponse<{ success: boolean; cancelledCount: number; message: string }>> {
    return this.post<{ success: boolean; cancelledCount: number; message: string }>(`/api/scrapers/runs/cancel-all`);
  }

  async forceCancelRun(runId: number): Promise<ApiResponse<{ success: boolean; runId: number; previousStatus: string; status: string; message: string }>> {
    return this.post<{ success: boolean; runId: number; previousStatus: string; status: string; message: string }>(`/api/scrapers/runs/${runId}/force-cancel`);
  }

  async forceCancelAllRuns(): Promise<ApiResponse<{ success: boolean; cancelledCount: number; message: string }>> {
    return this.post<{ success: boolean; cancelledCount: number; message: string }>(`/api/scrapers/runs/force-cancel-all`);
  }

  async bulkWorkerAction(workerIds: number[], action: string, targetUrls?: string[]): Promise<ApiResponse<BulkWorkerActionResult>> {
    try {
      const promises = workerIds.map(workerId => {
        switch (action) {
          case 'start':
            return this.startPythonWorker(workerId, targetUrls || []);
          case 'stop':
            return this.stopPythonWorker(workerId);
          default:
            return Promise.resolve({ success: false, error: `Unknown action: ${action}` });
        }
      });

      const results = await Promise.allSettled(promises);
      const successCount = results.filter(r =>
        r.status === 'fulfilled' &&
        typeof r.value === 'object' &&
        r.value !== null &&
        'success' in r.value &&
        r.value.success
      ).length;
      const failCount = results.length - successCount;

      return {
        success: successCount > 0,
        data: {
          successful: successCount,
          failed: failCount,
          total: workerIds.length,
          action: action,
          message: `${action} operation: ${successCount}/${workerIds.length} workers successful`
        }
      };
    } catch (error) {
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Bulk operation failed',
        statusCode: 0
      };
    }
  }

  async stopAllPythonWorkers(): Promise<ApiResponse<BulkWorkerActionResponse>> {
    return this.post<BulkWorkerActionResponse>('/api/scrapers/python-workers/stop-all');
  }

  async pauseAllPythonWorkers(): Promise<ApiResponse<{ success: boolean; message: string; supported: false; alternative: string }>> {
    return this.post(`/api/scrapers/python-workers/pause-all`);
  }

  async resumeAllPythonWorkers(): Promise<ApiResponse<{ success: boolean; message: string; supported: false; alternative: string }>> {
    return this.post(`/api/scrapers/python-workers/resume-all`);
  }

  async getPythonWorkerSummary(): Promise<ApiResponse<PythonWorkerSummary>> {
    try {
      const workersResponse = await this.getPythonWorkers();
      if (!workersResponse.success || !workersResponse.data) {
        return {
          success: false,
          error: workersResponse.error || 'Failed to get workers data',
          statusCode: workersResponse.statusCode
        };
      }

      const workers = workersResponse.data.workers ?? [];
      const running = workers.filter((w) => w.status === 'running').length;
      const idle = workers.filter((w) => w.status === 'idle').length;
      const errored = workers.filter((w) => w.status === 'error').length;
      const stopped = workers.length - running - idle - errored;
      const totalItemsProcessed = workers.reduce((sum, w) => sum + (w.successful_requests ?? 0), 0);
      const totalErrors = workers.reduce((sum, w) => sum + (w.failed_requests ?? 0), 0);
      const totalRequests = workers.reduce((sum, w) => sum + (w.total_requests ?? 0), 0);
      const summary: PythonWorkerSummary = {
        total: workers.length,
        running,
        idle,
        stopped,
        errored,
        totalItemsProcessed,
        totalErrors,
        averageSuccessRate: totalRequests > 0 ? totalItemsProcessed / totalRequests : 0
      };

      return {
        success: true,
        data: summary
      };
    } catch (error) {
      return {
        success: false,
        error: error instanceof Error ? error.message : 'Failed to get worker summary',
        statusCode: 0
      };
    }
  }

  async getMarketInsights(): Promise<ApiResponse<MarketStatsResponse>> {
    return this.get<MarketStatsResponse>('/api/market/insights');
  }

  async getPythonWorkerPerformanceMetrics(scraperId?: number, hours: number = 24): Promise<ApiResponse<ScraperAnalyticsDto>> {
    if (scraperId) {
      return this.get<ScraperAnalyticsDto>(`/api/scrapers/${scraperId}/metrics?days=${Math.ceil(hours / 24)}`);
    }
    return this.getLiveStats() as Promise<ApiResponse<ScraperAnalyticsDto>>;
  }

  // Real-time monitoring
  async getActiveScraperRuns(): Promise<ApiResponse<ScraperRun[]>> {
    return this.get<ScraperRun[]>('/api/scrapers/active-runs');
  }

  async getScraperSystemMetrics(): Promise<ApiResponse<SystemMetrics>> {
    return this.get<SystemMetrics>('/api/scrapers/system-metrics');
  }

  async getLiveStats(): Promise<ApiResponse<LiveStatsDto>> {
    return this.get<LiveStatsDto>('/api/scrapers/live-stats');
  }

  // Basic scraper management endpoints
  async getScrapers(): Promise<ApiResponse<PagedResult<ScraperConfiguration>>> {
    return this.get<PagedResult<ScraperConfiguration>>('/api/scrapers');
  }

  async getScraper(scraperId: number): Promise<ApiResponse<ScraperConfiguration>> {
    return this.get<ScraperConfiguration>(`/api/scrapers/${scraperId}`);
  }

  async createScraper(scraperData: CreateScraperRequest | Partial<ScraperConfiguration> | Record<string, unknown>): Promise<ApiResponse<ScraperConfiguration>> {
    return this.post<ScraperConfiguration>('/api/scrapers', scraperData);
  }

  async updateScraper(scraperId: number, scraperData: UpdateScraperRequest | Partial<ScraperConfiguration> | Record<string, unknown>): Promise<ApiResponse<ScraperConfiguration>> {
    return this.put<ScraperConfiguration>(`/api/scrapers/${scraperId}`, scraperData);
  }

  async deleteScraper(scraperId: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/scrapers/${scraperId}`);
  }

  // Dashboard endpoints
  async getDashboardActivity(): Promise<ApiResponse<DashboardActivity>> {
    return this.get<DashboardActivity>('/api/scrapers/dashboard/activity');
  }

  async getDashboardMetrics(): Promise<ApiResponse<DashboardMetrics>> {
    return this.get<DashboardMetrics>('/api/scrapers/dashboard/metrics');
  }

  // Data export/import endpoints
  async exportScrapers(format: string = 'json'): Promise<ApiResponse<Blob>> {
    return this.get<Blob>(`/api/scrapers/export?format=${format}`);
  }

  async exportScraperConfigurations(scraperIds?: number[]): Promise<ApiResponse<ScraperConfiguration[]>> {
    const params = scraperIds?.length ? `?scraperIds=${scraperIds.join(',')}` : '';
    return this.get<ScraperConfiguration[]>(`/api/scrapers/data/export/configurations${params}`);
  }

  async importScraperConfigurations(configurations: ScraperConfiguration[], overwriteExisting: boolean = false): Promise<ApiResponse<ImportExportResponse>> {
    return this.post<ImportExportResponse>('/api/scrapers/data/import/configurations', {
      configurations,
      overwriteExisting
    });
  }

  async importScraperConfigurationsFromFile(file: File, overwriteExisting: boolean = false): Promise<ApiResponse<ImportExportResponse>> {
    const formData = new FormData();
    formData.append('file', file);
    return this.post<ImportExportResponse>(`/api/scrapers/data/import/configurations/file?overwriteExisting=${overwriteExisting}`, formData);
  }

  async exportScraperRunsToExcel(scraperId?: number, startDate?: string, endDate?: string): Promise<ApiResponse<Blob>> {
    const params = new URLSearchParams();
    if (scraperId) params.append('scraperId', scraperId.toString());
    if (startDate) params.append('startDate', startDate);
    if (endDate) params.append('endDate', endDate);
    const queryString = params.toString() ? `?${params}` : '';
    return this.get<Blob>(`/api/scrapers/data/export/runs/excel${queryString}`);
  }

  async exportPerformanceReportToPdf(days: number = 30): Promise<ApiResponse<Blob>> {
    return this.get<Blob>(`/api/scrapers/data/export/performance/pdf?days=${days}`);
  }

  // Template management endpoints
  async searchTemplates(request: SearchTemplatesRequest): Promise<ApiResponse<SearchTemplatesResponse>> {
    return this.post<SearchTemplatesResponse>('/api/scrapers/templates/search', request);
  }

  async getTemplates(scraperType?: string, isBuiltIn?: boolean, page: number = 1, pageSize: number = 20): Promise<ApiResponse<PagedResult<ScraperTemplate>>> {
    const params = new URLSearchParams();
    if (scraperType) params.append('scraperType', scraperType);
    if (isBuiltIn !== undefined) params.append('isBuiltIn', isBuiltIn.toString());
    params.append('page', page.toString());
    params.append('pageSize', pageSize.toString());
    return this.get<PagedResult<ScraperTemplate>>(`/api/scrapers/templates?${params}`);
  }

  async getTemplate(id: number): Promise<ApiResponse<ScraperTemplate>> {
    return this.get<ScraperTemplate>(`/api/scrapers/templates/${id}`);
  }

  async createTemplate(request: Omit<ScraperTemplate, 'id' | 'createdAt' | 'updatedAt'>): Promise<ApiResponse<ScraperTemplate>> {
    return this.post<ScraperTemplate>('/api/scrapers/templates', request);
  }

  async updateTemplate(id: number, request: Partial<ScraperTemplate>): Promise<ApiResponse<ScraperTemplate>> {
    return this.put<ScraperTemplate>(`/api/scrapers/templates/${id}`, request);
  }

  async deleteTemplate(id: number): Promise<ApiResponse<string>> {
    return this.delete<string>(`/api/scrapers/templates/${id}`);
  }

  async createScraperFromTemplate(templateId: number, request: CreateFromTemplateRequest): Promise<ApiResponse<ScraperConfiguration>> {
    return this.post<ScraperConfiguration>(`/api/scrapers/templates/${templateId}/create-scraper`, request);
  }

  // Heartbeat monitoring
  async getScraperHeartbeats(): Promise<ApiResponse<ScraperHeartbeatStatus[]>> {
    return this.get<ScraperHeartbeatStatus[]>('/api/scrapers/heartbeats');
  }

  async forceResetScraper(scraperId: number): Promise<ApiResponse<ScraperResetResponse>> {
    return this.post<ScraperResetResponse>(`/api/scrapers/${scraperId}/force-reset`);
  }

  // System Settings
  // Enum metadata
  async getEnumMetadata(): Promise<ApiResponse<EnumDefinition[]>> {
    return this.get<EnumDefinition[]>('/api/enummetadata');
  }

  async getSystemSettings(): Promise<ApiResponse<SystemSettings>> {
    return this.get('/api/systemsettings');
  }

  async updateSystemSettings(settings: UpdateSystemSettingsRequest): Promise<ApiResponse<SystemSettings>> {
    return this.put('/api/systemsettings', settings);
  }

  async resetSystemSettings(): Promise<ApiResponse<SystemSettings>> {
    return this.post('/api/systemsettings/reset');
  }

  // System Settings History
  async getSystemSettingsHistory(page: number = 1, pageSize: number = 20): Promise<ApiResponse<SystemSettingsHistoryPagedResponse>> {
    return this.get(`/api/systemsettings/history?page=${page}&pageSize=${pageSize}`);
  }

  async getSystemSettingsVersion(version: number): Promise<ApiResponse<SystemSettingsHistoryDto>> {
    return this.get(`/api/systemsettings/history/version/${version}`);
  }

  async rollbackSystemSettings(version: number, reason?: string): Promise<ApiResponse<SystemSettings>> {
    return this.post('/api/systemsettings/history/rollback', { version, reason });
  }

  async compareSystemSettingsVersions(oldVersion: number, newVersion: number): Promise<ApiResponse<VersionComparisonDto>> {
    return this.get(`/api/systemsettings/history/compare?oldVersion=${oldVersion}&newVersion=${newVersion}`);
  }

  async markSystemSettingsVersionStable(historyId: number, isStable: boolean, notes?: string): Promise<ApiResponse<SystemSettingsHistoryDto>> {
    return this.post(`/api/systemsettings/history/${historyId}/stable`, { historyId, isStable, notes });
  }

  async getLatestStableSystemSettings(): Promise<ApiResponse<SystemSettingsHistoryDto>> {
    return this.get('/api/systemsettings/history/stable/latest');
  }

  // LLM Configuration
  async getLlmConfiguration(): Promise<ApiResponse<LlmConfiguration>> {
    return this.get('/api/llmconfiguration');
  }

  async updateLlmConfiguration(config: UpdateLlmConfigurationRequest): Promise<ApiResponse<LlmConfiguration>> {
    return this.put('/api/llmconfiguration', config);
  }

  async resetLlmConfiguration(): Promise<ApiResponse<LlmConfiguration>> {
    return this.post('/api/llmconfiguration/reset');
  }

  // Service URL Configuration
  async getServiceUrlConfiguration(): Promise<ApiResponse<ServiceUrlConfiguration>> {
    return this.get('/api/serviceurlconfiguration');
  }

  async updateServiceUrlConfiguration(config: UpdateServiceUrlConfigurationRequest): Promise<ApiResponse<ServiceUrlConfiguration>> {
    return this.put('/api/serviceurlconfiguration', config);
  }

  async resetServiceUrlConfiguration(): Promise<ApiResponse<ServiceUrlConfiguration>> {
    return this.post('/api/serviceurlconfiguration/reset');
  }

  // Scraper Service Configuration
  async getScraperServiceConfiguration(): Promise<ApiResponse<ScraperServiceConfiguration>> {
    return this.get('/api/scraperserviceconfiguration');
  }

  async updateScraperServiceConfiguration(config: UpdateScraperServiceConfigurationRequest): Promise<ApiResponse<ScraperServiceConfiguration>> {
    return this.put('/api/scraperserviceconfiguration', config);
  }

  async resetScraperServiceConfiguration(): Promise<ApiResponse<ScraperServiceConfiguration>> {
    return this.post('/api/scraperserviceconfiguration/reset');
  }

  // Image Processing Configuration
  async getImageProcessingConfiguration(): Promise<ApiResponse<ImageProcessingConfiguration>> {
    return this.get('/api/imageprocessingconfiguration');
  }

  async updateImageProcessingConfiguration(config: UpdateImageProcessingConfigurationRequest): Promise<ApiResponse<ImageProcessingConfiguration>> {
    return this.put('/api/imageprocessingconfiguration', config);
  }

  async resetImageProcessingConfiguration(): Promise<ApiResponse<ImageProcessingConfiguration>> {
    return this.post('/api/imageprocessingconfiguration/reset');
  }

  // Quality Thresholds Configuration
  async getQualityThresholdsConfiguration(): Promise<ApiResponse<QualityThresholdsConfiguration>> {
    return this.get('/api/qualitythresholdsconfiguration');
  }

  async updateQualityThresholdsConfiguration(config: UpdateQualityThresholdsConfigurationRequest): Promise<ApiResponse<QualityThresholdsConfiguration>> {
    return this.put('/api/qualitythresholdsconfiguration', config);
  }

  async resetQualityThresholdsConfiguration(): Promise<ApiResponse<QualityThresholdsConfiguration>> {
    return this.post('/api/qualitythresholdsconfiguration/reset');
  }

  // Resilience Configuration
  async getResilienceConfiguration(): Promise<ApiResponse<ResilienceConfiguration>> {
    return this.get('/api/resilienceconfiguration');
  }

  async updateResilienceConfiguration(config: UpdateResilienceConfigurationRequest): Promise<ApiResponse<ResilienceConfiguration>> {
    return this.put('/api/resilienceconfiguration', config);
  }

  async resetResilienceConfiguration(): Promise<ApiResponse<ResilienceConfiguration>> {
    return this.post('/api/resilienceconfiguration/reset');
  }

  // User Management
  async getAllUsers(): Promise<ApiResponse<PaginatedUsers>> {
    // GET /api/user pages at pageSize<=100 with a 20-row default; the admin
    // users page does client-side sort/filter/pagination over the full set, so
    // it needs every user. Fetch all pages (it otherwise silently capped at
    // the first 20 rows, and the "X total" header reflected that page count).
    const pageSize = 100;
    const items: User[] = [];
    let page = 1;
    let totalCount = 0;
    for (let guard = 0; guard < 1000; guard++) {
      const resp = await this.get<PaginatedUsers>(`/api/user?page=${page}&pageSize=${pageSize}`);
      if (!resp.success || !resp.data) return resp;
      items.push(...resp.data.items);
      totalCount = resp.data.totalCount;
      if (resp.data.items.length === 0 || items.length >= totalCount) break;
      page++;
    }
    return {
      success: true,
      data: { items, page: 1, pageSize: items.length, totalCount, totalPages: 1 }
    };
  }

  async getUser(id: string): Promise<ApiResponse<User>> {
    return this.get(`/api/user/${id}`);
  }

  /**
   * The admin users page reloads the list right after a mutation (bulk
   * disable, lock, role edit). `get()` holds resolved responses for
   * GET_DEDUPE_TTL_MS, so without this the reload was served the pre-mutation
   * rows and the table kept showing the old status.
   */
  private invalidateUserAdminGets(): void {
    this.invalidateCachedGets((key) => key === '/api/user' || key.startsWith('/api/user?') || key.startsWith('/api/user/'));
  }

  async createUser(request: CreateUserRequest): Promise<ApiResponse<User>> {
    const response = await this.post<User>('/api/user', request);
    this.invalidateUserAdminGets();
    return response;
  }

  async updateUser(id: string, request: UpdateUserRequest): Promise<ApiResponse<User>> {
    const response = await this.put<User>(`/api/user/${id}`, request);
    this.invalidateUserAdminGets();
    return response;
  }

  async deleteUser(id: string): Promise<ApiResponse<void>> {
    const response = await this.delete<void>(`/api/user/${id}`);
    this.invalidateUserAdminGets();
    return response;
  }

  async bulkDeleteUsers(userIds: string[]): Promise<ApiResponse<BulkUserOperationResult>> {
    const response = await this.post<BulkUserOperationResult>('/api/user/bulk/delete', { userIds });
    this.invalidateUserAdminGets();
    return response;
  }

  async resetUserPassword(id: string, newPassword: string): Promise<ApiResponse<{ message: string }>> {
    return this.post(`/api/user/${id}/reset-password`, { newPassword });
  }

  async sendPasswordResetEmail(id: string): Promise<ApiResponse<{ message: string }>> {
    return this.post(`/api/user/${id}/send-password-reset`);
  }

  async lockUser(id: string): Promise<ApiResponse<{ message: string }>> {
    const response = await this.post<{ message: string }>(`/api/user/${id}/lock`);
    this.invalidateUserAdminGets();
    return response;
  }

  async unlockUser(id: string): Promise<ApiResponse<{ message: string }>> {
    const response = await this.post<{ message: string }>(`/api/user/${id}/unlock`);
    this.invalidateUserAdminGets();
    return response;
  }

  async getAvailableRoles(): Promise<ApiResponse<string[]>> {
    return this.get('/api/user/roles');
  }

  // Admin user deep-dive: activity timeline, saved boats, alerts,
  // and the paginated/sortable/filterable user grid.
  async getPaginatedUsers(query: PaginatedUsersQuery = {}): Promise<ApiResponse<PaginatedUsers>> {
    const params = new URLSearchParams();
    if (query.page != null) params.append('page', String(query.page));
    if (query.pageSize != null) params.append('pageSize', String(query.pageSize));
    if (query.sort) params.append('sort', query.sort);
    if (query.order) params.append('order', query.order);
    if (query.role) params.append('role', query.role);
    if (query.active != null) params.append('active', String(query.active));
    if (query.hasAlerts != null) params.append('hasAlerts', String(query.hasAlerts));
    if (query.search) params.append('search', query.search);
    const qs = params.toString();
    return this.get(`/api/user/paginated${qs ? `?${qs}` : ''}`);
  }

  async getUserActivity(id: string, page = 1, pageSize = 25): Promise<ApiResponse<AdminUserActivityResponse>> {
    return this.get(`/api/user/${id}/activity?page=${page}&pageSize=${pageSize}`);
  }

  async getUserFavorites(id: string, page = 1, pageSize = 25): Promise<ApiResponse<AdminUserFavoritesResponse>> {
    return this.get(`/api/user/${id}/favorites?page=${page}&pageSize=${pageSize}`);
  }

  /**
   * GET /api/user/{id}/alerts — UserHistoryAndAlertsController returns the
   * canonical ApiResponse<PagedResult<T>> envelope (CLAUDE.md "API
   * conventions"), not a bare array.
   */
  async getUserAlerts(id: string, page = 1, pageSize = 25): Promise<ApiResponse<PagedResult<AdminUserAlert>>> {
    return this.get(`/api/user/${id}/alerts?page=${page}&pageSize=${pageSize}`);
  }

  // User 2FA Admin Management
  async getUser2faStatus(id: string): Promise<ApiResponse<User2faStatusResponse>> {
    return this.get(`/api/user/${id}/2fa/status`);
  }

  async resetUser2fa(id: string): Promise<ApiResponse<{ message: string }>> {
    const response = await this.post<{ message: string }>(`/api/user/${id}/2fa/reset`);
    this.invalidateUserAdminGets();
    return response;
  }

  async requireUser2fa(id: string): Promise<ApiResponse<{ message: string }>> {
    const response = await this.post<{ message: string }>(`/api/user/${id}/2fa/require`);
    this.invalidateUserAdminGets();
    return response;
  }

  async removeUser2faRequirement(id: string): Promise<ApiResponse<{ message: string }>> {
    const response = await this.post<{ message: string }>(`/api/user/${id}/2fa/remove-requirement`);
    this.invalidateUserAdminGets();
    return response;
  }

  // Location intelligence endpoints

  /**
   * Batch fetch location scores for multiple boats in a single request.
   * Single source of truth for location-score retrieval; pass `[boatId]`
   * for the single-boat case.
   */
  async getLocationScores(
    boatIds: number[],
    opts?: { locationId?: number; lat?: number; lng?: number }
  ): Promise<ApiResponse<Record<number, LocationScoreDto>>> {
    return this.post('/api/locationintelligence/location-scores', {
      boatIds,
      locationId: opts?.locationId,
      lat: opts?.lat,
      lng: opts?.lng
    });
  }

  /**
   * Get market hotspots within a specified radius
   */
  async getMarketHotspots(params?: GetMarketHotspotsRequest): Promise<ApiResponse<PagedResult<MarketHotspotDto>>> {
    const searchParams = new URLSearchParams();
    if (params?.latitude) searchParams.append('latitude', params.latitude.toString());
    if (params?.longitude) searchParams.append('longitude', params.longitude.toString());
    if (params?.radiusMiles) searchParams.append('radiusMiles', params.radiusMiles.toString());
    if (params?.maxResults) searchParams.append('maxResults', params.maxResults.toString());
    
    const query = searchParams.toString();
    const endpoint = query ? `/api/locationintelligence/market-hotspots?${query}` : '/api/locationintelligence/market-hotspots';
    return this.get(endpoint);
  }

  /**
   * Get seasonal insights for a specific location
   */
  async getSeasonalInsights(params?: GetSeasonalInsightsRequest): Promise<ApiResponse<SeasonalLocationInsightsDto>> {
    const searchParams = new URLSearchParams();
    if (params?.latitude) searchParams.append('latitude', params.latitude.toString());
    if (params?.longitude) searchParams.append('longitude', params.longitude.toString());
    if (params?.city) searchParams.append('city', params.city);
    if (params?.state) searchParams.append('state', params.state);
    
    const query = searchParams.toString();
    const endpoint = query ? `/api/locationintelligence/seasonal-insights?${query}` : '/api/locationintelligence/seasonal-insights';
    return this.get(endpoint);
  }

  /**
   * Get comprehensive travel analysis for a boat
   */
  async getTravelAnalysis(boatId: number, params?: Omit<GetTravelAnalysisRequest, 'boatId'>): Promise<ApiResponse<TravelAnalysisDto>> {
    const searchParams = new URLSearchParams();
    if (params?.userLatitude) searchParams.append('userLatitude', params.userLatitude.toString());
    if (params?.userLongitude) searchParams.append('userLongitude', params.userLongitude.toString());

    const query = searchParams.toString();
    const endpoint = query ? `/api/locationintelligence/travel-analysis/${boatId}?${query}` : `/api/locationintelligence/travel-analysis/${boatId}`;
    return this.get(endpoint);
  }

  /**
   * Save a travel plan for a boat
   */
  async saveTravelPlan(plan: {
    boatListingId: number;
    boatTitle?: string;
    travelMethod: string;
    estimatedCost: number;
    travelers: number;
    travelDate: string;
    notes?: string;
    /** JSON-serialized driving details (string, per backend SaveTravelPlanRequest). */
    drivingDetailsJson?: string | null;
    /** JSON-serialized flight details (string, per backend SaveTravelPlanRequest). */
    flightDetailsJson?: string | null;
  }): Promise<ApiResponse<{ id: number }>> {
    return this.post('/api/locationintelligence/travel-plans', plan);
  }

  /**
   * Get user location preferences
   */
  async getUserLocationPreferences(): Promise<ApiResponse<UserLocationPreferencesDto>> {
    return this.get('/api/locationintelligence/user-preferences');
  }

  /**
   * Update user location preferences
   */
  async updateUserLocationPreferences(preferences: UserLocationPreferencesDto): Promise<ApiResponse<UserLocationPreferencesDto>> {
    return this.post('/api/locationintelligence/user-preferences', preferences);
  }

  // User submission endpoints

  /**
   * Get boat model suggestions based on make/model input (real-time matching)
   */
  async getBoatModelSuggestions(request: BoatModelMatchRequest): Promise<ApiResponse<BoatModelSuggestionDto[]>> {
    return this.post<BoatModelSuggestionDto[]>('/api/submissions/boats/match', request);
  }

  /**
   * Get detailed matching analysis with confidence scores and alternatives
   */
  async analyzeBoatMatch(input: {
    make: string;
    model: string;
    year?: number;
    lengthOverall?: number;
    designer?: string;
  }): Promise<ApiResponse<{
    bestMatch?: BoatModelSuggestionDto;
    alternatives: BoatModelSuggestionDto[];
    confidenceLevel: string;
    needsReview: boolean;
    normalizationApplied: boolean;
    normalizedMake?: string;
    normalizedModel?: string;
  }>> {
    return this.post('/api/submissions/boats/match/analyze', input);
  }

  /**
   * Submit a new boat listing
   */
  async submitListing(request: UserSubmittedListingRequest): Promise<ApiResponse<SubmissionResultDto>> {
    return this.post<SubmissionResultDto>('/api/submissions/listings', request);
  }

  /**
   * Get user's own submitted listings
   */
  async getMyListings(
    page: number = 1,
    pageSize: number = 20,
    status?: string
  ): Promise<ApiResponse<PagedResult<BoatListing>>> {
    const params = new URLSearchParams();
    params.append('page', page.toString());
    params.append('pageSize', pageSize.toString());
    if (status) params.append('status', status);
    return this.get(`/api/submissions/listings/mine?${params}`);
  }

  /**
   * Get a specific listing by ID (user must own it)
   */
  async getMyListingById(id: number): Promise<ApiResponse<BoatListing>> {
    return this.get<BoatListing>(`/api/submissions/listings/${id}`);
  }

  /**
   * Update user's own listing (only pending submissions)
   */
  async updateMyListing(id: number, request: UserSubmittedListingRequest): Promise<ApiResponse<SubmissionResultDto>> {
    return this.put<SubmissionResultDto>(`/api/submissions/listings/${id}`, request);
  }

  /**
   * Delete user's own listing
   */
  async deleteMyListing(id: number): Promise<ApiResponse<{ message: string }>> {
    return this.delete<{ message: string }>(`/api/submissions/listings/${id}`);
  }

  /**
   * Upload images for a user-submitted listing
   */
  async uploadListingImages(listingId: number, images: File[]): Promise<ApiResponse<string[]>> {
    const formData = new FormData();
    images.forEach((image) => {
      formData.append('images', image);
    });
    return this.request<string[]>(`/api/submissions/listings/${listingId}/images`, {
      method: 'POST',
      body: formData,
    });
  }

  /**
   * Delete an image from a listing
   */
  async deleteListingImage(listingId: number, imageId: number): Promise<ApiResponse<{ message: string }>> {
    return this.delete<{ message: string }>(`/api/submissions/listings/${listingId}/images/${imageId}`);
  }

  /**
   * Set primary image for a listing
   */
  async setPrimaryListingImage(listingId: number, imageId: number): Promise<ApiResponse<{ message: string }>> {
    return this.post<{ message: string }>(`/api/submissions/listings/${listingId}/images/${imageId}/primary`);
  }

  /**
   * Submit a new boat model (not a listing)
   */
  async submitBoatModel(request: UserSubmittedBoatModelRequest): Promise<ApiResponse<SubmissionResultDto>> {
    return this.post<SubmissionResultDto>('/api/submissions/boats', request);
  }

  /**
   * Get user's own submitted boat models
   */
  async getMyBoatModels(
    page: number = 1,
    pageSize: number = 20,
    status?: string
  ): Promise<ApiResponse<PagedResult<Boat>>> {
    const params = new URLSearchParams();
    params.append('page', page.toString());
    params.append('pageSize', pageSize.toString());
    if (status) params.append('status', status);
    return this.get(`/api/submissions/boats/mine?${params}`);
  }

  /**
   * Get a specific boat model by ID (user must own it)
   */
  async getMyBoatModelById(id: number): Promise<ApiResponse<Boat>> {
    return this.get<Boat>(`/api/submissions/boats/${id}`);
  }

  /**
   * Update user's own boat model (only pending/rejected submissions)
   */
  async updateMyBoatModel(id: number, request: UserSubmittedBoatModelRequest): Promise<ApiResponse<SubmissionResultDto>> {
    return this.put<SubmissionResultDto>(`/api/submissions/boats/${id}`, request);
  }

  /**
   * Delete user's own boat model
   */
  async deleteMyBoatModel(id: number): Promise<ApiResponse<{ message: string }>> {
    return this.delete<{ message: string }>(`/api/submissions/boats/${id}`);
  }

  /**
   * Upload images for a user-submitted boat model
   */
  async uploadBoatModelImages(boatId: number, images: File[]): Promise<ApiResponse<string[]>> {
    const formData = new FormData();
    images.forEach((image) => {
      formData.append('images', image);
    });
    return this.request<string[]>(`/api/submissions/boats/${boatId}/images`, {
      method: 'POST',
      body: formData,
    });
  }

  /**
   * Get user's submission summary (counts, trust status)
   */
  async getSubmissionSummary(): Promise<ApiResponse<UserSubmissionSummaryDto>> {
    return this.get<UserSubmissionSummaryDto>('/api/submissions/summary');
  }

  // Admin Moderation Methods

  /**
   * Get pending submissions for moderation (Admin only)
   * @param page Page number
   * @param pageSize Number of items per page
   * @param listingsOnly If true, only return listings (not boat models)
   * @param systemDiscoveredOnly If undefined: all, if true: only system-discovered, if false: only user-submitted
   */
  async getPendingSubmissions(
    page: number = 1,
    pageSize: number = 20,
    listingsOnly: boolean = false,
    systemDiscoveredOnly?: boolean
  ): Promise<ApiResponse<PagedResult<unknown>>> {
    const params = new URLSearchParams();
    params.append('page', page.toString());
    params.append('pageSize', pageSize.toString());
    params.append('listingsOnly', listingsOnly.toString());
    if (systemDiscoveredOnly !== undefined) {
      params.append('systemDiscoveredOnly', systemDiscoveredOnly.toString());
    }
    return this.get(`/api/submissions/admin/pending?${params}`);
  }

  /**
   * Approve a pending submission (Admin only)
   */
  async approveSubmission(request: ModerationRequest): Promise<ApiResponse<{ message: string }>> {
    return this.post<{ message: string }>('/api/submissions/admin/approve', request);
  }

  /**
   * Reject a pending submission (Admin only)
   */
  async rejectSubmission(request: ModerationRequest): Promise<ApiResponse<{ message: string }>> {
    return this.post<{ message: string }>('/api/submissions/admin/reject', request);
  }

  // Market Map endpoints (production-grade clustering tab)

  /**
   * Paged + filtered market segments. Backs the Market Map overview scatter
   * and segment chips bar. Server filters apply conjunctively.
   */
  async getMarketMapSegments(query: SegmentSearchQuery = {}): Promise<ApiResponse<PagedResult<MarketSegmentSummary>>> {
    const params = new URLSearchParams();
    if (query.searchTerm) params.append('searchTerm', query.searchTerm);
    if (query.marketCategory) params.append('marketCategory', query.marketCategory);
    if (query.minCoherence !== undefined) params.append('minCoherence', String(query.minCoherence));
    if (query.minSize !== undefined) params.append('minSize', String(query.minSize));
    if (query.minCentroidPrice !== undefined) params.append('minCentroidPrice', String(query.minCentroidPrice));
    if (query.maxCentroidPrice !== undefined) params.append('maxCentroidPrice', String(query.maxCentroidPrice));
    if (query.page !== undefined) params.append('page', String(query.page));
    if (query.pageSize !== undefined) params.append('pageSize', String(query.pageSize));
    const qs = params.toString();
    return this.get<PagedResult<MarketSegmentSummary>>(`/api/marketmap/segments${qs ? `?${qs}` : ''}`);
  }

  async getMarketSegmentDetail(segmentId: string): Promise<ApiResponse<SegmentDetail | null>> {
    return this.get<SegmentDetail | null>(`/api/marketmap/segments/${encodeURIComponent(segmentId)}`);
  }

  async getMarketSegmentBoats(segmentId: string, page = 1, pageSize = 50, outliersFirst = false): Promise<ApiResponse<PagedResult<SegmentBoat>>> {
    const qs = `?page=${page}&pageSize=${pageSize}&outliersFirst=${outliersFirst}`;
    return this.get<PagedResult<SegmentBoat>>(`/api/marketmap/segments/${encodeURIComponent(segmentId)}/boats${qs}`);
  }

  async getBoatMarketSegment(boatId: number): Promise<ApiResponse<BoatSegment | null>> {
    return this.get<BoatSegment | null>(`/api/marketmap/boats/${boatId}/segment`);
  }

  async getMarketMapNeighbors(boatId: number, limit = 10): Promise<ApiResponse<NearestNeighbor[]>> {
    return this.get<NearestNeighbor[]>(`/api/marketmap/boats/${boatId}/neighbors?limit=${limit}`);
  }

  async getFavoriteMarketSegments(): Promise<ApiResponse<FavoriteSegment[]>> {
    return this.get<FavoriteSegment[]>(`/api/marketmap/favorites/segments`);
  }

  async getFavoriteMarketOutliers(limit = 3): Promise<ApiResponse<SegmentBoat[]>> {
    return this.get<SegmentBoat[]>(`/api/marketmap/favorites/outliers?limit=${limit}`);
  }

  async triggerMarketMapRecluster(request: ReclusterRequest): Promise<ApiResponse<ReclusterResponse>> {
    return this.post<ReclusterResponse>(`/api/marketmap/recluster`, request);
  }

  // Semantic intelligence endpoints (legacy admin surface)

  /**
   * Get top semantic clusters
   */
  async getTopClusters(limit: number = 10): Promise<ApiResponse<PagedResult<SemanticClusterDto>>> {
    return this.get<PagedResult<SemanticClusterDto>>(`/api/semanticintelligence/clusters/top?limit=${limit}`);
  }

  /**
   * Get recent semantic analyses
   */
  async getRecentAnalyses(limit: number = 20): Promise<ApiResponse<PagedResult<SemanticAnalysisResultDto>>> {
    return this.get<PagedResult<SemanticAnalysisResultDto>>(`/api/semanticintelligence/analysis/recent?limit=${limit}`);
  }

  // Market Intelligence

  /**
   * Get all market segments
   */
  async getMarketSegments(segmentType?: string, limit: number = 50): Promise<ApiResponse<PagedResult<MarketSegmentDto>>> {
    const params = new URLSearchParams();
    if (segmentType) params.append('segmentType', segmentType);
    params.append('limit', limit.toString());
    return this.get<PagedResult<MarketSegmentDto>>(`/api/semanticintelligence/market-intelligence/segments?${params}`);
  }

  /**
   * Get market segment insights
   */
  async getMarketSegmentInsights(segmentName: string, segmentType: string = 'boat_type'): Promise<ApiResponse<MarketSegmentDto | null>> {
    return this.get<MarketSegmentDto | null>(`/api/semanticintelligence/market-intelligence/segment/${encodeURIComponent(segmentName)}?segmentType=${segmentType}`);
  }

  /**
   * Get market forecast
   */
  async getMarketForecast(marketCategory: string, forecastDays: number = 30): Promise<ApiResponse<PagedResult<MarketForecastDto>>> {
    return this.get<PagedResult<MarketForecastDto>>(`/api/semanticintelligence/market-intelligence/forecast/${encodeURIComponent(marketCategory)}?forecastDays=${forecastDays}`);
  }

  /**
   * Get competitive analysis
   */
  async getCompetitiveAnalysis(competitorIds: string[]): Promise<ApiResponse<CompetitiveAnalysisDto>> {
    return this.post<CompetitiveAnalysisDto>('/api/semanticintelligence/market-intelligence/competitive-analysis', competitorIds);
  }

  /**
   * Generate market insights
   */
  async generateMarketInsights(scraperId: number, scraperRunId?: number, analysisScope: string = 'comprehensive'): Promise<ApiResponse<MarketIntelligenceResultDto>> {
    return this.post<MarketIntelligenceResultDto>('/api/semanticintelligence/market-intelligence/generate-insights', {
      scraperId,
      scraperRunId,
      analysisScope
    });
  }

  // Recommendations

  /**
   * Get personalized recommendations for current user
   */
  async getPersonalizedRecommendations(maxRecommendations: number = 10): Promise<ApiResponse<PagedResult<SemanticRecommendationItemDto>>> {
    return this.get<PagedResult<SemanticRecommendationItemDto>>(`/api/semanticintelligence/recommendations/personalized?maxRecommendations=${maxRecommendations}`);
  }

  /**
   * Get personalized recommendations with preferences
   */
  async getPersonalizedRecommendationsWithPreferences(preferences: RecommendationPreferencesDto, maxRecommendations: number = 10): Promise<ApiResponse<SemanticRecommendationItemDto[]>> {
    return this.post<SemanticRecommendationItemDto[]>('/api/semanticintelligence/recommendations/personalized', {
      preferences,
      maxRecommendations
    });
  }

  /**
   * Track recommendation interaction
   */
  async trackRecommendationInteraction(recommendationItemId: number, interactionType: string, metadata?: Record<string, unknown>): Promise<ApiResponse<boolean>> {
    return this.post<boolean>('/api/semanticintelligence/recommendations/track-interaction', {
      recommendationItemId,
      interactionType,
      metadata
    });
  }

  /**
   * Get recommendation statistics
   */
  async getRecommendationStatistics(fromDate?: string, toDate?: string): Promise<ApiResponse<RecommendationStatisticsDto>> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const query = params.toString();
    return this.get<RecommendationStatisticsDto>(`/api/semanticintelligence/recommendations/statistics${query ? '?' + query : ''}`);
  }

  /**
   * Get user recommendation stats
   */
  async getUserRecommendationStats(fromDate?: string, toDate?: string): Promise<ApiResponse<RecommendationStatisticsDto>> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const query = params.toString();
    return this.get<RecommendationStatisticsDto>(`/api/semanticintelligence/recommendations/user-stats${query ? '?' + query : ''}`);
  }

  // Adaptive Learning

  /**
   * Get active learning rules for a scraper
   */
  /**
   * Get learning system statistics
   */
  async getLearningStatistics(fromDate?: string, toDate?: string): Promise<ApiResponse<AdaptiveLearningStatisticsDto>> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const query = params.toString();
    return this.get<AdaptiveLearningStatisticsDto>(`/api/semanticintelligence/learning/statistics${query ? '?' + query : ''}`);
  }

  /**
   * Get adaptive learning configuration
   */
  async getLearningConfiguration(): Promise<ApiResponse<AdaptiveLearningConfigurationDto>> {
    return this.get<AdaptiveLearningConfigurationDto>('/api/semanticintelligence/learning/configuration');
  }

  /**
   * Update adaptive learning configuration (Admin only)
   */
  async updateLearningConfiguration(config: AdaptiveLearningConfigurationDto): Promise<ApiResponse<AdaptiveLearningConfigurationDto>> {
    return this.put<AdaptiveLearningConfigurationDto>('/api/semanticintelligence/learning/configuration', config);
  }

  /**
   * Reset adaptive learning configuration to defaults (Admin only)
   */
  async resetLearningConfiguration(): Promise<ApiResponse<AdaptiveLearningConfigurationDto>> {
    return this.post<AdaptiveLearningConfigurationDto>('/api/semanticintelligence/learning/configuration/reset', {});
  }

  /**
   * Get scraper learning profiles
   */
  async getScraperLearningProfiles(scraperId?: number): Promise<ApiResponse<PagedResult<ScraperLearningProfileDto>>> {
    const query = scraperId ? `?scraperId=${scraperId}` : '';
    return this.get<PagedResult<ScraperLearningProfileDto>>(`/api/semanticintelligence/learning/scrapers/profiles${query}`);
  }

  /**
   * Optimize learning rules for a scraper
   */
  async optimizeLearningRules(scraperId: number): Promise<ApiResponse<ScraperOptimizationResultDto>> {
    return this.post<ScraperOptimizationResultDto>(`/api/semanticintelligence/learning/scrapers/${scraperId}/optimize`, {});
  }

  /**
   * Apply a learning rule
   */
  async applyLearningRule(ruleId: number, context: Record<string, unknown>): Promise<ApiResponse<LearningRuleApplicationResultDto>> {
    return this.post<LearningRuleApplicationResultDto>(`/api/semanticintelligence/learning/rules/${ruleId}/apply`, context);
  }

  // System Health and Monitoring

  /**
   * Get semantic intelligence system health
   */
  async getSemanticSystemHealth(): Promise<ApiResponse<SemanticIntelligenceHealthDto>> {
    return this.get<SemanticIntelligenceHealthDto>('/api/semanticintelligence/health');
  }

  /**
   * Test Python service connection
   */
  async testPythonServiceConnection(): Promise<ApiResponse<boolean>> {
    return this.get<boolean>('/api/semanticintelligence/health/python-service');
  }

  /**
   * Get Python service health details (Semantic Intelligence)
   */
  async getSemanticPythonServiceHealth(): Promise<ApiResponse<Record<string, unknown> | null>> {
    return this.get<Record<string, unknown> | null>('/api/semanticintelligence/health/python-service/details');
  }

  /**
   * Get system diagnostics (Admin only)
   */
  async getSemanticDiagnostics(): Promise<ApiResponse<Record<string, unknown>>> {
    return this.get<Record<string, unknown>>('/api/semanticintelligence/diagnostics');
  }

  /**
   * Perform system maintenance (Admin only)
   */
  async performSemanticMaintenance(): Promise<ApiResponse<boolean>> {
    return this.post<boolean>('/api/semanticintelligence/maintenance', {});
  }

  // Analytics and Dashboard

  /**
   * Generate semantic intelligence dashboard
   */
  async getSemanticDashboard(request: SemanticIntelligenceDashboardRequest): Promise<ApiResponse<SemanticIntelligenceDashboardDto>> {
    return this.post<SemanticIntelligenceDashboardDto>('/api/semanticintelligence/dashboard', request);
  }

  /**
   * Get semantic performance metrics
   */
  async getSemanticPerformanceMetrics(fromDate?: string, toDate?: string): Promise<ApiResponse<SemanticPerformanceMetricsDto>> {
    const params = new URLSearchParams();
    if (fromDate) params.append('fromDate', fromDate);
    if (toDate) params.append('toDate', toDate);
    const query = params.toString();
    return this.get<SemanticPerformanceMetricsDto>(`/api/semanticintelligence/analytics/performance-metrics${query ? '?' + query : ''}`);
  }

  /**
   * Generate semantic insights report
   */
  async generateSemanticInsightsReport(fromDate: string, toDate: string, scraperIds?: number[]): Promise<ApiResponse<SemanticInsightsReportDto>> {
    return this.post<SemanticInsightsReportDto>('/api/semanticintelligence/analytics/insights-report', {
      fromDate,
      toDate,
      scraperIds
    });
  }

  // Configuration

  /**
   * Get semantic intelligence configuration
   */
  async getSemanticConfiguration(): Promise<ApiResponse<Record<string, unknown>>> {
    return this.get<Record<string, unknown>>('/api/semanticintelligence/configuration');
  }

  /**
   * Update semantic intelligence configuration (Admin only)
   */
  async updateSemanticConfiguration(configuration: Record<string, unknown>): Promise<ApiResponse<boolean>> {
    return this.put<boolean>('/api/semanticintelligence/configuration', configuration);
  }

  /**
   * Validate semantic intelligence setup
   */
  async validateSemanticSetup(): Promise<ApiResponse<boolean>> {
    return this.get<boolean>('/api/semanticintelligence/validate-setup');
  }

  // Analysis Triggering

  /**
   * Trigger comprehensive semantic analysis
   */
  async triggerSemanticAnalysis(scraperId: number, scraperRunId?: number, analysisTypes?: string[]): Promise<ApiResponse<TriggerSemanticAnalysisResponse>> {
    return this.post<TriggerSemanticAnalysisResponse>('/api/semanticintelligence/analyze/comprehensive', {
      scraperId,
      scraperRunId,
      analysisTypes: analysisTypes || ['clustering', 'market_intelligence', 'recommendations'],
      requestId: crypto.randomUUID()
    });
  }

  /**
   * Trigger boat clustering
   */
  async triggerBoatClustering(scraperId: number, scraperRunId: number, boatListings: unknown[]): Promise<ApiResponse<boolean>> {
    return this.post<boolean>('/api/semanticintelligence/clustering/boats', {
      scraperId,
      scraperRunId,
      boatListings
    });
  }

  /**
   * Hybrid search combining SQL and semantic search results
   */
  async hybridSearch(request: HybridSearchRequest): Promise<ApiResponse<HybridSearchResponse>> {
    return this.post<HybridSearchResponse>('/api/listings/hybrid-search', request);
  }

  /**
   * Get semantic similarity score between two boats
   */
  async getSemanticSimilarity(boatId1: number, boatId2: number): Promise<ApiResponse<SemanticSimilarityResponse>> {
    return this.get<SemanticSimilarityResponse>(`/api/recommendations/semantic-similarity/${boatId1}/${boatId2}`);
  }

  /**
   * Get embedding/vector database health status
   */
  async getEmbeddingHealth(): Promise<ApiResponse<EmbeddingHealthResponse>> {
    return this.get<EmbeddingHealthResponse>('/api/recommendations/embedding-health');
  }

  // ===== Anti-Bot Pipeline (Admin) =====

  /**
   * Get the full anti-bot pipeline snapshot (cached 10s on the backend).
   */
  async getAntiBotStatus<T = unknown>(): Promise<ApiResponse<T>> {
    return this.get<T>('/api/anti-bot/status');
  }

  /**
   * Reset anti-bot learner cache and circuit breaker for a single domain.
   */
  async resetAntiBotDomain(domain: string): Promise<ApiResponse<unknown>> {
    return this.post<unknown>(`/api/anti-bot/reset/${encodeURIComponent(domain)}`);
  }

  /**
   * Reset all anti-bot learner state and circuit breakers.
   */
  async resetAllAntiBot(): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/anti-bot/reset-all');
  }

  /**
   * Set a per-domain fetch-strategy override and (optionally) pin a proxy
   * pool. Strategy must be one of: 'auto' | 'playwright' | 'flaresolverr' |
   * 'direct'. 'auto' clears any prior override.
   */
  async setAntiBotDomainConfig(
    domain: string,
    payload: {
      fetchStrategy: 'auto' | 'playwright' | 'flaresolverr' | 'direct';
      proxyPoolId: number | null;
    }
  ): Promise<ApiResponse<unknown>> {
    return this.post<unknown>(
      `/api/anti-bot/config/domain/${encodeURIComponent(domain)}`,
      payload
    );
  }

  /**
   * List all configured proxy provider pools (admin only). Used by the
   * Anti-Bot admin UI's per-domain override modal.
   */
  async getProxyProviders<T = unknown>(): Promise<ApiResponse<T[]>> {
    return this.get<T[]>('/api/proxyproviderconfiguration');
  }

  // ===== System Jobs (Admin) =====

  /**
   * Requeue a failed Hangfire job by ID.
   */
  async retrySystemJob(jobId: string): Promise<ApiResponse<unknown>> {
    return this.post<unknown>(`/api/admin/system-jobs/${encodeURIComponent(jobId)}/retry`);
  }

  // ===== Boat Enrichment Bulk Moderation (Admin) =====

  /**
   * Bulk-approve a list of enrichment jobs. Each item must include the
   * matchId the admin is approving for that job. Server loops over the
   * single-item approve manager call and returns per-item failures.
   */
  async bulkApproveEnrichmentJobs(
    items: Array<{ id: number; matchId: number }>,
    notes?: string
  ): Promise<ApiResponse<BulkEnrichmentResultDto>> {
    return this.post<BulkEnrichmentResultDto>('/api/boatenrichment/jobs/bulk-approve', {
      items,
      notes,
    });
  }

  /**
   * Bulk-reject a list of enrichment jobs by id. Server loops over the
   * single-item reject manager call and returns per-item failures.
   */
  async bulkRejectEnrichmentJobs(
    ids: number[],
    reason: string
  ): Promise<ApiResponse<BulkEnrichmentResultDto>> {
    return this.post<BulkEnrichmentResultDto>('/api/boatenrichment/jobs/bulk-reject', {
      ids,
      reason,
    });
  }

  /**
   * Per-stage p50 / p95 / p99 / max enrichment durations over the requested
   * sliding window (default 24h, capped at 24h server-side). One row is
   * returned per known stage even when count == 0 so the UI never has to
   * reason about missing series.
   */
  async getEnrichmentStageDurations(
    windowHours: number = 24
  ): Promise<ApiResponse<EnrichmentStageDurationSummary[]>> {
    return this.get<EnrichmentStageDurationSummary[]>(
      `/api/boatenrichment/stage-durations?windowHours=${encodeURIComponent(windowHours)}`
    );
  }


  // ===== Enrichment DLQ (Admin) — W4-4 =====

  /**
   * Paged list of dead-lettered enrichment jobs. Server-side filtered to
   * `Status = DeadLettered`, newest-first by `CompletedUtc`. Returns the
   * slim DTO — call `apiService.get<BoatEnrichmentJobDto>` against the
   * existing `/api/boatenrichment/jobs/{id}` endpoint to load the full
   * record with matches + notes when the operator drills in.
   */
  async getEnrichmentDlq(page: number = 1, pageSize: number = 25): Promise<PagedResult<DlqJobDto>> {
    return this.getPaged<DlqJobDto>('/api/admin/enrichment/dlq', { page, pageSize });
  }

  /**
   * Replay a single dead-lettered enrichment job — flips it back to Queued
   * and enqueues a fresh Hangfire run. Rejects 409 if the job is not in
   * the DeadLettered state.
   */
  async replayEnrichmentDlqJob(jobId: number): Promise<ApiResponse<DlqReplayResultDto>> {
    return this.post<DlqReplayResultDto>(
      `/api/admin/enrichment/dlq/${encodeURIComponent(jobId)}/replay`
    );
  }

  // ===== Listing Moderation Bulk Actions (Admin) =====

  /**
   * Bulk-approve user-submitted / system-discovered listings/boats. Each
   * item identifies the submission by entityId and whether it's a listing
   * (vs. a boat model). Server loops over the single-item approve path
   * and returns per-item failures.
   */
  async bulkApproveModeration(
    items: Array<{ entityId: number; isListing: boolean }>,
    notes?: string
  ): Promise<ApiResponse<BulkModerationResultDto>> {
    return this.post<BulkModerationResultDto>('/api/moderation/bulk-approve', {
      items,
      notes,
    });
  }

  /**
   * Bulk-reject user-submitted / system-discovered listings/boats. Reason
   * is required and applied to every item. Server loops over the
   * single-item reject path and returns per-item failures.
   */
  async bulkRejectModeration(
    items: Array<{ entityId: number; isListing: boolean }>,
    reason: string
  ): Promise<ApiResponse<BulkModerationResultDto>> {
    return this.post<BulkModerationResultDto>('/api/moderation/bulk-reject', {
      items,
      reason,
    });
  }

  /**
   * Single-shot liveness probe for a managed llama-server instance.
   * Returns the persisted orchestrator status plus an HTTP probe result
   * against the spawned container's /v1/models endpoint when the status
   * indicates it should be reachable.
   */
  async getManagedInstanceHealth(id: number): Promise<ApiResponse<ManagedInstanceHealthDto>> {
    return this.get<ManagedInstanceHealthDto>(`/api/llm/managed-instances/${id}/health`);
  }

  /**
   * Re-run a scraper using the same parameters captured on the original run
   * (T-0230). The backend loads the prior ScraperRun, copies its bound
   * configuration snapshot, and triggers a fresh run.
   */
  async replayScraperRun(runId: number): Promise<ApiResponse<ScraperRunResult>> {
    return this.post<ScraperRunResult>(`/api/scrapers/runs/${runId}/replay`, {});
  }

  /**
   * SuperAdmin: issue a short-lived JWT for the target user. The caller
   * is responsible for stashing the current admin token under
   * `admin_original_token` BEFORE calling setAuthToken with the new token,
   * so stopImpersonation can restore it.
   */
  async impersonateUser(userId: string): Promise<ApiResponse<ImpersonationResultDto>> {
    return this.post<ImpersonationResultDto>(`/api/user/${encodeURIComponent(userId)}/impersonate`, {});
  }

  /**
   * SuperAdmin: clear server-side impersonation state. The audit log
   * entry is written by the backend.
   */
  async stopImpersonation(impersonatedUserId?: string): Promise<ApiResponse<unknown>> {
    return this.post<unknown>('/api/user/impersonate/stop', { impersonatedUserId });
  }

  /**
   * Admin: paginated login history for a user. Sourced from the
   * AdminAudit table on the backend.
   */
  async getLoginHistory(
    userId: string,
    page = 1,
    pageSize = 20
  ): Promise<ApiResponse<PagedResult<LoginHistoryEntryDto>>> {
    return this.get<PagedResult<LoginHistoryEntryDto>>(
      `/api/user/${encodeURIComponent(userId)}/login-history?page=${page}&pageSize=${pageSize}`
    );
  }

}

export interface ImpersonationResultDto {
  token: string;
  expiresAt: string;
  targetUserId: string;
  targetEmail: string;
  targetUserName: string;
  targetRoles: string[];
}

export interface LoginHistoryEntryDto {
  timestamp: string;
  ipAddress: string;
  userAgent: string;
  location: string;
  isSuccessful: boolean;
}

export interface ManagedInstanceHealthDto {
  id: number;
  status: string;
  healthy: boolean;
  checkedAt: string;
  latencyMs: number | null;
  error: string | null;
}

export interface BulkEnrichmentFailureDto {
  id: number;
  code: string;
  message: string;
}

export interface BulkEnrichmentResultDto {
  successCount: number;
  failureCount: number;
  succeeded: number[];
  failures: BulkEnrichmentFailureDto[];
}

/**
 * Per-stage p50/p95/p99/max duration summary for the admin enrichment
 * dashboard's histogram drilldown. Mirrors the C# StageDurationSummary
 * record returned from `/api/boatenrichment/stage-durations`.
 *
 * Percentiles are `null` when `count === 0` (no samples in the window).
 */
export interface EnrichmentStageDurationSummary {
  stage: string;
  count: number;
  p50Ms: number | null;
  p95Ms: number | null;
  p99Ms: number | null;
  maxMs: number | null;
}

export interface BulkModerationFailureDto {
  entityId: number;
  isListing: boolean;
  code: string;
  message: string;
}

export interface BulkModerationResultDto {
  successCount: number;
  failureCount: number;
  succeeded: number[];
  failures: BulkModerationFailureDto[];
}

// ---------------------------------------------------------------------------
// Active Sessions / Device Management (T-0132)
// ---------------------------------------------------------------------------

export interface SessionInfoDto {
  id: string;
  deviceLabel: string;
  userAgent: string | null;
  ipAddress: string | null;
  location: string | null;
  createdAt: string;
  lastActivity: string;
  expiresAt: string;
  isCurrent: boolean;
}

// Interface declaration-merge with the (un-exported) ApiService class so the
// prototype-attached methods below are visible on the singleton's TS type.
interface ApiService {
  getSessions(
    page?: number,
    pageSize?: number,
    silent?: boolean
  ): Promise<ApiResponse<PagedResult<SessionInfoDto>>>;
  revokeSession(
    sessionId: string,
    silent?: boolean
  ): Promise<ApiResponse<{ revoked?: boolean; alreadyRevoked?: boolean }>>;
  revokeAllSessions(
    silent?: boolean
  ): Promise<ApiResponse<{ revokedCount: number }>>;
}

ApiService.prototype.getSessions = async function (
  this: ApiService,
  page: number = 1,
  pageSize: number = 50,
  silent: boolean = true
): Promise<ApiResponse<PagedResult<SessionInfoDto>>> {
  const qs = `?page=${page}&pageSize=${pageSize}`;
  return this.get<PagedResult<SessionInfoDto>>(`/api/auth/sessions${qs}`, { silent });
};

ApiService.prototype.revokeSession = async function (
  this: ApiService,
  sessionId: string,
  silent: boolean = true
) {
  return this.delete(
    `/api/auth/sessions/${encodeURIComponent(sessionId)}`,
    { silent }
  );
};

ApiService.prototype.revokeAllSessions = async function (
  this: ApiService,
  silent: boolean = true
) {
  return this.delete('/api/auth/sessions', { silent });
};

export const apiService = new ApiService();
export default apiService;