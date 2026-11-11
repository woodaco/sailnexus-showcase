// Dashboard type definitions for user dashboard and analytics
// These match the C# DTOs from the backend
import type { FavoriteBoatDto } from './boat';
import type { SavedSearchDto } from '../services/apiService';

/**
 * Main user dashboard data structure
 * Matches C# DTOs/Analytics/UserDashboard.cs
 */
export interface UserDashboard {
  analytics: UserAnalytics;
  recentFavorites: FavoriteBoatDto[];
  savedSearches: SavedSearchDto[];
  recommendations: RecommendationDto[];
  searchActivity: SearchActivityDto[];
}

/**
 * Search activity entry returned in UserDashboard.searchActivity.
 * Matches C# DTOs/Analytics/SearchActivityDto.cs.
 */
export interface SearchActivityDto {
  id: number;
  userId?: string;
  searchName: string;
  resultCount: number;
  date: string;
  type: string;
  searchType?: string;
  searchQuery?: string;
  createdAt?: string;
}

/**
 * User analytics returned from /api/dashboard/analytics.
 * Matches C# DTOs/Analytics/UserAnalytics.cs.
 */
export interface UserAnalytics {
  totalFavorites: number;
  totalSavedSearches: number;
  totalPriceAlerts: number;
  averageFavoritePrice: number;
  averageFavoriteLength: number;
  favoriteMakes: Record<string, number>;
  engagementScore: number;
  recentActivity: string[];
}

export interface FavoriteSummary {
  total: number;
  recentlyAdded: number;
  withPriceChanges: number;
  items: FavoriteItem[];
}

export interface FavoriteItem {
  id: number;
  boatId: number;
  title?: string;
  make?: string;
  model?: string;
  year?: number;
  price: number;
  mainImageUrl?: string;
  dateAdded: string;
  hasPriceChange: boolean;
  priceChangePercent?: number;
}

export interface SavedSearchSummary {
  total: number;
  withNewResults: number;
  items: SavedSearchItem[];
}

export interface SavedSearchItem {
  id: number;
  name: string;
  newResults: number;
  lastRun?: string;
  notificationEnabled: boolean;
}

export interface PriceAlertSummary {
  total: number;
  triggered: number;
  items: PriceAlertItem[];
}

export interface PriceAlertItem {
  id: number;
  boatTitle?: string;
  targetPrice: number;
  currentPrice?: number;
  alertType: string;
  isTriggered: boolean;
  triggeredAt?: string;
}

export interface RecentActivityItem {
  id: number;
  type: 'view' | 'favorite' | 'search' | 'alert' | 'recommendation';
  description: string;
  timestamp: string;
  relatedBoatId?: number;
  relatedBoatTitle?: string;
  metadata?: Record<string, unknown>;
}

export interface DashboardRecommendation {
  id: number;
  boatId: number;
  title: string;
  make?: string;
  model?: string;
  year?: number;
  price: number;
  mainImageUrl?: string;
  matchScore: number;
  reasons: string[];
  source: string;
}

/** Matches RecommendationDto from the backend dashboard endpoint */
export interface RecommendationDto {
  // Identity
  boatId: number;
  title?: string;
  make?: string;
  model?: string;
  year?: number;

  // Pricing
  price: number;
  pricePerFoot?: number;

  // Dimensions
  lengthOverall?: number;
  beam?: number;
  draft?: number;
  displacement?: number;

  // Location
  city?: string;
  state?: string;
  country?: string;
  location?: string;

  // Specs
  condition?: string;
  hullMaterial?: string;
  rigType?: string;
  keelType?: string;
  boatType?: string;
  engineType?: string;
  engineHours?: number;

  // Accommodations
  berths?: number;
  cabins?: number;
  heads?: number;

  // Images
  mainImageUrl?: string;
  images?: RecommendationImageDto[];

  // Scores & Analysis
  recommendationScore: number;
  dealScore?: number;
  conditionScore?: number;
  blueWaterRating?: number;
  marketPosition?: string;

  // Recommendation Context
  recommendationReasons?: string[];
  recommendationReason?: string;

  // Source
  source?: string;
  sourceUrl?: string;

  // Metadata
  daysOnMarket?: number;
  imageCount?: number;
}

export interface RecommendationImageDto {
  url: string;
  altText?: string;
  isPrimary: boolean;
  displayOrder: number;
}

export interface MarketSnapshot {
  totalListings: number;
  averagePrice: number;
  newListingsToday: number;
  priceChangesToday: number;
  topMakes: TopMakeSnapshot[];
  trendDirection: 'up' | 'down' | 'stable';
  trendPercent: number;
}

