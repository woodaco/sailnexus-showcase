// Price history interface for tracking price changes
export interface PriceHistory {
	date: string;
	price: number;
	source?: string;
}

// Deal Analysis Result interface
export interface DealAnalysisResult {
	boatId: number;
	dealScore: number;
	pricePerFoot: number;
	priceVsMarket: number;
	priceChangePercent: number;
	hasRecentPriceReduction: boolean;
	daysOnMarket: number;
	marketComparison: MarketComparisonData;
	analysis: string;
	strengths: string[];
	concerns: string[];
	recommendation: string;
	generatedAt: string;
	dealScoreBasis?: ScoreBasis;
}

/**
 * Per-id access status returned by POST /api/listings/deal-analyses-batch.
 * Mirrors `SailNexus.DTOs.Boats.DealAnalysisAccessStatus`. Distinguishes
 * tier-denial ("upgrade for this feature") from "no such listing" so the
 * /app/deals page can render the correct empty state instead of conflating
 * the two as "No Deals Found".
 */
export type DealAnalysisAccessStatus = 'Allowed' | 'DeniedTier' | 'NotFound';

export interface DealAnalysisBatchItem {
	listingId: number;
	status: DealAnalysisAccessStatus;
	analysis?: DealAnalysisResult | null;
}

export interface DealAnalysisBatchResponse {
	items: DealAnalysisBatchItem[];
	/** True when caller's subscription plan grants deal-analysis access. */
	tierAllowed: boolean;
	allowedCount: number;
	deniedTierCount: number;
	notFoundCount: number;
}

export interface MarketComparisonData {
	averagePrice: number;
	medianPrice: number;
	minPrice: number;
	maxPrice: number;
	sampleSize: number;
	percentile: number;
}

// Boat Feature Filter interface - supports both simple and NLP-extracted formats
export interface BoatFeatureFilter {
	// Simple format
	name?: string;
	required?: boolean;
	category?: string;
	// NLP-extracted format
	feature?: string;
	importance?: string;
	specificRequirements?: string[];
}

// Boat interface - represents boat model/design data from backend BoatDto (camelCase to match JSON serialization)
export interface Boat {
	id: number;
	make: string;
	model: string;
	alternateName?: string;
	yearIntroduced?: number;
	yearDiscontinued?: number;
	lengthOverall?: number;
	lengthWaterline?: number;
	beam?: number;
	draft?: number;
	draftMinimum?: number;
	draftMaximum?: number;
	displacement?: number;
	ballast?: number;
	ballastType?: string;
	sailArea?: number;
	sailAreaReported?: number;
	sailAreaMain?: number;
	sailAreaJib?: number;
	sailAreaSpinnaker?: number;
	sailAreaTotal?: number;
	mastHeight?: number;
	hullType?: string;
	hullTypeDetailed?: string;
	hullMaterial?: string;
	hullConfiguration?: string;
	rigType?: string;
	riggingTypeDetailed?: string;
	constructionMethod?: string;
	keelType?: string;
	keelOptions?: string;
	designer?: string;
	designerFull?: string;
	builder?: string;
	builderHistory?: string;
	comfortRatio?: number;
	capsizeScreeningFormula?: number;
	displacementLengthRatio?: number;
	sailAreaDisplacementRatio?: number;
	hullSpeed?: number;
	cabins?: number;
	berths?: number;
	heads?: number;
	showers?: number;
	galleyType?: string;
	interiorLayout?: string;
	engine?: string;
	engineType?: string;
	engineHP?: number;
	engineStandard?: string;
	engineMakeModel?: string;
	engineHorsepowerStandard?: number;
	engineFuelType?: string;
	engineOptions?: string;
	fuelCapacity?: number;
	waterCapacity?: number;
	holdingCapacity?: number;
	holdingTankCapacity?: number;
	maxSpeed?: number;
	cruisingSpeed?: number;
	motorRange?: number;
	phrfRating?: number;
	historicalNotes?: string;
	description?: string;
	unitsBuilt?: number;
	category?: string;
	boatType?: string;
	intendedUse?: string;
	ceCategory?: string;
	buildQuality?: string;
	sailboatDataUrl?: string;
	wikipediaUrl?: string;
	officialWebsite?: string;
	notes?: string;
	isActive: boolean;
	createdDate: string;
	lastUpdatedDate?: string;
	listingCount: number;
	averageListingPrice?: number;
	medianListingPrice?: number;
	images?: BoatImage[];
	primaryImageUrl?: string;

