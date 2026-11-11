/**
 * URL Filter Sync Utilities
 *
 * Bidirectional serialization/deserialization of filter state to/from URL parameters.
 * Used by filterStore for persistent URL-based filter state.
 */

import type { FilterMode, FilterState } from '../stores/filterStore.svelte';

/**
 * Filter chip for UI display
 */
export interface FilterChip {
	id: string;
	label: string;
	category: string;
}

/**
 * URL parameter key mappings for shorter URLs
 */
const URL_PARAM_KEYS = {
	// Common
	search: 'q',
	make: 'make',
	model: 'model',
	minLength: 'minLen',
	maxLength: 'maxLen',
	minYear: 'minYr',
	maxYear: 'maxYr',
	hullMaterial: 'hull',
	rigType: 'rig',
	keelType: 'keel',
	category: 'cat',
	designer: 'design',
	builder: 'build',

	// Listings
	minPrice: 'minP',
	maxPrice: 'maxP',
	condition: 'cond',
	sellerType: 'seller',
	minEngineHours: 'minEH',
	maxEngineHours: 'maxEH',
	minEngineHP: 'minHP',
	maxEngineHP: 'maxHP',
	dealsOnly: 'deals',
	minDealScore: 'minDS',
	recentlyReduced: 'reduced',
	hasImages: 'img',
	daysOnMarket: 'dom',
	sources: 'src',
	fuelType: 'fuel',

	// Geographic
	latitude: 'lat',
	longitude: 'lon',
	maxDistance: 'dist',
	northLat: 'nLat',
	southLat: 'sLat',
	eastLon: 'eLon',
	westLon: 'wLon',

	// BlueWater & Ratings
	blueWater: 'bw',
	minBlueWaterRating: 'minBW',
	minComfortRating: 'minCR',
	maxComfortRating: 'maxCR',

	// Accommodations
	minBerths: 'berths',
	minCabins: 'cabins',
	minHeads: 'heads',

	// Dimensions
	minDisplacement: 'minDisp',
	maxDisplacement: 'maxDisp',
	minDraft: 'minDr',
	maxDraft: 'maxDr',
	minBeam: 'minBm',
	maxBeam: 'maxBm',
	minFuelCapacity: 'minFC',
	maxFuelCapacity: 'maxFC',
	minWaterCapacity: 'minWC',
	maxWaterCapacity: 'maxWC',

	// Specs-only
	hullType: 'hType',
	minPHRF: 'minPH',
	maxPHRF: 'maxPH',
	minHullSpeed: 'minHS',
	maxHullSpeed: 'maxHS',
	minCapsizeScreening: 'minCS',
	maxCapsizeScreening: 'maxCS',
	minSailArea: 'minSA',
	maxSailArea: 'maxSA',
	minSADisplacementRatio: 'minSAD',
	maxSADisplacementRatio: 'maxSAD',
	minUnitsBuilt: 'minUB',
	maxUnitsBuilt: 'maxUB',
	buildQuality: 'bq',
	ceCategory: 'ce',

	// Pagination & Sorting
	page: 'page',
	pageSize: 'size',
	sortBy: 'sort',
	sortDirection: 'dir',
	mode: 'mode',
	view: 'view',
} as const;

// Reverse mapping for parsing
const REVERSE_PARAM_KEYS: Record<string, string> = Object.fromEntries(
	Object.entries(URL_PARAM_KEYS).map(([k, v]) => [v, k])
);

/**
 * Default range values (must match filterStore defaults)
 */
const DEFAULTS = {
	priceRange: [0, 5000000] as [number, number],
	yearRange: [1960, new Date().getFullYear()] as [number, number],
	lengthRange: [20, 80] as [number, number],
	engineHoursRange: [0, 10000] as [number, number],
	engineHPRange: [0, 500] as [number, number],
	displacementRange: [0, 100000] as [number, number],
	draftRange: [0, 15] as [number, number],
	beamRange: [0, 30] as [number, number],
	fuelCapacityRange: [0, 500] as [number, number],
	waterCapacityRange: [0, 500] as [number, number],
	phrfRange: [0, 300] as [number, number],
	hullSpeedRange: [0, 15] as [number, number],
	capsizeScreeningRange: [0, 3] as [number, number],
	sailAreaRange: [0, 2000] as [number, number],
	saDisplacementRatioRange: [0, 30] as [number, number],
	unitsBuiltRange: [0, 10000] as [number, number],
};

/**
 * Check if a range has been modified from its default
 */
function isRangeModified(range: [number, number] | undefined, defaultRange: [number, number]): boolean {
	if (!range) return false;
	return range[0] !== defaultRange[0] || range[1] !== defaultRange[1];
}

/**
 * Convert filter state to URL parameters
 */
