// Shared DTO types for the analytics tab stores. Mirrors the .NET DTOs
// from DTOs/Analytics/* and DTOs/Boats/TopDealDto.cs.

export interface MarketAlertDto {
	id: number;
	title: string;
	description: string;
	type: string;
	action?: string;
	severity: string;
	createdAt: string;
	category?: string;
	relatedValue?: number;
	relatedEntityType?: string;
	relatedEntityId?: number;
	isRead: boolean;
	isActive: boolean;
}

export interface TopPerformerDto {
	rank: number;
	manufacturer: string;
	volume: number;
	avgPrice: string;
	avgPriceValue: number;
	change: string;
	changePercent: number;
	newListings30d: number;
	soldListings30d: number;
	marketShare: number;
	trend: string;
}

export interface InsightAttribution {
	sampleSize: number;
	windowStart?: string | null;
	windowEnd?: string | null;
	varianceCoeff?: number | null;
	computedAtUtc: string;
	source: string;
}

export interface MarketInsightDto {
	id: number;
	title: string;
	insight: string;
	confidence: number;
	impact: string;
	category: string;
	generatedAt: string;
	sourceData?: string;
	recommendedAction?: string;
	relatedMakes: string[];
	timeframeApplies?: string;
	attribution?: InsightAttribution;
}

export interface MonthlyForecastPoint {
	month: string;
	projectedValue: number;
	lowerBound: number;
	upperBound: number;
	isHistorical: boolean;
}

export type GrowthForecastStatus = 'Ok' | 'LowSignal';

export interface GrowthForecastDto {
	/**
	 * W7-4: 'LowSignal' when R² < 0.1 — UI shows "insufficient data" badge
	 * instead of the projected percent.
	 */
	status: GrowthForecastStatus;
	projectedGrowthPercent: number;
	confidenceInterval: number;
	trend: string;
	timeframe: string;
	monthlyProjections: MonthlyForecastPoint[];
	keyDrivers: string[];
	seasonalAdjustmentFactor: number;
	generatedAt: string;
	methodology?: string;
}


export interface WatchlistMoverDto {
	boatListingId: number;
	title?: string;
	make?: string;
	model?: string;
	year?: number;
	currentPrice: number;
	priceAtWindowStart: number;
	priceDelta: number;
	priceDeltaPercent: number;
	daysOnMarket: number;
	dealScore?: number | null;
	primaryImageUrl?: string | null;
	lastUpdatedDate: string;
	firstSeenDate: string;
	authenticityScore?: number | null;
}

export interface WatchlistKpi {
	count: number;
	currentTotalValue: number;
	valueThirtyDaysAgo?: number | null;
	deltaAbsolute?: number | null;
	deltaPercent?: number | null;
}

export interface BestDealKpi {
	boatListingId: number;
	title?: string;
	make?: string;
	model?: string;
	year?: number;
	price: number;
	dealScore: number;
	primaryImageUrl?: string | null;
	matchedSavedSearch: boolean;
}

export interface AlertsKpi {
	matchesThisWeek: number;
	activeSubscriptions: number;
}

export interface MarketDirectionKpi {
	segmentLabel: string;
	thirtyDayPercent?: number | null;
	sampleSize: number;
	savedSearchId?: number | null;
}

export interface UserKpisDto {
	watchlist: WatchlistKpi;
	bestDeal?: BestDealKpi | null;
	alerts: AlertsKpi;
	marketDirection: MarketDirectionKpi;
	computedAt: string;
}

export interface TopDealDto {
	boatListingId: number;
	title: string;
	make?: string;
	model?: string;
	year?: number;
	lengthOverall?: number;
	price: number;
	dealScore: number;
	pricePerFoot?: number | null;
	primaryImageUrl?: string | null;
	firstSeenDate: string;
	lastUpdatedDate: string;
	daysOnMarket: number;
	hasRecentPriceReduction: boolean;
	authenticityScore?: number | null;
}

export interface BoatResearchRequest {
	boatMake: string;
	boatModel?: string;
	year?: number;
	researchQuestion?: string;
	includeForums?: boolean;
	includeReviews?: boolean;
	includeHistory?: boolean;
	includeMarket?: boolean;
	maxIterations?: number;
}

export interface BoatResearchResponse {
	success: boolean;
	boatMake: string;
	boatModel: string;
	year?: number;
	researchQuestion?: string;
	summary: string;
	sourcesSearched: string[];
	iterations: number;
	totalTokens: number;
	error?: string;
	warning?: string;
}

export interface PricePredictionRequest {
	boatListingId?: number;
	make?: string;
	model?: string;
	lengthFeet?: number;
	year?: number;
	timeHorizon?: '6months' | '1year' | '3years';
}

export type PricePredictionSource = 'ModelPersisted' | 'PythonMl' | 'Heuristic';

export interface PricePredictionModelCalibration {
	rSquared?: number | null;
	sampleSize?: number | null;
	meanAbsoluteError?: number | null;
}

export interface PricePredictionDto {
	status: 'Ok' | 'InsufficientData';
	statusReason?: string;
	predictedPrice?: number | null;
	confidenceScore?: number | null;
	minPrice?: number | null;
	maxPrice?: number | null;
	factors: string[];
	timeHorizon?: string;
	source?: PricePredictionSource;
	rSquared?: number | null;
	modelCalibration?: PricePredictionModelCalibration | null;
}

/**
 * Canonical analytics deals response — fed by /api/analytics/deals (W7-1).
 * The backend computes the 30-day price-drop% inline; null means the listing
 * has no qualifying price history in the window.
 */
export interface DealSummary {
	listingId: number;
	title: string;
	dealScore: number;
	priceDropPercent: number | null;
}

export interface DealsResponse {
	deals: DealSummary[];
	lastUpdated: string;
}

export interface NarrativeSource {
	title: string;
	url?: string;
	snippet?: string;
}

export interface MarketContextDto {
	totalListings: number;
	averagePrice: number;
	medianPrice: number;
	priceRange?: { min?: number; max?: number };
	averageDaysOnMarket: number;
	priceChangePct30d?: number | null;
	priceChangePct90d?: number | null;
	inventoryChangePct30d?: number | null;
	priceDropsLast30d?: number | null;
	salesVelocityPerMonth?: number | null;
	verdict?: string | null;
	hotnessScore?: number | null;
	headline?: string | null;
	summary?: string | null;
	insights: string[];
	buyingTips: string[];
	redFlags: string[];
	bestBuyingWindow?: string | null;
	seasonalInsights?: string | null;
	inventoryLevel?: string | null;
	demandIndicators?: string | null;
	marketTrend?: string | null;
	caveats: string[];
	confidence?: number | null;
	sources: NarrativeSource[];
	status: string;
	computedAtUtc: string;
	segmentKey?: string | null;
}

export interface SeasonalPatternsDto {
	season: string;
	category: string;
	priceMultiplier: number;
	demandIndex: number;
	typicalListings: number;
	seasonalTrends: string[];
	bestSellingMonths: string[];
	peakDemandPeriod: string;
}

export interface SavedSearchSummary {
	id: number;
	name: string;
	searchType: string;
	make?: string | null;
	model?: string | null;
	minLength?: number | null;
	maxLength?: number | null;
	minYear?: number | null;
	maxYear?: number | null;
	minPrice?: number | null;
	maxPrice?: number | null;
	location?: string | null;
	createdDate?: string;
	lastRunDate?: string | null;
	resultCount?: number;
	alertEnabled?: boolean;
}