	// User submission tracking
	submissionStatus?: string;
	isUserSubmitted?: boolean;
	submittedByUserId?: number;
	approvedByUserId?: number;
	approvedDate?: string;
	moderationNotes?: string;
}

// BoatListing interface - represents a boat for sale from backend BoatListingDto (camelCase to match JSON serialization)
export interface BoatListing {
	id: number;
	title?: string;
	make?: string;
	model?: string;
	year?: number;
	price: number;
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
	imageCount: number;
	blueWaterRating?: BlueWaterRating | number;
	dealScore: number | null;
	dealScoreBasis?: ScoreBasis;
	lastUpdatedDate: string;
	brokerName?: string;
	brokerCompany?: string;
	hullMaterial?: string;
	rigType?: string;
	hasPriceReduction: boolean;
	distanceFromSearch?: number;
	condition?: string;
	currency?: string;
	imageUrls: string[];
	createdAt: string;
	updatedAt: string;
	virtualTourUrl?: string;
	description?: string;
	displacement?: number;
	/** 0–1 fraction of core searchable specs populated (backend-computed). */
	specCompleteness?: number;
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
	images?: BoatImage[];
	priceHistory?: PriceHistory[];
	pricePerFoot?: number;
	estimatedTravelCost?: number;
	totalCostWithTravel?: number;
	daysOnMarket?: number;
	isProFeature?: boolean;
	isActive?: boolean;

	// Additional properties for boat details and calculations
	capsizeScreening?: number;
	motionComfort?: number;
	bridgedeckClearance?: number;
	similarBoats?: BoatListing[];

	// Comfort and performance ratios
	comfortRatio?: number;
	capsizeScreeningFormula?: number;
	displacementLengthRatio?: number;
	sailAreaDisplacementRatio?: number;
	hullSpeed?: number;

	// Additional missing properties from boat specifications
	hullType?: string;
	rudderType?: string;
	designer?: string;
	builder?: string;
	hullNumber?: string;
	engineMake?: string;
	sailArea?: number;
	mainSailArea?: number;
	jibArea?: number;
	spinnakerArea?: number;
	phrfRating?: number;
	ballast?: number;
	ballastType?: string;
	sailAreaReported?: number;
	mastHeight?: number;
	constructionMethod?: string;
	unitsBuilt?: number;
	category?: string;
	galleyType?: string;
	showers?: number;
	hullTypeDetailed?: string;
	riggingTypeDetailed?: string;
	designerFull?: string;
	builderHistory?: string;
	yearIntroduced?: number;
	yearDiscontinued?: number;
	lengthWaterline?: number;
	draftMinimum?: number;
	draftMaximum?: number;
	sailAreaTotal?: number;
	sailAreaMain?: number;
	sailAreaJib?: number;
	sailAreaSpinnaker?: number;
	historicalNotes?: string;
	averageListingPrice?: number;
	medianListingPrice?: number;
	listingCount?: number;
	primaryImageUrl?: string;
	alternateName?: string;
	engine?: string;
	isNewListing?: boolean;
	isPriceReduced?: boolean;
	isBlueWaterCapable?: boolean;
	ageInYears?: number;
	videos?: BoatVideo[];
	documents?: BoatDocument[];

	// Additional computed/analysis properties
	dealAnalysis?: DealAnalysisResult;
	freeboard?: number; // Freeboard measurement
	displacementRatio?: number; // Displacement/Length ratio

	// Relationship to boat model
	boatId?: number;
	boat?: Boat;

	// User submission tracking
	submissionStatus?: string;
	isUserSubmitted?: boolean;
	submittedByUserId?: number;
	approvedByUserId?: number;
	approvedDate?: string;
	moderationNotes?: string;
	contactName?: string;
	contactEmail?: string;
	contactPhone?: string;
	showContactPublicly?: boolean;
}

export interface BoatImage {
	id: number;
	boatId: number;
	url: string;
	localPath?: string;
	altText?: string;
	displayOrder: number;
	thumbnailUrl?: string;
	caption?: string;
	isPrimary: boolean;
	imageType?: string;
	width?: number;
	height?: number;
	sizeInBytes?: number;
	fileFormat?: string;
	createdDate: string;
	lastUpdatedDate?: string;
	isActive: boolean;
	contentHash?: string;
	isStored?: boolean;
	processedSizes?: {
		thumbnail?: string;
		small?: string;
		medium?: string;
		large?: string;
		original?: string;
	};
	qualityScore?: number;
	aiGeneratedAltText?: string;
	isPrimaryCandidate?: boolean;
	analysisConfidence?: number;
	isAnalyzed?: boolean;
	focalPointX?: number;
	focalPointY?: number;
}

