/**
 * Notification Types
 *
 * Comprehensive type definitions for the notification system including
 * device management, preferences, rules, templates, and statistics.
 */

// Device Management

/**
 * Represents a registered Web Push subscription. Mirrors the backend
 * PushSubscriptionResponse shape returned by GET /api/push/subscriptions.
 */
export interface DeviceDto {
  /** Unique identifier for the subscription */
  id: number;
  /** Web Push endpoint URL */
  endpoint: string;
  /** User-Agent string captured at registration */
  userAgent?: string;
  /** Whether the subscription is currently active */
  isActive: boolean;
  /** ISO timestamp of when the subscription was last seen */
  lastSeenAt?: string;
  /** ISO timestamp of when the subscription was created */
  createdAt: string;
}

/**
 * Request payload for registering a Web Push subscription. Matches the
 * backend PushSubscriptionRequest contract for POST /api/push/subscribe.
 */
export interface DeviceRegistrationRequest {
  /** Web Push endpoint URL produced by PushManager.subscribe() */
  endpoint: string;
  /** Subscription cryptographic keys from PushSubscription.toJSON() */
  keys: {
    p256dh: string;
    auth: string;
  };
}

/**
 * Request payload for updating device settings
 */
export interface DeviceUpdateRequest {
  /** Updated device name */
  deviceName?: string;
  /** Updated active status */
  isActive?: boolean;
}

/**
 * Response from device cleanup operations
 */
export interface DeviceCleanupResponse {
  /** Number of inactive devices removed */
  removedCount: number;
  /** Human-readable cleanup result message */
  message: string;
}

// Notification Preferences

/**
 * Comprehensive notification preferences for a user
 * Controls all notification channels and frequency settings
 */
export interface NotificationPreferencesDto {
  /** User ID these preferences belong to */
  userId?: string;
  /** Enable price alert notifications */
  priceAlerts: boolean;
  /** Enable new listing notifications */
  newListings: boolean;
  /** Enable market update notifications */
  marketUpdates: boolean;
  /** Enable weekly digest emails */
  weeklyDigest: boolean;
  /** Enable email notifications */
  emailEnabled: boolean;
  /** Enable push notifications */
  pushEnabled: boolean;
  /** Enable SMS notifications */
  smsEnabled: boolean;
  /** Enable in-app notifications */
  inAppEnabled: boolean;
  /** Frequency for email notifications (e.g., 'immediate', 'daily', 'weekly') */
  emailFrequency?: string;
  /** Frequency for push notifications */
  pushFrequency?: string;
  /** Start time for quiet hours (HH:mm format) */
  quietHoursStart?: string;
  /** End time for quiet hours (HH:mm format) */
  quietHoursEnd?: string;
  /** User's timezone for notification scheduling */
  timeZone?: string;
  /** Minimum price change percentage to trigger alerts */
  priceAlertThreshold?: number;
  /** Enable alerts for new listings matching saved searches */
  newListingAlerts: boolean;
  /** Enable system-level alerts */
  systemAlerts: boolean;
  /** Enable marketing and promotional emails */
  marketingEmails: boolean;
  /** User's email address for notifications */
  email?: string;
  /** User's phone number for SMS notifications */
  phoneNumber?: string;
  /** Enable daily digest notifications */
  dailyDigestEnabled?: boolean;
  /** Enable weekly report notifications */
  weeklyReportEnabled?: boolean;
  /** Enable market updates notifications */
  marketUpdatesEnabled?: boolean;
  /** Enable new listing alert notifications */
  newListingAlertsEnabled?: boolean;
  /** Enable price drop alert notifications */
  priceDropAlertsEnabled?: boolean;
  /** Enable scraper-related alert notifications */
  scraperAlertsEnabled?: boolean;
  /**
   * When true, every newly-favorited boat listing automatically gets a
   * FavoritePriceDrop watch alert created alongside it. Replaces the old
   * localStorage-only toggle on /app/favorites. Flipping this ON via
   * PUT /api/notifications/preferences also retroactively backfills watch
   * alerts for all existing listing favorites.
   */
  autoWatchFavorites?: boolean;
  /**
   * When true, favoriting a boat MODEL (design) automatically creates a
   * NewListingForFavoritedModel alert so the user is notified whenever a
   * new listing of that model hits the market. Default true on new accounts.
   */
  autoAlertFavoriteModels?: boolean;
}

// Templates

/**
 * Notification template for consistent messaging
 */