export function filtersToUrlParams(state: Partial<FilterState>): URLSearchParams {
	const params = new URLSearchParams();

	// Mode (only if not listings, which is default)
	if (state.mode && state.mode !== 'listings') {
		params.set(URL_PARAM_KEYS.mode, state.mode);
	}

	// Search
	if (state.search) {
		params.set(URL_PARAM_KEYS.search, state.search);
	}

	// Arrays - comma-separated
	if (state.make && state.make.length > 0) {
		params.set(URL_PARAM_KEYS.make, state.make.join(','));
	}
	if (state.model) {
		params.set(URL_PARAM_KEYS.model, state.model);
	}
	if (state.hullMaterial && state.hullMaterial.length > 0) {
		params.set(URL_PARAM_KEYS.hullMaterial, state.hullMaterial.join(','));
	}
	if (state.rigType && state.rigType.length > 0) {
		params.set(URL_PARAM_KEYS.rigType, state.rigType.join(','));
	}
	if (state.keelType && state.keelType.length > 0) {
		params.set(URL_PARAM_KEYS.keelType, state.keelType.join(','));
	}
	if (state.category && state.category.length > 0) {
		params.set(URL_PARAM_KEYS.category, state.category.join(','));
	}
	if (state.designer && state.designer.length > 0) {
		params.set(URL_PARAM_KEYS.designer, state.designer.join(','));
	}
	if (state.builder && state.builder.length > 0) {
		params.set(URL_PARAM_KEYS.builder, state.builder.join(','));
	}
	if (state.condition && state.condition.length > 0) {
		params.set(URL_PARAM_KEYS.condition, state.condition.join(','));
	}
	if (state.sellerType && state.sellerType.length > 0) {
		params.set(URL_PARAM_KEYS.sellerType, state.sellerType.join(','));
	}
	if (state.sources && state.sources.length > 0) {
		params.set(URL_PARAM_KEYS.sources, state.sources.join(','));
	}
	if (state.fuelType && state.fuelType.length > 0) {
		params.set(URL_PARAM_KEYS.fuelType, state.fuelType.join(','));
	}
	if (state.hullType && state.hullType.length > 0) {
		params.set(URL_PARAM_KEYS.hullType, state.hullType.join(','));
	}
	if (state.buildQuality && state.buildQuality.length > 0) {
		params.set(URL_PARAM_KEYS.buildQuality, state.buildQuality.join(','));
	}
	if (state.ceCategory && state.ceCategory.length > 0) {
		params.set(URL_PARAM_KEYS.ceCategory, state.ceCategory.join(','));
	}

	// Ranges - only include if modified from default
	// Price
	if (state.priceRange && isRangeModified(state.priceRange, DEFAULTS.priceRange)) {
		if (state.priceRange[0] > 0) params.set(URL_PARAM_KEYS.minPrice, state.priceRange[0].toString());
		if (state.priceRange[1] < DEFAULTS.priceRange[1]) params.set(URL_PARAM_KEYS.maxPrice, state.priceRange[1].toString());
	}

	// Year
	if (state.yearRange && isRangeModified(state.yearRange, DEFAULTS.yearRange)) {
		if (state.yearRange[0] > DEFAULTS.yearRange[0]) params.set(URL_PARAM_KEYS.minYear, state.yearRange[0].toString());
		if (state.yearRange[1] < DEFAULTS.yearRange[1]) params.set(URL_PARAM_KEYS.maxYear, state.yearRange[1].toString());
	}

	// Length
	if (state.lengthRange && isRangeModified(state.lengthRange, DEFAULTS.lengthRange)) {
		if (state.lengthRange[0] > DEFAULTS.lengthRange[0]) params.set(URL_PARAM_KEYS.minLength, state.lengthRange[0].toString());
		if (state.lengthRange[1] < DEFAULTS.lengthRange[1]) params.set(URL_PARAM_KEYS.maxLength, state.lengthRange[1].toString());
	}

	// Engine Hours
	if (state.engineHoursRange && isRangeModified(state.engineHoursRange, DEFAULTS.engineHoursRange)) {
		if (state.engineHoursRange[0] > 0) params.set(URL_PARAM_KEYS.minEngineHours, state.engineHoursRange[0].toString());
		if (state.engineHoursRange[1] < DEFAULTS.engineHoursRange[1]) params.set(URL_PARAM_KEYS.maxEngineHours, state.engineHoursRange[1].toString());
	}

	// Engine HP
	if (state.engineHPRange && isRangeModified(state.engineHPRange, DEFAULTS.engineHPRange)) {
		if (state.engineHPRange[0] > 0) params.set(URL_PARAM_KEYS.minEngineHP, state.engineHPRange[0].toString());
		if (state.engineHPRange[1] < DEFAULTS.engineHPRange[1]) params.set(URL_PARAM_KEYS.maxEngineHP, state.engineHPRange[1].toString());
	}

	// Displacement
	if (state.displacementRange && isRangeModified(state.displacementRange, DEFAULTS.displacementRange)) {
		if (state.displacementRange[0] > 0) params.set(URL_PARAM_KEYS.minDisplacement, state.displacementRange[0].toString());
		if (state.displacementRange[1] < DEFAULTS.displacementRange[1]) params.set(URL_PARAM_KEYS.maxDisplacement, state.displacementRange[1].toString());
	}

	// Draft
	if (state.draftRange && isRangeModified(state.draftRange, DEFAULTS.draftRange)) {
		if (state.draftRange[0] > 0) params.set(URL_PARAM_KEYS.minDraft, state.draftRange[0].toString());
		if (state.draftRange[1] < DEFAULTS.draftRange[1]) params.set(URL_PARAM_KEYS.maxDraft, state.draftRange[1].toString());
	}

	// Beam
	if (state.beamRange && isRangeModified(state.beamRange, DEFAULTS.beamRange)) {
		if (state.beamRange[0] > 0) params.set(URL_PARAM_KEYS.minBeam, state.beamRange[0].toString());
		if (state.beamRange[1] < DEFAULTS.beamRange[1]) params.set(URL_PARAM_KEYS.maxBeam, state.beamRange[1].toString());
	}

	// Fuel Capacity
	if (state.fuelCapacityRange && isRangeModified(state.fuelCapacityRange, DEFAULTS.fuelCapacityRange)) {
		if (state.fuelCapacityRange[0] > 0) params.set(URL_PARAM_KEYS.minFuelCapacity, state.fuelCapacityRange[0].toString());
		if (state.fuelCapacityRange[1] < DEFAULTS.fuelCapacityRange[1]) params.set(URL_PARAM_KEYS.maxFuelCapacity, state.fuelCapacityRange[1].toString());
	}

	// Water Capacity
	if (state.waterCapacityRange && isRangeModified(state.waterCapacityRange, DEFAULTS.waterCapacityRange)) {
		if (state.waterCapacityRange[0] > 0) params.set(URL_PARAM_KEYS.minWaterCapacity, state.waterCapacityRange[0].toString());
		if (state.waterCapacityRange[1] < DEFAULTS.waterCapacityRange[1]) params.set(URL_PARAM_KEYS.maxWaterCapacity, state.waterCapacityRange[1].toString());
	}

	// Specs-only ranges
	if (state.phrfRange && isRangeModified(state.phrfRange, DEFAULTS.phrfRange)) {
		if (state.phrfRange[0] > 0) params.set(URL_PARAM_KEYS.minPHRF, state.phrfRange[0].toString());
		if (state.phrfRange[1] < DEFAULTS.phrfRange[1]) params.set(URL_PARAM_KEYS.maxPHRF, state.phrfRange[1].toString());
	}

	if (state.hullSpeedRange && isRangeModified(state.hullSpeedRange, DEFAULTS.hullSpeedRange)) {
		if (state.hullSpeedRange[0] > 0) params.set(URL_PARAM_KEYS.minHullSpeed, state.hullSpeedRange[0].toString());
		if (state.hullSpeedRange[1] < DEFAULTS.hullSpeedRange[1]) params.set(URL_PARAM_KEYS.maxHullSpeed, state.hullSpeedRange[1].toString());
	}

	if (state.capsizeScreeningRange && isRangeModified(state.capsizeScreeningRange, DEFAULTS.capsizeScreeningRange)) {
		if (state.capsizeScreeningRange[0] > 0) params.set(URL_PARAM_KEYS.minCapsizeScreening, state.capsizeScreeningRange[0].toString());
		if (state.capsizeScreeningRange[1] < DEFAULTS.capsizeScreeningRange[1]) params.set(URL_PARAM_KEYS.maxCapsizeScreening, state.capsizeScreeningRange[1].toString());
	}

	if (state.sailAreaRange && isRangeModified(state.sailAreaRange, DEFAULTS.sailAreaRange)) {
		if (state.sailAreaRange[0] > 0) params.set(URL_PARAM_KEYS.minSailArea, state.sailAreaRange[0].toString());
		if (state.sailAreaRange[1] < DEFAULTS.sailAreaRange[1]) params.set(URL_PARAM_KEYS.maxSailArea, state.sailAreaRange[1].toString());
	}

	if (state.saDisplacementRatioRange && isRangeModified(state.saDisplacementRatioRange, DEFAULTS.saDisplacementRatioRange)) {
		if (state.saDisplacementRatioRange[0] > 0) params.set(URL_PARAM_KEYS.minSADisplacementRatio, state.saDisplacementRatioRange[0].toString());
		if (state.saDisplacementRatioRange[1] < DEFAULTS.saDisplacementRatioRange[1]) params.set(URL_PARAM_KEYS.maxSADisplacementRatio, state.saDisplacementRatioRange[1].toString());
	}

	if (state.unitsBuiltRange && isRangeModified(state.unitsBuiltRange, DEFAULTS.unitsBuiltRange)) {
		if (state.unitsBuiltRange[0] > 0) params.set(URL_PARAM_KEYS.minUnitsBuilt, state.unitsBuiltRange[0].toString());
		if (state.unitsBuiltRange[1] < DEFAULTS.unitsBuiltRange[1]) params.set(URL_PARAM_KEYS.maxUnitsBuilt, state.unitsBuiltRange[1].toString());
	}

	// Booleans
	if (state.blueWater) {
		params.set(URL_PARAM_KEYS.blueWater, '1');
	}
	if (state.dealsOnly) {
		params.set(URL_PARAM_KEYS.dealsOnly, '1');
	}
	if (state.recentlyReduced) {
		params.set(URL_PARAM_KEYS.recentlyReduced, '1');
	}
	if (state.hasImages !== null && state.hasImages !== undefined) {
		params.set(URL_PARAM_KEYS.hasImages, state.hasImages ? '1' : '0');
	}

	// Numbers (nullable)
	if (state.minBlueWaterRating !== null && state.minBlueWaterRating !== undefined) {
		params.set(URL_PARAM_KEYS.minBlueWaterRating, state.minBlueWaterRating.toString());
	}
	if (state.minComfortRating !== null && state.minComfortRating !== undefined) {
		params.set(URL_PARAM_KEYS.minComfortRating, state.minComfortRating.toString());
	}
	if (state.maxComfortRating !== null && state.maxComfortRating !== undefined) {
		params.set(URL_PARAM_KEYS.maxComfortRating, state.maxComfortRating.toString());
	}
	if (state.minDealScore !== null && state.minDealScore !== undefined) {
		params.set(URL_PARAM_KEYS.minDealScore, state.minDealScore.toString());
	}
	if (state.daysOnMarket !== null && state.daysOnMarket !== undefined) {
		params.set(URL_PARAM_KEYS.daysOnMarket, state.daysOnMarket.toString());
	}
	if (state.minBerths !== null && state.minBerths !== undefined) {
		params.set(URL_PARAM_KEYS.minBerths, state.minBerths.toString());
	}
	if (state.minCabins !== null && state.minCabins !== undefined) {
		params.set(URL_PARAM_KEYS.minCabins, state.minCabins.toString());
	}
	if (state.minHeads !== null && state.minHeads !== undefined) {
		params.set(URL_PARAM_KEYS.minHeads, state.minHeads.toString());
	}

	// Geographic
	if (state.latitude !== null && state.latitude !== undefined) {
		params.set(URL_PARAM_KEYS.latitude, state.latitude.toFixed(6));
	}
	if (state.longitude !== null && state.longitude !== undefined) {
		params.set(URL_PARAM_KEYS.longitude, state.longitude.toFixed(6));
	}
	if (state.maxDistance !== null && state.maxDistance !== undefined) {
		params.set(URL_PARAM_KEYS.maxDistance, state.maxDistance.toString());
	}

	// Bounding box
	if (state.northLat !== null && state.northLat !== undefined) {
		params.set(URL_PARAM_KEYS.northLat, state.northLat.toFixed(6));
	}
	if (state.southLat !== null && state.southLat !== undefined) {
		params.set(URL_PARAM_KEYS.southLat, state.southLat.toFixed(6));
	}
	if (state.eastLon !== null && state.eastLon !== undefined) {
		params.set(URL_PARAM_KEYS.eastLon, state.eastLon.toFixed(6));
	}
	if (state.westLon !== null && state.westLon !== undefined) {
		params.set(URL_PARAM_KEYS.westLon, state.westLon.toFixed(6));
	}

	// Pagination & Sorting (only if non-default)
	if (state.page && state.page > 1) {
		params.set(URL_PARAM_KEYS.page, state.page.toString());
	}
	if (state.pageSize && state.pageSize !== 20) {
		params.set(URL_PARAM_KEYS.pageSize, state.pageSize.toString());
	}
	if (state.sortBy && state.sortBy !== 'updated' && state.sortBy !== 'name') {
		params.set(URL_PARAM_KEYS.sortBy, state.sortBy);
	}
	if (state.sortDirection && state.sortDirection !== 'desc') {
		params.set(URL_PARAM_KEYS.sortDirection, state.sortDirection);
	}

	return params;
}