export interface BoatVideo {
	id: number;
	boatId: number;
	url: string;
	title?: string;
	description?: string;
	duration?: number;
	thumbnailUrl?: string;
	videoType?: string;
	provider?: string;
	displayOrder: number;
	createdDate: string;
	isActive: boolean;
}

export interface BoatDocument {
	id: number;
	boatId: number;
	url: string;
	title: string;
	description?: string;
	documentType: string;
	fileSize?: number;
	displayOrder: number;
	createdDate: string;
	isActive: boolean;
}

export interface FavoriteBoatDto {
	id: number;
	boatId: number;
	userId?: string;
	title?: string;
	make?: string;
	model?: string;
	year?: number;
	price: number;
	lengthOverall?: number;
	location?: string;
	mainImageUrl?: string;
	blueWaterRating?: number;
	source?: string;
	sourceUrl?: string;
	dateAdded: string;
	createdAt: string;
	notes?: string;
	hasRecentPriceChange: boolean;
	/** Whether this favorite has an associated price alert */
	hasAlert?: boolean;
	/** The ID of the associated price alert, if any */
	alertId?: number;
	/** Price at the time the user first favorited this boat. */
	priceWhenFavorited?: number;
	/**
	 * CurrentPrice - PriceWhenFavorited. Negative = dropped, positive = went up.
	 * Null/undefined when no delta is known or computable.
	 */
	priceChangeSinceFavorited?: number;
	/** Percent change since favoriting — negative = dropped. */
	priceChangePercent?: number;
	/**
	 * User-declared buying intent for this favorite. Iteration 2 addition.
	 * Wire format is a string (backend JsonStringEnumConverter) — the
	 * `toInterestStatus()` helper in $lib/types/journey normalizes to a number.
	 */
	status?: number | string;
	/** ISO timestamp of the last status change. */
	statusChangedAt?: string;
}

// Favorite boat model (design/specifications, not listings)
export interface FavoriteBoatModelDto {
	id: number;
	boatId: number;
	userId?: string;
	make?: string;
	model?: string;
	yearIntroduced?: number;
	yearDiscontinued?: number;
	lengthOverall?: number;
	beam?: number;
	draft?: number;
	displacement?: number;
	sailArea?: number;
	comfortRatio?: number;
	capsizeScreeningFormula?: number;
	hullSpeed?: number;
	designer?: string;
	builder?: string;
	hullType?: string;
	rigType?: string;
	category?: string;
	primaryImageUrl?: string;
	listingCount: number;
	averageListingPrice?: number;
	minListingPrice?: number;
	maxListingPrice?: number;
	dateAdded: string;
	notes?: string;
}

export interface BlueWaterRating {
	overall: number; // 1-10
	overallScore: number;
	construction: number;
	stability: number;
	seaworthiness: number;
	seaworthinessScore: number;
	selfSufficiencyScore: number;
	handlingScore: number;
	safetyScore: number;
	equipment: number;
	reliability: number;
	comfort: number;
	notes?: string;
}

export interface ComfortRating {
	overall: number; // 1-10
	livingSpace: number;
	storage: number;
	galley: number;
	heads: number;
	ventilation: number;
	noise: number;
	motion: number;
	privacy: number;
	// Index signature for dynamic access
	[key: string]: number;
}

/**
 * Attribution metadata for a computed score. Mirrors `DTOs/Boats/ScoreBasis.cs`.
 * Surface as a tooltip on score badges so users see confidence.
 */
export interface ScoreBasis {
	sampleSize: number;
	segmentKey?: string | null;
	asOfUtc: string; // ISO timestamp
	availableInputs: string[];
	status: 'Ok' | 'InsufficientData';
	statusReason?: string | null;
}

export interface MarketAnalysis {
	marketPosition: 'below' | 'at' | 'above'; // relative to market
	/** Real value-for-money score 1-10. Null when underlying data is insufficient — render '—' with the basis tooltip. */
	priceScore: number | null;
	demandLevel: 'low' | 'medium' | 'high';
	timeOnMarket?: number; // days
	similarListings: number;
	averageMarketPrice?: number;
	priceHistory?: PriceHistoryEntry[];
	investmentPotential: number | null; // 1-10, null when no real price score
	/** Likelihood-of-quick-sale 1-10. Null when underlying data is insufficient. */
	liquidityScore: number | null;
	priceScoreBasis: ScoreBasis;
	liquidityScoreBasis: ScoreBasis;
}

