/**
 * Market analysis page — shared response shapes.
 *
 * The backend returns loosely-typed Records here (and the page predates
 * generated DTOs), so we narrow each tab's incoming data with the
 * interfaces below. Each leaves an index signature so cached responses
 * with extra keys still render without a re-parse.
 */

export interface MarketInsightsData {
  totalListings?: number;
  avgPrice?: number;
  medianPrice?: number;
  minPrice?: number;
  maxPrice?: number;
  // MarketStatsResponse.TopMakes is a List<TopMake> -> JSON array of objects.
  topMakes?: Array<{ name: string; count: number; avgPrice?: number; change?: number }>;
  // MarketStatsResponse.RegionData -> JSON array of region rollups.
  regionData?: Array<{ region: string; count: number; avgPrice: number }>;
  [key: string]: unknown;
}

export interface MarketTrendsData {
  // MarketTrendsDto is flat: priceChange is already a signed percent. There is
  // no nested overallTrend object on the wire — direction is derived from sign.
  period?: string;
  averagePrice?: number;
  priceChange?: number;
  totalListings?: number;
  soldListings?: number;
  [key: string]: unknown;
}

export interface PricePredictionsData {
  status?: 'Ok' | 'InsufficientData';
  statusReason?: string | null;
  predictedPrice?: number | null;
  confidenceScore?: number | null;
  minPrice?: number | null;
  maxPrice?: number | null;
  factors?: string[];
  timeHorizon?: string;
  [key: string]: unknown;
}

export interface MarketSegmentData {
  // MarketSegmentDto on the wire: segmentName/count (not name/listingCount).
  segmentName?: string;
  count?: number;
  averagePrice?: number;
  marketShare?: number; // already 0–100, do NOT ×100
  trendDirection?: string;
  [key: string]: unknown;
}

export interface DemandAnalysisData {
  // DemandAnalysisDto: a 0–10 demandScore + a marketTrend string. There is no
  // demandLevel/trend on the wire — the level label is derived from the score.
  category?: string;
  demandScore?: number;
  activeListings?: number;
  recentSales?: number;
  averageTimeToSell?: number;
  marketTrend?: string;
  [key: string]: unknown;
}

export interface CompetitorMetricsData {
  totalListings?: number;
  averagePrice?: number;
  priceCompetitiveness?: number;
  daysOnMarket?: number;
  inventoryTurnover?: number;
  customerSatisfaction?: number;
  [key: string]: unknown;
}

/**
 * Mirror of {@link SailNexus.DTOs.Semantic.CompetitorAnalysisDto} (camelCase
 * on the wire). `marketShare` is already a percentage (0–100), not a 0–1
 * fraction, so it renders without a ×100.
 */
export interface CompetitorData {
  competitorId?: string;
  competitorName?: string;
  marketShare?: number;
  competitiveStrength?: number;
  competitivePosition?: string;
  keyStrengths?: string[];
  keyWeaknesses?: string[];
  differentiationFactors?: string[];
  metrics?: CompetitorMetricsData;
  [key: string]: unknown;
}

/**
 * Mirror of {@link SailNexus.DTOs.Semantic.CompetitiveAnalysisDto}. The
 * `POST /api/market/competitive-analysis` action returns competitors under
 * `competitors` (not `topCompetitors`).
 */
export interface CompetitiveAnalysisData {
  marketCategory?: string;
  marketPosition?: string;
  overallCompetitiveScore?: number;
  competitors?: CompetitorData[];
  [key: string]: unknown;
}

export interface InventoryAnalysisData {
  totalInventory?: number;
  averageDaysOnMarket?: number;
  // InventoryAnalysisDto.TurnoverRate is a pre-formatted string
  // (e.g. "12.3% quarterly") — render it directly, never × 100.
  turnoverRate?: string;
  [key: string]: unknown;
}

export interface SeasonalPatternsData {
  // SeasonalPatternsDto: peakDemandPeriod (e.g. "July, June, August"),
  // bestSellingMonths, monthlyPatterns. peakSeason/bestValueSeason never existed.
  category?: string;
  peakDemandPeriod?: string;
  bestSellingMonths?: string[];
  monthlyPatterns?: Record<string, { listingCount: number; demandScore: number; trendDirection: string; averagePrice: number }>;
  [key: string]: unknown;
}

/**
 * Mirror of {@link SailNexus.DTOs.Analytics.MarketOpportunityDto} (camelCase
 * on the wire). `POST /api/market/opportunities` returns a single opportunity
 * object — not a list — so the tab renders the fields directly.
 */
export interface MarketOpportunitiesData {
  opportunityType?: string;
  description?: string;
  potentialValue?: number;
  riskScore?: number;
  actionItems?: string[];
  recommendations?: string[];
  timeframe?: string;
  [key: string]: unknown;
}

export interface MarketSentimentData {
  sentimentLabel?: string;
  sentimentScore?: number;
  keyFactors?: string[];
  lastUpdated?: string;
  [key: string]: unknown;
}