/**
 * Parse URL parameters into partial filter state
 */
export function urlParamsToFilters(params: URLSearchParams, defaultMode: FilterMode = 'listings'): Partial<FilterState> {
	const state: Partial<FilterState> = {};

	// Helper to get param by short key or full key
	const getParam = (shortKey: string): string | null => {
		return params.get(shortKey) ?? params.get(REVERSE_PARAM_KEYS[shortKey] ?? shortKey);
	};

	// Helper to parse comma-separated arrays
	const parseArray = (value: string | null): string[] => {
		if (!value) return [];
		return value.split(',').map(v => v.trim()).filter(v => v.length > 0);
	};

	// Helper to parse number
	const parseNumber = (value: string | null): number | null => {
		if (!value) return null;
		const num = parseFloat(value);
		return isNaN(num) ? null : num;
	};

	// Helper to parse integer
	const parseInt = (value: string | null): number | null => {
		if (!value) return null;
		const num = Number.parseInt(value, 10);
		return isNaN(num) ? null : num;
	};

	// Helper to parse boolean
	const parseBool = (value: string | null): boolean | null => {
		if (value === null) return null;
		return value === '1' || value === 'true';
	};

	// Mode
	const modeVal = getParam(URL_PARAM_KEYS.mode);
	state.mode = (modeVal === 'specifications' || modeVal === 'listings') ? modeVal : defaultMode;

	// Search
	const search = getParam(URL_PARAM_KEYS.search);
	if (search) state.search = search;

	// Arrays
	const make = parseArray(getParam(URL_PARAM_KEYS.make));
	if (make.length > 0) state.make = make;

	const model = getParam(URL_PARAM_KEYS.model);
	if (model) state.model = model;

	const hullMaterial = parseArray(getParam(URL_PARAM_KEYS.hullMaterial));
	if (hullMaterial.length > 0) state.hullMaterial = hullMaterial;

	const rigType = parseArray(getParam(URL_PARAM_KEYS.rigType));
	if (rigType.length > 0) state.rigType = rigType;

	const keelType = parseArray(getParam(URL_PARAM_KEYS.keelType));
	if (keelType.length > 0) state.keelType = keelType;

	const category = parseArray(getParam(URL_PARAM_KEYS.category));
	if (category.length > 0) state.category = category;

	const designer = parseArray(getParam(URL_PARAM_KEYS.designer));
	if (designer.length > 0) state.designer = designer;

	const builder = parseArray(getParam(URL_PARAM_KEYS.builder));
	if (builder.length > 0) state.builder = builder;

	const condition = parseArray(getParam(URL_PARAM_KEYS.condition));
	if (condition.length > 0) state.condition = condition;

	const sellerType = parseArray(getParam(URL_PARAM_KEYS.sellerType));
	if (sellerType.length > 0) state.sellerType = sellerType;

	const sources = parseArray(getParam(URL_PARAM_KEYS.sources));
	if (sources.length > 0) state.sources = sources;

	const fuelType = parseArray(getParam(URL_PARAM_KEYS.fuelType));
	if (fuelType.length > 0) state.fuelType = fuelType;

	const hullType = parseArray(getParam(URL_PARAM_KEYS.hullType));
	if (hullType.length > 0) state.hullType = hullType;

	const buildQuality = parseArray(getParam(URL_PARAM_KEYS.buildQuality));
	if (buildQuality.length > 0) state.buildQuality = buildQuality;

	const ceCategory = parseArray(getParam(URL_PARAM_KEYS.ceCategory));
	if (ceCategory.length > 0) state.ceCategory = ceCategory;

	// Ranges
	const minPrice = parseInt(getParam(URL_PARAM_KEYS.minPrice));
	const maxPrice = parseInt(getParam(URL_PARAM_KEYS.maxPrice));
	if (minPrice !== null || maxPrice !== null) {
		state.priceRange = [minPrice ?? DEFAULTS.priceRange[0], maxPrice ?? DEFAULTS.priceRange[1]];
	}

	const minYear = parseInt(getParam(URL_PARAM_KEYS.minYear));
	const maxYear = parseInt(getParam(URL_PARAM_KEYS.maxYear));
	if (minYear !== null || maxYear !== null) {
		state.yearRange = [minYear ?? DEFAULTS.yearRange[0], maxYear ?? DEFAULTS.yearRange[1]];
	}

	const minLength = parseNumber(getParam(URL_PARAM_KEYS.minLength));
	const maxLength = parseNumber(getParam(URL_PARAM_KEYS.maxLength));
	if (minLength !== null || maxLength !== null) {
		state.lengthRange = [minLength ?? DEFAULTS.lengthRange[0], maxLength ?? DEFAULTS.lengthRange[1]];
	}

	const minEngineHours = parseInt(getParam(URL_PARAM_KEYS.minEngineHours));
	const maxEngineHours = parseInt(getParam(URL_PARAM_KEYS.maxEngineHours));
	if (minEngineHours !== null || maxEngineHours !== null) {
		state.engineHoursRange = [minEngineHours ?? DEFAULTS.engineHoursRange[0], maxEngineHours ?? DEFAULTS.engineHoursRange[1]];
	}

	const minEngineHP = parseInt(getParam(URL_PARAM_KEYS.minEngineHP));
	const maxEngineHP = parseInt(getParam(URL_PARAM_KEYS.maxEngineHP));
	if (minEngineHP !== null || maxEngineHP !== null) {
		state.engineHPRange = [minEngineHP ?? DEFAULTS.engineHPRange[0], maxEngineHP ?? DEFAULTS.engineHPRange[1]];
	}

	const minDisplacement = parseInt(getParam(URL_PARAM_KEYS.minDisplacement));
	const maxDisplacement = parseInt(getParam(URL_PARAM_KEYS.maxDisplacement));
	if (minDisplacement !== null || maxDisplacement !== null) {
		state.displacementRange = [minDisplacement ?? DEFAULTS.displacementRange[0], maxDisplacement ?? DEFAULTS.displacementRange[1]];
	}

	const minDraft = parseNumber(getParam(URL_PARAM_KEYS.minDraft));
	const maxDraft = parseNumber(getParam(URL_PARAM_KEYS.maxDraft));
	if (minDraft !== null || maxDraft !== null) {
		state.draftRange = [minDraft ?? DEFAULTS.draftRange[0], maxDraft ?? DEFAULTS.draftRange[1]];
	}

	const minBeam = parseNumber(getParam(URL_PARAM_KEYS.minBeam));
	const maxBeam = parseNumber(getParam(URL_PARAM_KEYS.maxBeam));
	if (minBeam !== null || maxBeam !== null) {
		state.beamRange = [minBeam ?? DEFAULTS.beamRange[0], maxBeam ?? DEFAULTS.beamRange[1]];
	}

	const minFuelCapacity = parseInt(getParam(URL_PARAM_KEYS.minFuelCapacity));
	const maxFuelCapacity = parseInt(getParam(URL_PARAM_KEYS.maxFuelCapacity));
	if (minFuelCapacity !== null || maxFuelCapacity !== null) {
		state.fuelCapacityRange = [minFuelCapacity ?? DEFAULTS.fuelCapacityRange[0], maxFuelCapacity ?? DEFAULTS.fuelCapacityRange[1]];
	}

	const minWaterCapacity = parseInt(getParam(URL_PARAM_KEYS.minWaterCapacity));
	const maxWaterCapacity = parseInt(getParam(URL_PARAM_KEYS.maxWaterCapacity));
	if (minWaterCapacity !== null || maxWaterCapacity !== null) {
		state.waterCapacityRange = [minWaterCapacity ?? DEFAULTS.waterCapacityRange[0], maxWaterCapacity ?? DEFAULTS.waterCapacityRange[1]];
	}

	// Specs-only ranges
	const minPHRF = parseInt(getParam(URL_PARAM_KEYS.minPHRF));
	const maxPHRF = parseInt(getParam(URL_PARAM_KEYS.maxPHRF));
	if (minPHRF !== null || maxPHRF !== null) {
		state.phrfRange = [minPHRF ?? DEFAULTS.phrfRange[0], maxPHRF ?? DEFAULTS.phrfRange[1]];
	}

	const minHullSpeed = parseNumber(getParam(URL_PARAM_KEYS.minHullSpeed));
	const maxHullSpeed = parseNumber(getParam(URL_PARAM_KEYS.maxHullSpeed));
	if (minHullSpeed !== null || maxHullSpeed !== null) {
		state.hullSpeedRange = [minHullSpeed ?? DEFAULTS.hullSpeedRange[0], maxHullSpeed ?? DEFAULTS.hullSpeedRange[1]];
	}

	const minCapsizeScreening = parseNumber(getParam(URL_PARAM_KEYS.minCapsizeScreening));
	const maxCapsizeScreening = parseNumber(getParam(URL_PARAM_KEYS.maxCapsizeScreening));
	if (minCapsizeScreening !== null || maxCapsizeScreening !== null) {
		state.capsizeScreeningRange = [minCapsizeScreening ?? DEFAULTS.capsizeScreeningRange[0], maxCapsizeScreening ?? DEFAULTS.capsizeScreeningRange[1]];
	}

	const minSailArea = parseInt(getParam(URL_PARAM_KEYS.minSailArea));
	const maxSailArea = parseInt(getParam(URL_PARAM_KEYS.maxSailArea));
	if (minSailArea !== null || maxSailArea !== null) {
		state.sailAreaRange = [minSailArea ?? DEFAULTS.sailAreaRange[0], maxSailArea ?? DEFAULTS.sailAreaRange[1]];
	}

	const minSADisplacementRatio = parseNumber(getParam(URL_PARAM_KEYS.minSADisplacementRatio));
	const maxSADisplacementRatio = parseNumber(getParam(URL_PARAM_KEYS.maxSADisplacementRatio));
	if (minSADisplacementRatio !== null || maxSADisplacementRatio !== null) {
		state.saDisplacementRatioRange = [minSADisplacementRatio ?? DEFAULTS.saDisplacementRatioRange[0], maxSADisplacementRatio ?? DEFAULTS.saDisplacementRatioRange[1]];
	}

	const minUnitsBuilt = parseInt(getParam(URL_PARAM_KEYS.minUnitsBuilt));
	const maxUnitsBuilt = parseInt(getParam(URL_PARAM_KEYS.maxUnitsBuilt));
	if (minUnitsBuilt !== null || maxUnitsBuilt !== null) {
		state.unitsBuiltRange = [minUnitsBuilt ?? DEFAULTS.unitsBuiltRange[0], maxUnitsBuilt ?? DEFAULTS.unitsBuiltRange[1]];
	}

	// Booleans
	const blueWater = parseBool(getParam(URL_PARAM_KEYS.blueWater));
	if (blueWater === true) state.blueWater = true;

	const dealsOnly = parseBool(getParam(URL_PARAM_KEYS.dealsOnly));
	if (dealsOnly === true) state.dealsOnly = true;

	const recentlyReduced = parseBool(getParam(URL_PARAM_KEYS.recentlyReduced));
	if (recentlyReduced === true) state.recentlyReduced = true;

	const hasImages = parseBool(getParam(URL_PARAM_KEYS.hasImages));
	if (hasImages !== null) state.hasImages = hasImages;

	// Numbers (nullable)
	const minBlueWaterRating = parseNumber(getParam(URL_PARAM_KEYS.minBlueWaterRating));
	if (minBlueWaterRating !== null) state.minBlueWaterRating = minBlueWaterRating;

	const minComfortRating = parseNumber(getParam(URL_PARAM_KEYS.minComfortRating));
	if (minComfortRating !== null) state.minComfortRating = minComfortRating;

	const maxComfortRating = parseNumber(getParam(URL_PARAM_KEYS.maxComfortRating));
	if (maxComfortRating !== null) state.maxComfortRating = maxComfortRating;

	const minDealScore = parseNumber(getParam(URL_PARAM_KEYS.minDealScore));
	if (minDealScore !== null) state.minDealScore = minDealScore;

	const daysOnMarket = parseInt(getParam(URL_PARAM_KEYS.daysOnMarket));
	if (daysOnMarket !== null) state.daysOnMarket = daysOnMarket;

	const minBerths = parseInt(getParam(URL_PARAM_KEYS.minBerths));
	if (minBerths !== null) state.minBerths = minBerths;

	const minCabins = parseInt(getParam(URL_PARAM_KEYS.minCabins));
	if (minCabins !== null) state.minCabins = minCabins;

	const minHeads = parseInt(getParam(URL_PARAM_KEYS.minHeads));
	if (minHeads !== null) state.minHeads = minHeads;

	// Geographic
	const latitude = parseNumber(getParam(URL_PARAM_KEYS.latitude));
	if (latitude !== null) state.latitude = latitude;

	const longitude = parseNumber(getParam(URL_PARAM_KEYS.longitude));
	if (longitude !== null) state.longitude = longitude;

	const maxDistance = parseInt(getParam(URL_PARAM_KEYS.maxDistance));
	if (maxDistance !== null) state.maxDistance = maxDistance;

	// Bounding box
	const northLat = parseNumber(getParam(URL_PARAM_KEYS.northLat));
	if (northLat !== null) state.northLat = northLat;

	const southLat = parseNumber(getParam(URL_PARAM_KEYS.southLat));
	if (southLat !== null) state.southLat = southLat;

	const eastLon = parseNumber(getParam(URL_PARAM_KEYS.eastLon));
	if (eastLon !== null) state.eastLon = eastLon;

	const westLon = parseNumber(getParam(URL_PARAM_KEYS.westLon));
	if (westLon !== null) state.westLon = westLon;

	// Pagination & Sorting
	const page = parseInt(getParam(URL_PARAM_KEYS.page));
	if (page !== null && page > 0) state.page = page;

	const pageSize = parseInt(getParam(URL_PARAM_KEYS.pageSize));
	if (pageSize !== null && pageSize > 0) state.pageSize = pageSize;

	const sortBy = getParam(URL_PARAM_KEYS.sortBy);
	if (sortBy) state.sortBy = sortBy;

	const sortDirection = getParam(URL_PARAM_KEYS.sortDirection);
	if (sortDirection === 'asc' || sortDirection === 'desc') state.sortDirection = sortDirection;

	return state;
}