export interface PriceHistoryEntry {
	date: string;
	price: number;
	source: string;
}

export interface ConditionAnalysis {
	overall: number; // 1-10
	hull: number;
	deck: number;
	rigging: number;
	engine: number;
	interior: number;
	electronics: number;
	sails: number;
	notes: string[];
	lastSurvey?: string;
	maintenanceLevel: 'low' | 'medium' | 'high';
}

// Search request for sailboat listings - matches backend BoatListingSearchRequest
export interface BoatListingSearchRequest {
	query?: string;
	model?: string;
	minPrice?: number;
	maxPrice?: number;
	minLength?: number;
	maxLength?: number;
	minYear?: number;
	maxYear?: number;
	// Structured location filters (the freeform `location` alias was removed in favor of city/state/country)
	city?: string;
	state?: string;
	country?: string;
	sortBy?: string;
	sortDirection?: 'asc' | 'desc';
	page?: number;
	pageSize?: number;
	// Multi-select filters (singular variants were removed; always emit the plural array)
	makes?: string[];
	features?: BoatFeatureFilter[];
	rigTypes?: string[];
	hullMaterials?: string[];
	maxDistance?: number;
	latitude?: number;
	longitude?: number;
	// Bounding box for map viewport filtering
	northLat?: number;
	southLat?: number;
	eastLon?: number;
	westLon?: number;
	bluewaterOnly?: boolean;
	minBluewaterRating?: number;
	// Engine filters
	minEngineHours?: number;
	maxEngineHours?: number;
	minEngineHP?: number;
	maxEngineHP?: number;
	// Accommodation filters
	minBerths?: number;
	minCabins?: number;
	minHeads?: number;
	// Seller filters
	sellerTypes?: string[];
	// Keel and Fuel Type filters
	keelTypes?: string[];
	fuelTypes?: string[];
	// Advanced specification filters
	minDisplacement?: number;
	maxDisplacement?: number;
	minDraft?: number;
	maxDraft?: number;
	minBeam?: number;
	maxBeam?: number;
	// Capacity filters
	minFuelCapacity?: number;
	maxFuelCapacity?: number;
	minWaterCapacity?: number;
	maxWaterCapacity?: number;
	// Designer/Builder filters
	designers?: string[];
	builders?: string[];
	// Category filter
	categories?: string[];
	// Condition filters
	conditions?: string[];
	// Deal/Value filters
	dealsOnly?: boolean;
	minDealScore?: number;
	// Comfort filters
	minComfortRating?: number;
	maxComfortRating?: number;
	// Additional filters
	hasImages?: boolean;
	recentlyReduced?: boolean;
	daysOnMarket?: number;
	sources?: string[];
}

// Search criteria for boat models/specifications - used for saved searches targeting boat specs
export interface BoatModelSearchCriteria {
	query?: string;
	makes?: string[];
	model?: string;
	designers?: string[];
	builders?: string[];
	hullTypes?: string[];
	rigTypes?: string[];
	keelTypes?: string[];
	categories?: string[];
	minLength?: number;
	maxLength?: number;
	minYear?: number;
	maxYear?: number;
	minDisplacement?: number;
	maxDisplacement?: number;
	minDraft?: number;
	maxDraft?: number;
	minBeam?: number;
	maxBeam?: number;
	minComfortRatio?: number;
	maxCapsizeRatio?: number;
	blueWaterCapable?: boolean;
	minBerths?: number;
	minCabins?: number;
	sortBy?: string;
	sortDirection?: 'asc' | 'desc';
}

// Search request for boat specifications - matches backend BoatSpecsSearchRequest
export interface BoatSearchRequest {
	query?: string;
	searchTerm?: string;

	// Single-value string filters
	hullType?: string;
	rigType?: string;
	designer?: string;
	builder?: string;
	model?: string;
	category?: string;

	// Array variants for multi-select
	makes?: string[];
	hullTypes?: string[];
	hullMaterials?: string[];
	rigTypes?: string[];
	keelTypes?: string[];
	designers?: string[];
	builders?: string[];
	categories?: string[];
	buildQualities?: string[];
	ceCategories?: string[];
	fuelTypes?: string[];