export interface NotificationTemplateDto {
  /** Unique identifier for the template */
  id: number;
  /** User-friendly name for the template */
  name: string;
  /** Type of notification this template is for (e.g., 'email', 'push', 'sms') */
  type: string;
  /** Subject line for email notifications */
  subject?: string;
  /** Body content of the notification (may include variable placeholders) */
  body: string;
  /** List of variable names that can be substituted in the template */
  variables?: string[];
  /** Whether the template is currently active */
  isActive: boolean;
}

// Statistics

/**
 * Notification delivery statistics
 */
export interface NotificationStats {
  /** Total number of notifications sent */
  totalSent: number;
  /** Total number of failed notification attempts */
  totalFailed: number;
  /** Average time to send a notification in milliseconds */
  averageSendTime: number;
  /** List of recent notification errors */
  recentErrors: NotificationError[];
  /** Percentage of successfully delivered notifications */
  deliveryRate: number;
  /** Percentage of opened notifications (for email) */
  openRate?: number;
  /** Percentage of clicked links in notifications */
  clickRate?: number;
}

/**
 * Details about a notification delivery error
 */
export interface NotificationError {
  /** ISO timestamp of when the error occurred */
  timestamp: string;
  /** Type of notification that failed */
  type: string;
  /** Error message describing the failure */
  message: string;
  /** Intended recipient of the notification */
  recipient?: string;
}

// Testing

/**
 * Response from notification testing operations
 */
export interface NotificationTestResponse {
  /** Whether the test notification was sent successfully */
  success: boolean;
  /** Human-readable result message */
  message: string;
  /** Time taken to deliver the test notification in milliseconds */
  deliveryTime?: number;
  /** Details about any error that occurred */
  errorDetails?: string;
}

// In-App Notifications

/**
 * Represents an in-app notification displayed to the user
 */
export interface InAppNotificationDto {
  /** Unique identifier for the notification */
  id: number;
  /** User ID the notification belongs to */
  userId?: string;
  /** Title of the notification */
  title: string;
  /** Body/message content of the notification */
  message: string;
  /** Type of notification (e.g., 'info', 'warning', 'error', 'success') */
  type: string;
  /** Category of the notification (e.g., 'price_alert', 'new_listing', 'system') */
  category?: string;
  /** Whether the notification has been read */
  isRead: boolean;
  /** ISO timestamp of when the notification was created */
  createdAt: string;
  /** ISO timestamp of when the notification was read */
  readAt?: string;
  /** Optional link to navigate to when clicking the notification */
  actionUrl?: string;
  /** Optional metadata associated with the notification */
  metadata?: Record<string, unknown>;
}

// Price Alert History

/**
 * Preview information for a matching boat in alert history
 */
export interface MatchingBoatPreviewDto {
  /** Unique identifier for the boat */
  id: number;
  /** Boat listing title */
  title: string;
  /** Current price */
  price?: number;
  /** Year of manufacture */
  year?: number;
  /** Boat make */
  make?: string;
  /** Boat model */
  model?: string;
  /** Location string */
  location?: string;
  /** Price before drop (for price drop alerts) */
  oldPrice?: number;
  /** Amount price dropped by */
  priceDropAmount?: number;
  /** Percentage price dropped by */
  priceDropPercentage?: number;
}

/**
 * Price alert trigger history record
 */
export interface PriceAlertHistoryDto {
  /** Unique identifier for the history record */
  id: number;
  /** ID of the price alert that triggered */
  priceAlertId: number;
  /** Name of the alert */
  alertName: string;
  /** ISO timestamp of when the alert triggered */
  triggeredAt: string;
  /** Reason for trigger: 'price_drop', 'new_listing', 'criteria_match' */
  triggerReason: string;
  /** Number of boats that matched the alert criteria */
  matchingBoatCount: number;
  /** List of matching boat IDs */
  matchingBoatIds: number[];
  /** Price drop amount (for price_drop triggers) */
  priceDropAmount?: number;
  /** Price drop percentage (for price_drop triggers) */
  priceDropPercentage?: number;
  /** Whether notifications were sent successfully */
  notificationSent: boolean;
  /** List of notification channels used (email, sms, push) */
  notificationChannels: string[];
  /** Error message if notification failed */
  notificationError?: string;
  /** Preview of matching boats (up to 5) */
  matchingBoatsPreview?: MatchingBoatPreviewDto[];
  // Smart Alert Tracking Fields
  /** Smart alert type (matches parent alert's SmartAlertType) */
  smartAlertType?: number;
  /** Match score (DealScore, SimilarityScore, etc.) */
  matchScore?: number;
  /** Human-readable match reasons */
  matchReasons?: string[];
}

/**
 * Paginated response for alert history
 */