/**
 * Format a number for display (e.g., 1000000 -> "1M", 150000 -> "150k")
 */
function formatNumberShort(num: number): string {
	if (num >= 1000000) {
		return `${(num / 1000000).toFixed(num % 1000000 === 0 ? 0 : 1)}M`;
	}
	if (num >= 1000) {
		return `${(num / 1000).toFixed(num % 1000 === 0 ? 0 : 1)}k`;
	}
	return num.toString();
}

/**
 * Produces the list of active filter chips for a given filter state. Used
 * by both the live filterStore (via a $derived) and the Save Search modal
 * (for edit-mode snapshots of saved searches). Single source of truth for
 * "what fields are active" — must cover every FilterState field the user
 * can set.
 */
export function computeFilterChips(state: Partial<FilterState>): FilterChip[] {
	const chips: FilterChip[] = [];
	const mode = state.mode ?? 'listings';

	// Search
	if (state.search) {
		chips.push({ id: 'search', label: `"${state.search}"`, category: 'Search' });
	}

	// Make
	state.make?.forEach(m => {
		chips.push({ id: `make:${m}`, label: m, category: 'Make' });
	});

	// Model
	if (state.model) {
		chips.push({ id: 'model', label: state.model, category: 'Model' });
	}

	// Price (listings only)
	if (mode === 'listings' && state.priceRange && isRangeModified(state.priceRange, DEFAULTS.priceRange)) {
		const [min, max] = state.priceRange;
		let label = '';
		if (min > 0 && max < DEFAULTS.priceRange[1]) {
			label = `$${formatNumberShort(min)} - $${formatNumberShort(max)}`;
		} else if (min > 0) {
			label = `$${formatNumberShort(min)}+`;
		} else {
			label = `Up to $${formatNumberShort(max)}`;
		}
		chips.push({ id: 'priceRange', label, category: 'Price' });
	}

	// Year
	if (state.yearRange && isRangeModified(state.yearRange, DEFAULTS.yearRange)) {
		const [min, max] = state.yearRange;
		let label = '';
		if (min > DEFAULTS.yearRange[0] && max < DEFAULTS.yearRange[1]) {
			label = `${min} - ${max}`;
		} else if (min > DEFAULTS.yearRange[0]) {
			label = `${min}+`;
		} else {
			label = `Up to ${max}`;
		}
		chips.push({ id: 'yearRange', label, category: 'Year' });
	}

	// Length
	if (state.lengthRange && isRangeModified(state.lengthRange, DEFAULTS.lengthRange)) {
		const [min, max] = state.lengthRange;
		let label = '';
		if (min > DEFAULTS.lengthRange[0] && max < DEFAULTS.lengthRange[1]) {
			label = `${min}' - ${max}'`;
		} else if (min > DEFAULTS.lengthRange[0]) {
			label = `${min}'+`;
		} else {
			label = `Up to ${max}'`;
		}
		chips.push({ id: 'lengthRange', label, category: 'Length' });
	}

	// Hull Material
	state.hullMaterial?.forEach(h => {
		chips.push({ id: `hullMaterial:${h}`, label: h, category: 'Hull Material' });
	});

	// Rig Type
	state.rigType?.forEach(r => {
		chips.push({ id: `rigType:${r}`, label: r, category: 'Rig' });
	});

	// Keel Type
	state.keelType?.forEach(k => {
		chips.push({ id: `keelType:${k}`, label: k, category: 'Keel' });
	});

	// Category
	state.category?.forEach(c => {
		chips.push({ id: `category:${c}`, label: c, category: 'Category' });
	});

	// Condition (listings only)
	if (mode === 'listings') {
		state.condition?.forEach(c => {
			chips.push({ id: `condition:${c}`, label: c, category: 'Condition' });
		});
	}

	// Blue Water & Ratings
	if (state.blueWater) {
		chips.push({ id: 'blueWater', label: 'Blue Water Capable', category: 'Rating' });
	}
	if (state.minBlueWaterRating != null) {
		chips.push({ id: 'minBlueWaterRating', label: `BW Rating ${state.minBlueWaterRating}+`, category: 'Rating' });
	}
	if (state.minComfortRating != null || state.maxComfortRating != null) {
		const min = state.minComfortRating;
		const max = state.maxComfortRating;
		let label = '';
		if (min != null && max != null) label = `Comfort ${min} - ${max}`;
		else if (min != null) label = `Comfort ${min}+`;
		else if (max != null) label = `Comfort up to ${max}`;
		chips.push({ id: 'comfortRating', label, category: 'Rating' });
	}

	// Deals / Value (listings only)
	if (mode === 'listings') {
		if (state.dealsOnly) {
			chips.push({ id: 'dealsOnly', label: 'Deals Only', category: 'Value' });
		}
		if (state.minDealScore != null) {
			chips.push({ id: 'minDealScore', label: `Deal Score ${state.minDealScore}+`, category: 'Value' });
		}
		if (state.recentlyReduced) {
			chips.push({ id: 'recentlyReduced', label: 'Recently Reduced', category: 'Value' });
		}
	}

	// Designer / Builder
	state.designer?.forEach(d => {
		chips.push({ id: `designer:${d}`, label: d, category: 'Designer' });
	});
	state.builder?.forEach(b => {
		chips.push({ id: `builder:${b}`, label: b, category: 'Builder' });
	});

	// Seller (listings only)
	if (mode === 'listings') {
		state.sellerType?.forEach(s => {
			chips.push({ id: `sellerType:${s}`, label: s, category: 'Seller' });
		});
	}

	// Engine (listings only)
	if (mode === 'listings') {
		if (state.engineHoursRange && isRangeModified(state.engineHoursRange, DEFAULTS.engineHoursRange)) {
			const [min, max] = state.engineHoursRange;
			let label = '';
			if (min > 0 && max < DEFAULTS.engineHoursRange[1]) label = `${min} - ${max} hrs`;
			else if (min > 0) label = `${min}+ hrs`;
			else label = `Up to ${max} hrs`;
			chips.push({ id: 'engineHoursRange', label, category: 'Engine' });
		}
		if (state.engineHPRange && isRangeModified(state.engineHPRange, DEFAULTS.engineHPRange)) {
			const [min, max] = state.engineHPRange;
			let label = '';
			if (min > 0 && max < DEFAULTS.engineHPRange[1]) label = `${min} - ${max} HP`;
			else if (min > 0) label = `${min}+ HP`;
			else label = `Up to ${max} HP`;
			chips.push({ id: 'engineHPRange', label, category: 'Engine' });
		}
		state.fuelType?.forEach(f => {
			chips.push({ id: `fuelType:${f}`, label: f, category: 'Engine' });
		});
	}

	// Listing metadata (listings only)
	if (mode === 'listings') {
		if (state.daysOnMarket != null) {
			chips.push({ id: 'daysOnMarket', label: `< ${state.daysOnMarket} days`, category: 'Listing' });
		}
		if (state.hasImages === true) {
			chips.push({ id: 'hasImages', label: 'Has Photos', category: 'Listing' });
		}
		state.sources?.forEach(s => {
			chips.push({ id: `sources:${s}`, label: s, category: 'Source' });
		});
	}

	// Geographic
	if (state.maxDistance != null && state.latitude != null) {
		chips.push({ id: 'location', label: `Within ${state.maxDistance} mi`, category: 'Location' });
	}
	if (state.northLat != null) {
		chips.push({ id: 'boundingBox', label: 'Map Area', category: 'Location' });
	}

	// Accommodations
	if (state.minBerths != null) {
		chips.push({ id: 'minBerths', label: `${state.minBerths}+ Berths`, category: 'Accommodations' });
	}
	if (state.minCabins != null) {
		chips.push({ id: 'minCabins', label: `${state.minCabins}+ Cabins`, category: 'Accommodations' });
	}
	if (state.minHeads != null) {
		chips.push({ id: 'minHeads', label: `${state.minHeads}+ Heads`, category: 'Accommodations' });
	}

	// Dimensions
	if (state.displacementRange && isRangeModified(state.displacementRange, DEFAULTS.displacementRange)) {
		const [min, max] = state.displacementRange;
		let label = '';
		if (min > 0 && max < DEFAULTS.displacementRange[1]) label = `${formatNumberShort(min)} - ${formatNumberShort(max)} lbs`;
		else if (min > 0) label = `${formatNumberShort(min)}+ lbs`;
		else label = `Up to ${formatNumberShort(max)} lbs`;
		chips.push({ id: 'displacementRange', label, category: 'Dimensions' });
	}
	if (state.draftRange && isRangeModified(state.draftRange, DEFAULTS.draftRange)) {
		const [min, max] = state.draftRange;
		let label = '';
		if (min > 0 && max < DEFAULTS.draftRange[1]) label = `${min}' - ${max}' draft`;
		else if (min > 0) label = `${min}'+ draft`;
		else label = `Up to ${max}' draft`;
		chips.push({ id: 'draftRange', label, category: 'Dimensions' });
	}
	if (state.beamRange && isRangeModified(state.beamRange, DEFAULTS.beamRange)) {
		const [min, max] = state.beamRange;
		let label = '';
		if (min > 0 && max < DEFAULTS.beamRange[1]) label = `${min}' - ${max}' beam`;
		else if (min > 0) label = `${min}'+ beam`;
		else label = `Up to ${max}' beam`;
		chips.push({ id: 'beamRange', label, category: 'Dimensions' });
	}
	if (state.fuelCapacityRange && isRangeModified(state.fuelCapacityRange, DEFAULTS.fuelCapacityRange)) {
		const [min, max] = state.fuelCapacityRange;
		chips.push({ id: 'fuelCapacityRange', label: `${min} - ${max} gal fuel`, category: 'Dimensions' });
	}
	if (state.waterCapacityRange && isRangeModified(state.waterCapacityRange, DEFAULTS.waterCapacityRange)) {
		const [min, max] = state.waterCapacityRange;
		chips.push({ id: 'waterCapacityRange', label: `${min} - ${max} gal water`, category: 'Dimensions' });
	}

	// Hull Type (specifications only)
	if (mode === 'specifications') {
		state.hullType?.forEach(h => {
			chips.push({ id: `hullType:${h}`, label: h, category: 'Hull Type' });
		});

		// Specifications-only performance ranges
		if (state.phrfRange && isRangeModified(state.phrfRange, DEFAULTS.phrfRange)) {
			const [min, max] = state.phrfRange;
			chips.push({ id: 'phrfRange', label: `PHRF ${min} - ${max}`, category: 'Performance' });
		}
		if (state.hullSpeedRange && isRangeModified(state.hullSpeedRange, DEFAULTS.hullSpeedRange)) {
			const [min, max] = state.hullSpeedRange;
			chips.push({ id: 'hullSpeedRange', label: `Hull Speed ${min} - ${max} kt`, category: 'Performance' });
		}
		if (state.capsizeScreeningRange && isRangeModified(state.capsizeScreeningRange, DEFAULTS.capsizeScreeningRange)) {
			const [min, max] = state.capsizeScreeningRange;
			chips.push({ id: 'capsizeScreeningRange', label: `Capsize ${min} - ${max}`, category: 'Performance' });
		}
		if (state.sailAreaRange && isRangeModified(state.sailAreaRange, DEFAULTS.sailAreaRange)) {
			const [min, max] = state.sailAreaRange;
			chips.push({ id: 'sailAreaRange', label: `Sail Area ${min} - ${max} sq ft`, category: 'Performance' });
		}
		if (state.saDisplacementRatioRange && isRangeModified(state.saDisplacementRatioRange, DEFAULTS.saDisplacementRatioRange)) {
			const [min, max] = state.saDisplacementRatioRange;
			chips.push({ id: 'saDisplacementRatioRange', label: `SA/D ${min} - ${max}`, category: 'Performance' });
		}
		if (state.unitsBuiltRange && isRangeModified(state.unitsBuiltRange, DEFAULTS.unitsBuiltRange)) {
			const [min, max] = state.unitsBuiltRange;
			chips.push({ id: 'unitsBuiltRange', label: `${min} - ${max} built`, category: 'Market' });
		}
		state.buildQuality?.forEach(q => {
			chips.push({ id: `buildQuality:${q}`, label: q, category: 'Quality' });
		});
		state.ceCategory?.forEach(c => {
			chips.push({ id: `ceCategory:${c}`, label: `CE ${c}`, category: 'Quality' });
		});
	}

	// Sort — surface non-default sort selection so saved searches preserve
	// (and visually confirm) the user's chosen ordering. T-0166.
	const defaultSortBy = mode === 'listings' ? 'updated' : 'name';
	if (state.sortBy && state.sortBy !== defaultSortBy) {
		const direction = state.sortDirection === 'asc' ? '↑' : '↓';
		chips.push({ id: 'sort', label: `Sort: ${state.sortBy} ${direction}`, category: 'Sort' });
	} else if (state.sortDirection && state.sortDirection !== 'desc') {
		chips.push({ id: 'sortDirection', label: `Sort: ${state.sortDirection}`, category: 'Sort' });
	}

	return chips;
}

