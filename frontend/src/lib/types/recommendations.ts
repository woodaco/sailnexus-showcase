// Recommendation system types that match the backend DTOs

export interface BoatRecommendationDto {
  boatId: number;
  title: string;
  price: number;
  location: string;
  city?: string;
  state?: string;
  country?: string;
  latitude?: number;
  longitude?: number;
  imageUrl: string;
  mainImageUrl?: string;
  year: number;
  lengthOverall: number;
  make: string;
  model: string;
  
  // Scoring components
  matchScore: number;
  valueScore: number;
  conditionScore: number;
  dealScore: number;
  recommendationScore: number;
  
  // Match analysis
  matchReasons: string[];
  pros: string[];
  cons: string[];
  aiAnalysis: string;
  
  // Financial estimates
  monthlyPayment: number;
  insuranceEstimate: number;
  maintenanceEstimate: number;
  
  // Market analysis
  marketPosition: string;
  similarBoatsAvgPrice: number;
  daysOnMarket: number;
  hasRecentPriceChange: boolean;
  
  // Timing and urgency
  urgencyLevel: string;
  timingAdvice: string;
  isSeasonalOpportunity: boolean;
}

// Enum-based sort options for type-safe recommendation sorting
export const RecommendationSortBy = {
  RECOMMENDATION_SCORE: 'recommendation_score',
  PRICE_LOW: 'price_low',
  PRICE_HIGH: 'price_high',
  YEAR_NEW: 'year_new',
  YEAR_OLD: 'year_old',
  LENGTH: 'length',
  DAYS_ON_MARKET: 'days_on_market',
  DEAL_SCORE: 'deal_score',
} as const;

export type RecommendationSortByValue = typeof RecommendationSortBy[keyof typeof RecommendationSortBy];

export interface RecommendationFilters {
  minPrice: number | null;
  maxPrice: number | null;
  location: string;
  state: string;
  maxDistance: number;
  boatTypes: string[];
  makes: string[];
  minYear: number | null;
  maxYear: number | null;
  minLength: number | null;
  maxLength: number | null;
  count: number;
  sortBy: RecommendationSortByValue;
  includeSeasonalDeals: boolean;
  onlyHighRated: boolean;
  maxTravelCost: number | null;
}

export interface RecommendationInsights {
  summary: string;
  keyFindings: string[];
}

export interface AlternativeOption {
  /** Machine key for the alternative group (e.g. "budget_increase"). Not for display. */
  category: string;
  /** Human-readable heading built by the backend (e.g. "Consider increasing budget by 20%"). */
  title?: string;
  description: string;
  boatIds: number[];
  avgPrice: number;
  count: number;
}

export type MarketContextStatus =
  | 'Ok'
  | 'StatsOnlyNarrativeUnavailable'
  | 'InsufficientData';

export interface TopLocationStat {
  location: string;
  count: number;
  averagePrice: number;
  medianDaysOnMarket: number;
}

export interface TopMakeModelStat {
  make: string;
  model: string;
  count: number;
  medianPrice: number;
  priceChangePct90d: number | null;
}

export interface MarketDemandBreakdown {
  score: number | null;
  totalViewsLast30d: number | null;
  totalFavoritesLast30d: number | null;
  brokerInquiriesLast30d: number | null;
  showingRequestsLast30d: number | null;
  financingInquiriesLast30d: number | null;
}

export interface NarrativeSource {
  tool: string;
  url: string | null;
}

export interface MarketContext {
  totalListings: number;
  averagePrice: number;
  medianPrice: number;
  priceRange: {
    min: number;
    max: number;
    p25: number | null;
    p75: number | null;
  };
  averageDaysOnMarket: number;

  priceChangePct30d: number | null;
  priceChangePct90d: number | null;
  inventoryChangePct30d: number | null;
  priceDropsLast30d: number | null;
  salesVelocityPerMonth: number | null;

  topLocations: TopLocationStat[];
  topMakeModels: TopMakeModelStat[];
  demand: MarketDemandBreakdown;

  verdict: string | null;
  hotnessScore: number | null;
  headline: string | null;
  summary: string | null;
  insights: string[];
  buyingTips: string[];
  redFlags: string[];
  bestBuyingWindow: string | null;
  seasonalInsights: string | null;
  inventoryLevel: string | null;
  demandIndicators: string | null;
  marketTrend: string | null;
  caveats: string[];
  confidence: number | null;
  sources: NarrativeSource[];

  status: MarketContextStatus;
  computedAtUtc: string;
  segmentKey: string | null;
}

export interface PersonalizationScore {
  score: number;
  dataPoints: number;
  hasExplicitPreferences: boolean;
  hasBehavioralData: boolean;
  interactionCount: number;
  preferenceCompleteness: number;
}

export interface RecommendationResult {
  recommendations: BoatRecommendationDto[];
  insights: RecommendationInsights;
  alternatives: AlternativeOption[];
  marketContext: MarketContext;
  personalizationScore: PersonalizationScore;
}

export interface RecommendationRequest {
  minPrice?: number;
  maxPrice?: number;
  minLength?: number;
  maxLength?: number;
  makes?: string[];
  locations?: string[];
  count: number;
}

// User interaction types for behavior tracking
export interface UserInteraction {
  boatId: number;
  interactionType: string;
  timestamp: Date;
  properties?: Record<string, unknown>;
}

export interface UserPreferences {
  preferredMinPrice?: number;
  preferredMaxPrice?: number;
  preferredMinLength?: number;
  preferredMaxLength?: number;
  preferredMakes: string[];
  preferredLocations: string[];
  preferredEquipment: string[];
  experienceLevel: number;
  riskTolerance: number;
  intendedUse: string;
}

// Market trend prediction
export interface MarketTrendPrediction {
  trendDirection: string;
  confidence: number;
  timeFrame: string;
  keyFactors: string[];
  priceOutlook: string;
  recommendedActions: string[];
}