export interface PaginatedAlertHistoryResponse {
  /** List of alert history items */
  items: PriceAlertHistoryDto[];
  /** Total number of items */
  totalCount: number;
  /** Current page number */
  page: number;
  /** Number of items per page */
  pageSize: number;
  /** Total number of pages */
  totalPages: number;
  /** Whether there's a next page */
  hasNextPage: boolean;
  /** Whether there's a previous page */
  hasPreviousPage: boolean;
}

// Bulk Operations

/**
 * Request for bulk alert status toggle
 */
export interface BulkAlertStatusRequest {
  /** List of alert IDs to update */
  alertIds: number[];
  /** New active status */
  isActive: boolean;
}

/**
 * Request for bulk alert deletion
 */
export interface BulkAlertDeleteRequest {
  /** List of alert IDs to delete */
  alertIds: number[];
}

/**
 * Response from bulk operations
 */
export interface BulkOperationResponse {
  /** Number of successfully processed items */
  successCount: number;
  /** Number of failed items */
  failureCount: number;
  /** List of IDs that failed */
  failedIds: number[];
  /** Human-readable result message */
  message: string;
}

// Smart Alert Types (Pro+ Features)

/**
 * Smart alert type enum (types >= 10 require Pro+ subscription)
 */
export enum SmartAlertType {
  /** Standard price drop alert (no subscription required) */
  PriceDrop = 0,
  /** New listing alert (no subscription required) */
  NewListing = 1,
  /** Criteria match alert (no subscription required) */
  CriteriaMatch = 2,
  /** Great deal finder - high deal score boats (Pro+ required) */
  GreatDeal = 10,
  /** Similar to specific boat (Pro+ required) */
  SimilarToBoat = 20,
  /** Similar to user's favorites (Pro+ required) */
  SimilarToFavorites = 21,
  /** New results for a saved search (integration alert) */
  SavedSearchMatch = 40,
  /**
   * New listing matching a favorited boat model (design). Created
   * automatically when a user favorites a boat via BoatsManager
   * (UserFavoriteBoats) — integration alert, no subscription required.
   */
  NewListingForFavoritedModel = 42,
  /** Price drop on a favorited boat (integration alert) */
  FavoritePriceDrop = 50
}

/**
 * Response from smart alert creation endpoints
 */
export interface SmartAlertCreatedResponse {
  /** ID of the created alert */
  alertId: number;
  /** Type of smart alert created (e.g., "SimilarToBoat", "GreatDeal") */
  alertType: string;
  /** Human-readable message describing the alert */
  message: string;
}

/**
 * Monitoring summary with counts across alert categories
 */
export interface MonitoringSummary {
  watchedBoats: number;
  savedSearches: number;
  smartDiscoveries: number;
  matchesThisWeek: number;
  tierLimits: TierLimits;
}

/**
 * Tier-based limits for alert categories
 */
export interface TierLimits {
  /** Null means unlimited (Pro/Enterprise) */
  maxWatchedBoats: number | null;
  /** Null means unlimited (Pro/Enterprise) */
  maxSavedSearches: number | null;
  smartDiscoveriesEnabled: boolean;
}

/**
 * Request for creating a great deals smart alert
 */
export interface WatchDealsRequest {
  /** Optional custom name for the alert */
  name?: string;
  /** Optional description of what this alert monitors */
  description?: string;
  /** Minimum deal score (0-100) to trigger the alert. Default 75. */
  minDealScore?: number;
  /** Minimum condition score (0-100) for quality filtering */
  minConditionScore?: number;
  /** List of boat manufacturers to include */
  makes?: string[];
  /** List of boat models to include */
  models?: string[];
  /** List of boat types to include */
  boatTypes?: string[];
  /** Minimum price filter */
  minPrice?: number;
  /** Maximum price filter */
  maxPrice?: number;
  /** Minimum length filter in feet */
  minLength?: number;
  /** Maximum length filter in feet */
  maxLength?: number;
  /** Minimum model year filter */
  minYear?: number;
  /** Maximum model year filter */
  maxYear?: number;
}

/**
 * Request for creating a price alert with smart alert support
 */