/**
 * Preferred ordering of filter groups so the Save Search modal, the chip
 * toolbar, and any other group-aware UI present sections in a stable,
 * logical order instead of insertion order.
 */
export const FILTER_GROUP_ORDER: string[] = [
	'Search',
	'Make',
	'Model',
	'Category',
	'Price',
	'Length',
	'Year',
	'Dimensions',
	'Accommodations',
	'Engine',
	'Hull Material',
	'Hull Type',
	'Rig',
	'Keel',
	'Designer',
	'Builder',
	'Condition',
	'Seller',
	'Source',
	'Performance',
	'Rating',
	'Value',
	'Quality',
	'Market',
	'Listing',
	'Location'
];

/**
 * Group filter chips by their `category` field and return the groups in
 * the canonical FILTER_GROUP_ORDER. Categories not in the order list are
 * appended at the end alphabetically so new fields don't silently disappear.
 */
export function groupFilterChips(chips: FilterChip[]): Array<{ category: string; chips: FilterChip[] }> {
	const map = new Map<string, FilterChip[]>();
	for (const chip of chips) {
		const list = map.get(chip.category);
		if (list) list.push(chip);
		else map.set(chip.category, [chip]);
	}

	const orderedKnown = FILTER_GROUP_ORDER.filter(k => map.has(k));
	const unknown = [...map.keys()].filter(k => !FILTER_GROUP_ORDER.includes(k)).sort();

	return [...orderedKnown, ...unknown].map(category => ({
		category,
		chips: map.get(category)!
	}));
}