	// Length/Year/Displacement ranges
	minLength?: number;
	maxLength?: number;
	minDisplacement?: number;
	maxDisplacement?: number;
	minYear?: number;
	maxYear?: number;

	// Dimension ranges
	minBeam?: number;
	maxBeam?: number;
	minDraft?: number;
	maxDraft?: number;
	minBallast?: number;
	maxBallast?: number;

	// Performance ranges
	minComfortRatio?: number;
	maxComfortRatio?: number;
	maxCapsizeRatio?: number;
	minCapsizeScreening?: number;
	maxCapsizeScreening?: number;
	minPHRFRating?: number;
	maxPHRFRating?: number;
	minHullSpeed?: number;
	maxHullSpeed?: number;
	minSailAreaTotal?: number;
	maxSailAreaTotal?: number;
	minSADisplacementRatio?: number;
	maxSADisplacementRatio?: number;
	minDisplacementLengthRatio?: number;
	maxDisplacementLengthRatio?: number;
	minBallastRatio?: number;
	maxBallastRatio?: number;

	// Accommodations
	minBerths?: number;
	minCabins?: number;
	minHeads?: number;

	// Engine
	minEngineHP?: number;
	maxEngineHP?: number;

	// Capacities
	minFuelCapacity?: number;
	maxFuelCapacity?: number;
	minWaterCapacity?: number;
	maxWaterCapacity?: number;

	// Construction/Market
	minUnitsBuilt?: number;
	maxUnitsBuilt?: number;

	// Blue water
	blueWaterCapable?: boolean;
	minBluewaterRating?: number;

	// Deal/Value filters — server-side counterpart to the /app/deals score
	// floor. Mirrors `BoatListingSearchRequest.MinDealScore` on the backend
	// so the Deal Finder can push the score threshold to the DB and avoid
	// fetching analyses for listings that will be filtered out anyway.
	minDealScore?: number;

	// Sorting and pagination
	sortBy?: string;
	sortDirection?: 'asc' | 'desc';
	page?: number;
	pageSize?: number;

	// NLP-extracted filters support (legacy)
	minPrice?: number;
	maxPrice?: number;
	conditions?: string[];
	location?: string;
	radius?: number;
	boatTypes?: string[];
	locations?: { type: string; value: string; radius?: number; priority: string; }[];
	features?: BoatFeatureFilter[];
	intendedUse?: string;
	experienceLevel?: string;
	berths?: { minimum?: number; maximum?: number; flexibility: string; };
	condition?: string[];
	budgetFlexibility?: { flexibility: string; stretchBudget?: number; financingConsiderations: string[]; hiddenCostTolerance: string; };
}

// Sailboat Listing Filters - for actual boat listings for sale
export interface BoatListingFilters {
	search?: string;
	make?: string[];
	model?: string;
	priceRange?: [number, number];
	yearRange?: [number, number];
	lengthRange?: [number, number];
	condition?: string[];
	location?: string;
	category?: string[];
	comfort?: [number, number];
	blueWater?: boolean;
	dealsOnly?: boolean;
	recentlyReduced?: boolean;
	sortBy?: string;
	// Construction filters
	hullMaterial?: string[];
	rigType?: string[];
	keelType?: string[];
	fuelType?: string[];
	// Accommodation filters
	minBerths?: number;
	minCabins?: number;
	minHeads?: number;
	// Engine filters
	engineHoursRange?: [number, number];
	engineHPRange?: [number, number];
	// Seller filters
	sellerType?: string[];
	// Listing freshness filters
	daysOnMarket?: number;
	hasImages?: boolean;
	source?: string[];
	// Advanced specification filters
	displacementRange?: [number, number];
	draftRange?: [number, number];
	beamRange?: [number, number];
	// Capacity filters
	fuelCapacityRange?: [number, number];
	waterCapacityRange?: [number, number];
	// Designer/Builder filters
	designer?: string[];
	builder?: string[];
	hasRecentPriceReduction?: boolean;
}