export interface CreatePriceAlertRequest {
  /** Listing ID to monitor (0 for filter-based alerts) */
  listingId?: number;
  /** Target price threshold */
  targetPrice?: number;
  /** Alert type (PriceReduction, PriceIncrease, etc.) */
  alertType?: string;
  /** Whether alert is active */
  isActive?: boolean;
  /** Optional notes */
  notes?: string;
  /** Alert display name */
  name?: string;
  /** Alert description */
  description?: string;
  /** Maximum price filter */
  maxPrice?: number;
  /** Minimum price filter */
  minPrice?: number;
  /** Minimum length filter */
  minLength?: number;
  /** Maximum length filter */
  maxLength?: number;
  /** Minimum year filter */
  minYear?: number;
  /** Maximum year filter */
  maxYear?: number;
  /** Manufacturers to include */
  makes?: string[];
  /** Models to include */
  models?: string[];
  /** Locations to monitor */
  locations?: string[];
  /** Boat types to include */
  boatTypes?: string[];
  /** Required features */
  requiredFeatures?: string[];
  /** Email notifications enabled */
  emailEnabled?: boolean;
  /** SMS notifications enabled */
  smsEnabled?: boolean;
  /** Push notifications enabled */
  pushEnabled?: boolean;
  /** Alert frequency */
  alertFrequency?: string;
  /** Minimum percentage drop to trigger */
  priceDropThreshold?: number;
  // Smart Alert Fields (Pro+ required for types >= 10)
  /** Smart alert type */
  smartAlertType?: SmartAlertType;
  /** Minimum deal score for GreatDeal alerts */
  minDealScore?: number;
  /** Minimum condition score */
  minConditionScore?: number;
  /** Target market position ("undervalued" | "fair") */
  targetMarketPosition?: string;
  /** Boat ID to find similar boats (SimilarToBoat alert) */
  watchedBoatListingId?: number;
  /** Similarity threshold (0-1) */
  similarityThreshold?: number;
  /** Watch boats similar to favorites */
  watchFavoriteSimilar?: boolean;
}

/**
 * Helper function to check if a smart alert type requires Pro+ subscription
 */
export function isProSmartAlert(alertType: SmartAlertType): boolean {
  return alertType >= 10;
}

/**
 * Get display name for smart alert type
 */
export function getSmartAlertTypeName(alertType: SmartAlertType): string {
  switch (alertType) {
    case SmartAlertType.PriceDrop:
      return 'Price Drop';
    case SmartAlertType.NewListing:
      return 'New Listing';
    case SmartAlertType.CriteriaMatch:
      return 'Criteria Match';
    case SmartAlertType.GreatDeal:
      return 'Great Deal Finder';
    case SmartAlertType.SimilarToBoat:
      return 'Similar to Boat';
    case SmartAlertType.SimilarToFavorites:
      return 'Similar to Favorites';
    case SmartAlertType.SavedSearchMatch:
      return 'Saved Search Results';
    case SmartAlertType.NewListingForFavoritedModel:
      return 'New Listing of Favorited Model';
    case SmartAlertType.FavoritePriceDrop:
      return 'Favorite Price Drop';
    default:
      return 'Unknown';
  }
}

/**
 * Get description for smart alert type
 */
export function getSmartAlertTypeDescription(alertType: SmartAlertType): string {
  switch (alertType) {
    case SmartAlertType.PriceDrop:
      return 'Get notified when price falls below your threshold';
    case SmartAlertType.NewListing:
      return 'Alert when new boats match your criteria';
    case SmartAlertType.CriteriaMatch:
      return 'Notify when boats are updated to match your filters';
    case SmartAlertType.GreatDeal:
      return 'AI finds boats with exceptional value (deal score)';
    case SmartAlertType.SimilarToBoat:
      return 'Find boats similar to one you like';
    case SmartAlertType.SimilarToFavorites:
      return 'Discover boats similar to your favorites';
    case SmartAlertType.SavedSearchMatch:
      return 'New results for your saved search';
    case SmartAlertType.NewListingForFavoritedModel:
      return 'New listings for a boat model you follow';
    case SmartAlertType.FavoritePriceDrop:
      return 'Price dropped on a favorited boat';
    default:
      return '';
  }
}

/**
 * Check if an alert type is an integration alert (SavedSearch or Favorite)
 */
export function isIntegrationAlert(alertType: SmartAlertType): boolean {
  return alertType >= 40;
}

// SignalR Alert Events

/**
 * SignalR payload for price alert triggered event
 */
export interface PriceAlertTriggeredEvent {
  /** ID of the alert that triggered */
  alertId: number;
  /** Name of the alert */
  alertName: string;
  /** Number of matching boats */
  matchCount: number;
  /** Number of boats with price drops */
  priceDropCount: number;
  /** Trigger reason */
  triggerReason: 'price_drop' | 'new_listing' | 'criteria_match';
  /** When the alert triggered */
  triggeredAt: string;
  /** Preview of top matching boats */
  topBoats: {
    id: number;
    title: string;
    price?: number;
    year?: number;
    length?: number;
    location?: string;
    priceDropAmount?: number;
    priceDropPercentage?: number;
  }[];
}