export interface TopMakeSnapshot {
  make: string;
  count: number;
  averagePrice: number;
}

export interface UserStats {
  totalViews: number;
  totalSearches: number;
  totalFavorites: number;
  totalAlerts: number;
  memberSince: string;
  lastActive: string;
  subscriptionTier?: string;
}

export interface SearchActivityAnalytics {
  totalSearches: number;
  uniqueSearches: number;
  searchesByDay: DailyCount[];
  topSearchTerms: SearchTermCount[];
  averageResultsPerSearch: number;
  clickThroughRate: number;
}

export interface DailyCount {
  date: string;
  count: number;
}

export interface SearchTermCount {
  term: string;
  count: number;
  lastUsed: string;
}

export interface ViewingPatternsAnalytics {
  totalViews: number;
  uniqueBoatsViewed: number;
  viewsByDay: DailyCount[];
  averageViewDuration: number;
  mostViewedMakes: MakeViewCount[];
  priceRangeViewed: PriceRangeDistribution;
}

export interface MakeViewCount {
  make: string;
  count: number;
  averagePrice: number;
}

export interface PriceRangeDistribution {
  under25k: number;
  from25kTo50k: number;
  from50kTo100k: number;
  from100kTo250k: number;
  over250k: number;
}

export interface PriceAlertMetrics {
  totalAlerts: number;
  activeAlerts: number;
  triggeredAlerts: number;
  alertsByType: AlertTypeCount[];
  averageTargetPrice: number;
  successRate: number;
}

export interface AlertTypeCount {
  type: string;
  count: number;
}

export interface FavoriteMetrics {
  totalFavorites: number;
  activeFavorites: number;
  removedFavorites: number;
  favoritesByMonth: MonthlyCount[];
  topFavoritedMakes: MakeFavoriteCount[];
}

export interface MonthlyCount {
  month: string;
  count: number;
}

export interface MakeFavoriteCount {
  make: string;
  count: number;
}

export interface AnalyticsRecommendation {
  type: string;
  priority: string;
  message: string;
  actionUrl?: string;
}

/**
 * User preferences for dashboard customization
 */
export interface UserPreferencesDto {
  dashboardLayout: DashboardLayoutPreference;
  notifications: NotificationPreferences;
  searchDefaults: SearchDefaultPreferences;
  displaySettings: DisplaySettings;
  privacy?: PrivacyPreferences;
}

export interface PrivacyPreferences {
  showProfile: boolean;
  shareSearchHistory: boolean;
  allowAnalytics: boolean;
  marketingEmails: boolean;
}

export interface DashboardLayoutPreference {
  showFavorites: boolean;
  showSavedSearches: boolean;
  showPriceAlerts: boolean;
  showRecommendations: boolean;
  showMarketSnapshot: boolean;
  widgetOrder: string[];
}

export interface NotificationPreferences {
  emailEnabled: boolean;
  pushEnabled: boolean;
  priceAlertNotifications: boolean;
  newListingNotifications: boolean;
  savedSearchNotifications: boolean;
  marketUpdateNotifications: boolean;
  weeklyDigest?: boolean;
  frequency: 'realtime' | 'daily' | 'weekly';
}

export interface SearchDefaultPreferences {
  defaultSortBy: string;
  defaultPageSize: number;
  defaultViewMode: 'grid' | 'list' | 'map';
  rememberLastSearch: boolean;
  defaultFilters?: Record<string, unknown>;
}

export interface DisplaySettings {
  currency: string;
  measurementUnit: 'imperial' | 'metric';
  dateFormat: string;
  timezone: string;
  theme: 'light' | 'dark' | 'system';
  defaultSearchRadius?: number;
  showPriceHistory?: boolean;
}

/**
 * Recently viewed boat DTO matching the backend RecentlyViewedBoatDto
 */
export interface RecentlyViewedBoatDto {
  id: number;
  boatListingId: number;
  boatName?: string;
  make?: string;
  model?: string;
  price: number;
  imageUrl?: string;
  viewedAt: string;
}

/**
 * Activity timeline item types matching backend ActivityTimelineType enum
 */
export type ActivityTimelineType = 'Favorited' | 'SearchCreated' | 'AlertSet' | 'BoatViewed';

/**
 * Activity timeline item matching the backend ActivityTimelineItemDto
 */
export interface ActivityTimelineItemDto {
  type: ActivityTimelineType;
  title: string;
  description: string;
  timestamp: string;
  relatedEntityId?: number;
}

/**
 * Dashboard activity response matching the backend DashboardActivityResponse
 */
export interface DashboardActivityResponse {
  items: ActivityTimelineItemDto[];
  totalCount: number;
}