// Boat Specifications Filters - for boat model specifications
export interface BoatFilters {
	search?: string;
	make?: string[];
	model?: string;
	lengthRange?: [number, number];
	yearRange?: [number, number];
	hullType?: string[];
	hullMaterial?: string[];
	rigType?: string[];
	keelType?: string[];
	designer?: string[];
	builder?: string[];
	category?: string[];
	comfort?: [number, number];
	blueWater?: boolean;
	sortBy?: string;
	// Accommodation filters
	minBerths?: number;
	minCabins?: number;
	minHeads?: number;
	// Dimension filters
	displacementRange?: [number, number];
	draftRange?: [number, number];
	beamRange?: [number, number];
	// Performance filters (unique to models)
	phrfRange?: [number, number];
	hullSpeedRange?: [number, number];
	capsizeScreeningRange?: [number, number];
	sailAreaRange?: [number, number];
	saDisplacementRatioRange?: [number, number];
	// Capacity filters
	fuelCapacityRange?: [number, number];
	waterCapacityRange?: [number, number];
	// Production filters
	unitsBuiltRange?: [number, number];
	buildQuality?: string[];
	ceCategory?: string[];
}

// Note: BoatFilters is defined above for boat specifications, separate from BoatListingFilters

export interface FilterOptions {
	makes: string[];
	categories: string[];
	conditions: string[];
	locations: string[];
	designers: string[];
	builders: string[];
	keelTypes: string[];
	rigTypes: string[];
	fuelTypes: string[];
}

export interface BoatListingSearchParams {
	query?: string;
	filters?: Partial<BoatListingFilters>;
	sortBy?: BoatListingSortOption;
	sortDirection?: 'asc' | 'desc';
	page?: number;
	pageSize?: number;
	viewMode?: ViewMode;
}

export interface BoatListingSearchResult {
	boats: BoatListing[];
	totalCount: number;
	totalPages: number;
	currentPage: number;
	pageSize?: number;
	filters?: BoatListingSearchRequest;
	searchTime?: number;
	suggestions?: string[];
}

export interface BoatSearchParams {
	query?: string;
	filters?: Partial<BoatSearchRequest>;
	sortBy?: BoatSortOption;
	sortDirection?: 'asc' | 'desc';
	page?: number;
	pageSize?: number;
	viewMode?: ViewMode;
}

export interface BoatSearchResult {
	boats: Boat[];
	totalCount: number;
	totalPages: number;
	currentPage: number;
	filters?: BoatSearchRequest;
	searchTime?: number;
	suggestions?: string[];
}

// Note: BoatSearchParams and BoatSearchResult are defined above for boat specifications, separate from BoatListingSearchParams and BoatListingSearchResult

export type ViewMode = 'grid' | 'list' | 'map' | 'comparison';

export type BoatListingSortOption =
	| 'newest'
	| 'price-low'
	| 'price-high'
	| 'length'
	| 'year'
	| 'comfort'
	| 'bluewater'
	| 'value'
	| 'popularity';

export type BoatSortOption =
	| 'name'
	| 'length'
	| 'year'
	| 'comfort'
	| 'bluewater'
	| 'popularity';

export interface BoatListingComparison {
	boats: BoatListing[];
	comparisonData: ComparisonMetrics;
}

export interface BoatComparison {
	boats: Boat[];
	comparisonData: SpecsComparisonMetrics;
}

// Note: BoatComparison is defined above for boat specifications, separate from BoatListingComparison

export interface ComparisonMetrics {
	priceComparison: {
		lowest: BoatListing;
		highest: BoatListing;
		average: number;
	};
	lengthComparison: {
		shortest: BoatListing;
		longest: BoatListing;
		average: number;
	};
	ratingComparison: {
		bestComfort: BoatListing;
		bestBlueWater: BoatListing;
		bestValue: BoatListing;
	};
	featuresComparison: {
		[feature: string]: {
			boats: string[];
			percentage: number;
		};
	};
}

export interface SpecsComparisonMetrics {
	lengthComparison: {
		shortest: Boat;
		longest: Boat;
		average: number;
	};
	ratingComparison: {
		bestComfort: Boat;
		bestBlueWater: Boat;
	};
	featuresComparison: {
		[feature: string]: {
			boats: string[];
			percentage: number;
		};
	};
	specificationComparison: {
		displacement: { min: Boat; max: Boat; average: number; };
		sailArea: { min: Boat; max: Boat; average: number; };
		ballast: { min: Boat; max: Boat; average: number; };
	};
}

export interface BoatListingDiscoverySession {
	id: string;
	status: 'active' | 'completed' | 'error';
	progress: number;
	startTime: string;
	endTime?: string;
	sources: string[];
	discoveredCount: number;
	processedCount: number;
	errors: string[];
	newBoats: BoatListing[];
}