/**
 * Get a human-readable description of the current filters
 */
export function getFilterDescription(state: Partial<FilterState>): string {
	const parts: string[] = [];

	if (state.search) {
		parts.push(`searching "${state.search}"`);
	}

	if (state.make && state.make.length > 0) {
		parts.push(state.make.join(', '));
	}

	if (state.priceRange && isRangeModified(state.priceRange, DEFAULTS.priceRange)) {
		const [min, max] = state.priceRange;
		if (min > 0 && max < DEFAULTS.priceRange[1]) {
			parts.push(`$${(min / 1000).toFixed(0)}k-$${(max / 1000).toFixed(0)}k`);
		} else if (min > 0) {
			parts.push(`$${(min / 1000).toFixed(0)}k+`);
		} else {
			parts.push(`under $${(max / 1000).toFixed(0)}k`);
		}
	}

	if (state.lengthRange && isRangeModified(state.lengthRange, DEFAULTS.lengthRange)) {
		const [min, max] = state.lengthRange;
		if (min > DEFAULTS.lengthRange[0] && max < DEFAULTS.lengthRange[1]) {
			parts.push(`${min}-${max} ft`);
		} else if (min > DEFAULTS.lengthRange[0]) {
			parts.push(`${min}+ ft`);
		} else {
			parts.push(`under ${max} ft`);
		}
	}

	if (state.blueWater) {
		parts.push('blue water capable');
	}

	if (state.dealsOnly) {
		parts.push('deals only');
	}

	return parts.length > 0 ? parts.join(', ') : 'all boats';
}

export { DEFAULTS as URL_FILTER_DEFAULTS };
