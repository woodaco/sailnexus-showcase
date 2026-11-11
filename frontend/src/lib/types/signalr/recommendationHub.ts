// Auto-derived from Constants/SignalRMethods.cs (Recommendation).
// Single source of truth for RecommendationHub broadcast payloads.

export interface MarketTrendsUpdatePayload {
  trends: unknown[];
  segment?: string;
  timestamp: string;
}

export interface NewRecommendationsAvailablePayload {
  userId?: string;
  count: number;
  recommendations?: unknown[];
  reason?: string;
  timestamp: string;
}

export interface RecommendationScoreUpdatePayload {
  userId?: string;
  boatId: number;
  score: number;
  previousScore?: number;
  timestamp: string;
}

export interface DealQualityUpdatePayload {
  boatId: number;
  qualityScore: number;
  classification?: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface DealQualityErrorPayload {
  boatId?: number;
  error: string;
  timestamp: string;
}

export interface SeasonalInsightsUpdatePayload {
  season: string;
  insights: unknown[];
  timestamp: string;
}

export interface SimilarBoatsFoundPayload {
  sourceBoatId: number;
  similarBoats: unknown[];
  timestamp: string;
}

export interface PersonalizedRecommendationsPayload {
  userId: string;
  recommendations: unknown[];
  timestamp: string;
}

export interface RecommendationErrorPayload {
  userId?: string;
  error: string;
  details?: Record<string, unknown>;
  timestamp: string;
}

export interface TrendingBoatsUpdatePayload {
  boats: unknown[];
  segment?: string;
  timestamp: string;
}

export interface InteractionTrackedPayload {
  userId: string;
  boatId: number;
  interactionType: string;
  timestamp: string;
}

export interface CacheClearedPayload {
  userId?: string;
  scope: string;
  timestamp: string;
}

export interface HotDealsUpdatePayload {
  deals: unknown[];
  timestamp: string;
}

export interface RecommendationsUpdatedPayload {
  userId?: string;
  reason?: string;
  count?: number;
  timestamp: string;
}

export interface PreferencesUpdatedPayload {
  userId: string;
  changes?: Record<string, unknown>;
  timestamp: string;
}

export interface RecommendationHubEvents {
  MarketTrendsUpdate: MarketTrendsUpdatePayload;
  NewRecommendationsAvailable: NewRecommendationsAvailablePayload;
  RecommendationScoreUpdate: RecommendationScoreUpdatePayload;
  DealQualityUpdate: DealQualityUpdatePayload;
  DealQualityError: DealQualityErrorPayload;
  SeasonalInsightsUpdate: SeasonalInsightsUpdatePayload;
  SimilarBoatsFound: SimilarBoatsFoundPayload;
  PersonalizedRecommendations: PersonalizedRecommendationsPayload;
  RecommendationError: RecommendationErrorPayload;
  TrendingBoatsUpdate: TrendingBoatsUpdatePayload;
  InteractionTracked: InteractionTrackedPayload;
  CacheCleared: CacheClearedPayload;
  HotDealsUpdate: HotDealsUpdatePayload;
  RecommendationsUpdated: RecommendationsUpdatedPayload;
  PreferencesUpdated: PreferencesUpdatedPayload;
}