export interface BoatDiscoverySession {
	id: string;
	status: 'active' | 'completed' | 'error';
	progress: number;
	startTime: string;
	endTime?: string;
	sources: string[];
	discoveredCount: number;
	processedCount: number;
	errors: string[];
	newBoats: Boat[];
}

export interface BoatDetailsTab {
	id: string;
	label: string;
	icon: string;
	component: string;
	badge?: string | number;
}

// Chart and visualization types
export interface ChartDataPoint {
	label: string;
	value: number;
	color?: string;
	metadata?: Record<string, unknown>;
}

export interface PriceChartData {
	dates: string[];
	prices: number[];
	marketAverage?: number[];
	events?: {
		date: string;
		event: string;
		impact: 'positive' | 'negative' | 'neutral';
	}[];
}

export interface MarketDistributionData {
	priceRanges: ChartDataPoint[];
	makeDistribution: ChartDataPoint[];
	lengthDistribution: ChartDataPoint[];
	yearDistribution: ChartDataPoint[];
}

// Export helper functions
export const formatPrice = (price: unknown, currency = 'USD'): string => {
	// Handle undefined, null, or missing values
	if (price === undefined || price === null) {
		return 'N/A';
	}

	const numericPrice = typeof price === 'number' ? price : parseFloat(String(price));

	// Guard against NaN, Infinity, and invalid numbers
	if (!Number.isFinite(numericPrice)) {
		return 'N/A';
	}

	return new Intl.NumberFormat('en-US', {
		style: 'currency',
		currency,
		maximumFractionDigits: 0
	}).format(numericPrice);
};

export const formatLength = (length: number): string => {
	return `${length}'`;
};

export const formatWeight = (weight: number): string => {
	return `${weight.toLocaleString()} lbs`;
};

export const getBoatAge = (year: number): number => {
	return new Date().getFullYear() - year;
};

export const getPricePerFoot = (price: unknown, length: unknown): number => {
	// Convert and validate inputs
	const numPrice = typeof price === 'number' ? price : parseFloat(String(price));
	const numLength = typeof length === 'number' ? length : parseFloat(String(length));

	// Guard against invalid inputs and division by zero
	if (!Number.isFinite(numPrice) || !Number.isFinite(numLength) || numLength <= 0) {
		return 0;
	}

	return Math.round(numPrice / numLength);
};

export const getRatingColor = (rating: number): string => {
	if (rating >= 8) return 'text-green-600';
	if (rating >= 6) return 'text-yellow-600';
	if (rating >= 4) return 'text-orange-600';
	return 'text-red-600';
};

export const getRatingLabel = (rating: number): string => {
	if (rating >= 9) return 'Exceptional';
	if (rating >= 8) return 'Excellent';
	if (rating >= 7) return 'Very Good';
	if (rating >= 6) return 'Good';
	if (rating >= 5) return 'Fair';
	if (rating >= 4) return 'Below Average';
	if (rating >= 3) return 'Poor';
	return 'Very Poor';
};

// Additional Market Analytics interfaces
export interface TopMake {
	name: string;
	count: number;
	avgPrice: number;
	change: number;
}

export interface PriceRangeData {
	range: string;
	count: number;
	percentage: number;
}

export interface RegionData {
	region: string;
	count: number;
	avgPrice: number;
}

export interface MarketInsight {
	title: string;
	description: string;
	impact: 'positive' | 'negative' | 'neutral';
}

/**
 * Boat listing comparison result. Matches C# DTOs/Boats/BoatListingComparisonResult.cs
 * (camelCase per JsonNamingPolicy).
 */
export interface BoatListingComparisonResult {
	listings: BoatListing[];
	metrics: Record<string, ComparisonMetric>;
}

export interface ComparisonMetric {
	name: string;
	unit: string;
	values: Record<number, unknown>;
	bestListingId?: number;
	worstListingId?: number;
	bestBoatId?: number;
	worstBoatId?: number;
	averageValue?: unknown;
}

/**
 * Async listing analysis ticket returned with HTTP 202 from condition,
 * market-prediction, negotiation, and authenticity endpoints when the
 * analysis hasn't been computed yet. Matches C# DTOs/Boats/Analysis/ListingAnalysisTicket.cs.
 */
export interface ListingAnalysisTicket {
	listingId: number;
	batchId: string;
	status: string;
	enqueuedAt: string;
}
