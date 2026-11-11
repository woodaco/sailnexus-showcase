/**
 * Pure conversion helpers for filterStore.
 *
 * Extracted from filterStore.svelte.ts (Phase F2) so the request-shape
 * mappers and the range-modified predicate can be unit-tested in isolation
 * and reused by other stores (e.g. mapFilterStore) without dragging the
 * whole filter singleton in.
 *
 * IMPORTANT: keep this module pure — no `$state`, no browser APIs, no
 * imports from `../stores/*`. The store wires these into `$derived.by`.
 */
import type {
	BoatListingSearchRequest,
	BoatModelSearchCriteria,
	BoatSearchRequest
} from '../types/boat';
// Type-only import to avoid runtime circularity: filterStore imports
// runtime values from this module, this module only needs the shape of
// FilterState/FilterMode.
import type { FilterMode, FilterState } from '../stores/filterStore.svelte';

// Default values for filter ranges. Mirrored from filterStore so the
// predicates in this file are self-contained. The store re-exports
// these as `FILTER_DEFAULTS` for external callers.
export const FILTER_DEFAULTS = {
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
 * True if a `[min, max]` tuple differs from its default. Treats an
 * undefined range as "not modified" so callers can pass `state.foo`
 * directly without null-checks.
 */
export function isRangeModified(
	range: [number, number] | undefined,
	defaultRange: [number, number]
): boolean {
	if (!range) return false;
	return range[0] !== defaultRange[0] || range[1] !== defaultRange[1];
}

/**
 * Build the canonical initial filter state for the given mode. The
 * `sortBy` default differs because listings are sorted by recency and
 * specs by name.
 */
export function createInitialFilterState(mode: FilterMode = 'listings'): FilterState {
	return {
		mode,
		search: '',
		make: [],
		model: '',
		lengthRange: [...FILTER_DEFAULTS.lengthRange],
		yearRange: [...FILTER_DEFAULTS.yearRange],
		hullMaterial: [],
		rigType: [],
		keelType: [],
		priceRange: [...FILTER_DEFAULTS.priceRange],
		condition: [],
		sellerType: [],
		engineHoursRange: [...FILTER_DEFAULTS.engineHoursRange],
		engineHPRange: [...FILTER_DEFAULTS.engineHPRange],
		dealsOnly: false,
		minDealScore: null,
		recentlyReduced: false,
		hasImages: null,
		daysOnMarket: null,
		sources: [],
		latitude: null,
		longitude: null,
		maxDistance: null,
		northLat: null,
		southLat: null,
		eastLon: null,
		westLon: null,
		blueWater: false,
		minBlueWaterRating: null,
		minComfortRating: null,
		maxComfortRating: null,
		minBerths: null,
		minCabins: null,
		minHeads: null,
		displacementRange: [...FILTER_DEFAULTS.displacementRange],
		draftRange: [...FILTER_DEFAULTS.draftRange],
		beamRange: [...FILTER_DEFAULTS.beamRange],
		fuelCapacityRange: [...FILTER_DEFAULTS.fuelCapacityRange],
		waterCapacityRange: [...FILTER_DEFAULTS.waterCapacityRange],
		designer: [],
		builder: [],
		category: [],
		hullType: [],
		phrfRange: [...FILTER_DEFAULTS.phrfRange],
		hullSpeedRange: [...FILTER_DEFAULTS.hullSpeedRange],
		capsizeScreeningRange: [...FILTER_DEFAULTS.capsizeScreeningRange],
		sailAreaRange: [...FILTER_DEFAULTS.sailAreaRange],
		saDisplacementRatioRange: [...FILTER_DEFAULTS.saDisplacementRatioRange],
		unitsBuiltRange: [...FILTER_DEFAULTS.unitsBuiltRange],
		buildQuality: [],
		ceCategory: [],
		fuelType: [],
		page: 1,
		pageSize: 20,
		sortBy: mode === 'listings' ? 'updated' : 'name',
		sortDirection: 'desc',
	};
}

/**
 * Convert a FilterState into the BoatListingSearchRequest the listings
 * endpoint expects. Only emits fields that have been modified from
 * defaults so the wire payload stays compact.
 */
export function toListingSearchRequest(state: FilterState): BoatListingSearchRequest {
	const request: BoatListingSearchRequest = {
		page: state.page,
		pageSize: state.pageSize,
		sortBy: state.sortBy,
		sortDirection: state.sortDirection,
	};

	if (state.search) request.query = state.search;
	if (state.make.length > 0) request.makes = state.make;
	if (state.model) request.model = state.model;

	if (isRangeModified(state.priceRange, FILTER_DEFAULTS.priceRange)) {
		if (state.priceRange[0] > 0) request.minPrice = state.priceRange[0];
		if (state.priceRange[1] < FILTER_DEFAULTS.priceRange[1]) request.maxPrice = state.priceRange[1];
	}

	if (isRangeModified(state.lengthRange, FILTER_DEFAULTS.lengthRange)) {
		if (state.lengthRange[0] > FILTER_DEFAULTS.lengthRange[0]) request.minLength = state.lengthRange[0];
		if (state.lengthRange[1] < FILTER_DEFAULTS.lengthRange[1]) request.maxLength = state.lengthRange[1];
	}

	if (isRangeModified(state.yearRange, FILTER_DEFAULTS.yearRange)) {
		if (state.yearRange[0] > FILTER_DEFAULTS.yearRange[0]) request.minYear = state.yearRange[0];
		if (state.yearRange[1] < FILTER_DEFAULTS.yearRange[1]) request.maxYear = state.yearRange[1];
	}

	if (state.hullMaterial.length > 0) request.hullMaterials = state.hullMaterial;
	if (state.rigType.length > 0) request.rigTypes = state.rigType;
	if (state.keelType.length > 0) request.keelTypes = state.keelType;
	if (state.condition.length > 0) request.conditions = state.condition;
	if (state.sellerType.length > 0) request.sellerTypes = state.sellerType;
	if (state.fuelType.length > 0) request.fuelTypes = state.fuelType;
	if (state.category.length > 0) request.categories = state.category;
	if (state.designer.length > 0) request.designers = state.designer;
	if (state.builder.length > 0) request.builders = state.builder;
	if (state.sources.length > 0) request.sources = state.sources;

	if (isRangeModified(state.engineHoursRange, FILTER_DEFAULTS.engineHoursRange)) {
		if (state.engineHoursRange[0] > 0) request.minEngineHours = state.engineHoursRange[0];
		if (state.engineHoursRange[1] < FILTER_DEFAULTS.engineHoursRange[1]) request.maxEngineHours = state.engineHoursRange[1];
	}

	if (isRangeModified(state.engineHPRange, FILTER_DEFAULTS.engineHPRange)) {
		if (state.engineHPRange[0] > 0) request.minEngineHP = state.engineHPRange[0];
		if (state.engineHPRange[1] < FILTER_DEFAULTS.engineHPRange[1]) request.maxEngineHP = state.engineHPRange[1];
	}

	if (state.dealsOnly) request.dealsOnly = true;
	if (state.minDealScore !== null) request.minDealScore = state.minDealScore;
	if (state.recentlyReduced) request.recentlyReduced = true;
	if (state.hasImages !== null) request.hasImages = state.hasImages;
	if (state.daysOnMarket !== null) request.daysOnMarket = state.daysOnMarket;

	if (state.blueWater) request.bluewaterOnly = true;
	if (state.minBlueWaterRating !== null) request.minBluewaterRating = state.minBlueWaterRating;
	if (state.minComfortRating !== null) request.minComfortRating = state.minComfortRating;
	if (state.maxComfortRating !== null) request.maxComfortRating = state.maxComfortRating;

	if (state.minBerths !== null) request.minBerths = state.minBerths;
	if (state.minCabins !== null) request.minCabins = state.minCabins;
	if (state.minHeads !== null) request.minHeads = state.minHeads;

	if (isRangeModified(state.displacementRange, FILTER_DEFAULTS.displacementRange)) {
		if (state.displacementRange[0] > 0) request.minDisplacement = state.displacementRange[0];
		if (state.displacementRange[1] < FILTER_DEFAULTS.displacementRange[1]) request.maxDisplacement = state.displacementRange[1];
	}

	if (isRangeModified(state.draftRange, FILTER_DEFAULTS.draftRange)) {
		if (state.draftRange[0] > 0) request.minDraft = state.draftRange[0];
		if (state.draftRange[1] < FILTER_DEFAULTS.draftRange[1]) request.maxDraft = state.draftRange[1];
	}

	if (isRangeModified(state.beamRange, FILTER_DEFAULTS.beamRange)) {
		if (state.beamRange[0] > 0) request.minBeam = state.beamRange[0];
		if (state.beamRange[1] < FILTER_DEFAULTS.beamRange[1]) request.maxBeam = state.beamRange[1];
	}

	// Geographic
	if (state.latitude !== null && state.longitude !== null) {
		request.latitude = state.latitude;
		request.longitude = state.longitude;
		if (state.maxDistance !== null) request.maxDistance = state.maxDistance;
	}

	// Bounding box
	if (state.northLat !== null && state.southLat !== null &&
		state.eastLon !== null && state.westLon !== null) {
		request.northLat = state.northLat;
		request.southLat = state.southLat;
		request.eastLon = state.eastLon;
		request.westLon = state.westLon;
	}

	return request;
}

/**
 * Convert state into a BoatModelSearchCriteria — the persisted shape of a
 * specifications-mode saved search. Narrower than the search request
 * because it omits paging/sort niceties.
 */
export function toBoatModelCriteria(state: FilterState): BoatModelSearchCriteria {
	const criteria: BoatModelSearchCriteria = {
		sortBy: state.sortBy,
		sortDirection: state.sortDirection,
	};

	if (state.search) criteria.query = state.search;
	if (state.make.length > 0) criteria.makes = state.make;
	if (state.model) criteria.model = state.model;
	if (state.designer.length > 0) criteria.designers = state.designer;
	if (state.builder.length > 0) criteria.builders = state.builder;
	if (state.category.length > 0) criteria.categories = state.category;

	if (state.hullType.length > 0) criteria.hullTypes = state.hullType;
	if (state.rigType.length > 0) criteria.rigTypes = state.rigType;
	if (state.keelType.length > 0) criteria.keelTypes = state.keelType;

	if (isRangeModified(state.lengthRange, FILTER_DEFAULTS.lengthRange)) {
		if (state.lengthRange[0] > FILTER_DEFAULTS.lengthRange[0]) criteria.minLength = state.lengthRange[0];
		if (state.lengthRange[1] < FILTER_DEFAULTS.lengthRange[1]) criteria.maxLength = state.lengthRange[1];
	}
	if (isRangeModified(state.yearRange, FILTER_DEFAULTS.yearRange)) {
		if (state.yearRange[0] > FILTER_DEFAULTS.yearRange[0]) criteria.minYear = state.yearRange[0];
		if (state.yearRange[1] < FILTER_DEFAULTS.yearRange[1]) criteria.maxYear = state.yearRange[1];
	}
	if (isRangeModified(state.displacementRange, FILTER_DEFAULTS.displacementRange)) {
		if (state.displacementRange[0] > 0) criteria.minDisplacement = state.displacementRange[0];
		if (state.displacementRange[1] < FILTER_DEFAULTS.displacementRange[1]) criteria.maxDisplacement = state.displacementRange[1];
	}
	if (isRangeModified(state.draftRange, FILTER_DEFAULTS.draftRange)) {
		if (state.draftRange[0] > 0) criteria.minDraft = state.draftRange[0];
		if (state.draftRange[1] < FILTER_DEFAULTS.draftRange[1]) criteria.maxDraft = state.draftRange[1];
	}
	if (isRangeModified(state.beamRange, FILTER_DEFAULTS.beamRange)) {
		if (state.beamRange[0] > 0) criteria.minBeam = state.beamRange[0];
		if (state.beamRange[1] < FILTER_DEFAULTS.beamRange[1]) criteria.maxBeam = state.beamRange[1];
	}

	if (state.minComfortRating !== null) criteria.minComfortRatio = state.minComfortRating;
	if (state.blueWater) criteria.blueWaterCapable = true;
	if (state.minBerths !== null) criteria.minBerths = state.minBerths;
	if (state.minCabins !== null) criteria.minCabins = state.minCabins;

	return criteria;
}

/**
 * Convert state into the BoatSearchRequest the specifications endpoint
 * expects. Note the asymmetry with listings mode: the bluewater toggle
 * maps onto `minBluewaterRating = 7` here because specs ranks models by
 * a 0..10 rating rather than a boolean field.
 */
export function toSpecsSearchRequest(state: FilterState): BoatSearchRequest {
	const request: BoatSearchRequest = {
		page: state.page,
		pageSize: state.pageSize,
		sortBy: state.sortBy,
		sortDirection: state.sortDirection,
	};

	// Text search
	if (state.search) request.query = state.search;
	if (state.model) request.model = state.model;

	// Array filters - multi-select
	if (state.make.length > 0) request.makes = state.make;
	if (state.hullType.length > 0) request.hullTypes = state.hullType;
	if (state.rigType.length > 0) request.rigTypes = state.rigType;
	if (state.hullMaterial.length > 0) request.hullMaterials = state.hullMaterial;
	if (state.keelType.length > 0) request.keelTypes = state.keelType;
	if (state.designer.length > 0) request.designers = state.designer;
	if (state.builder.length > 0) request.builders = state.builder;
	if (state.category.length > 0) request.categories = state.category;
	if (state.buildQuality.length > 0) request.buildQualities = state.buildQuality;
	if (state.ceCategory.length > 0) request.ceCategories = state.ceCategory;
	if (state.fuelType.length > 0) request.fuelTypes = state.fuelType;

	// Range filters
	if (isRangeModified(state.lengthRange, FILTER_DEFAULTS.lengthRange)) {
		if (state.lengthRange[0] > FILTER_DEFAULTS.lengthRange[0]) request.minLength = state.lengthRange[0];
		if (state.lengthRange[1] < FILTER_DEFAULTS.lengthRange[1]) request.maxLength = state.lengthRange[1];
	}

	if (isRangeModified(state.yearRange, FILTER_DEFAULTS.yearRange)) {
		if (state.yearRange[0] > FILTER_DEFAULTS.yearRange[0]) request.minYear = state.yearRange[0];
		if (state.yearRange[1] < FILTER_DEFAULTS.yearRange[1]) request.maxYear = state.yearRange[1];
	}

	if (isRangeModified(state.displacementRange, FILTER_DEFAULTS.displacementRange)) {
		if (state.displacementRange[0] > 0) request.minDisplacement = state.displacementRange[0];
		if (state.displacementRange[1] < FILTER_DEFAULTS.displacementRange[1]) request.maxDisplacement = state.displacementRange[1];
	}

	if (isRangeModified(state.beamRange, FILTER_DEFAULTS.beamRange)) {
		if (state.beamRange[0] > FILTER_DEFAULTS.beamRange[0]) request.minBeam = state.beamRange[0];
		if (state.beamRange[1] < FILTER_DEFAULTS.beamRange[1]) request.maxBeam = state.beamRange[1];
	}

	if (isRangeModified(state.draftRange, FILTER_DEFAULTS.draftRange)) {
		if (state.draftRange[0] > FILTER_DEFAULTS.draftRange[0]) request.minDraft = state.draftRange[0];
		if (state.draftRange[1] < FILTER_DEFAULTS.draftRange[1]) request.maxDraft = state.draftRange[1];
	}

	if (isRangeModified(state.fuelCapacityRange, FILTER_DEFAULTS.fuelCapacityRange)) {
		if (state.fuelCapacityRange[0] > 0) request.minFuelCapacity = state.fuelCapacityRange[0];
		if (state.fuelCapacityRange[1] < FILTER_DEFAULTS.fuelCapacityRange[1]) request.maxFuelCapacity = state.fuelCapacityRange[1];
	}

	if (isRangeModified(state.waterCapacityRange, FILTER_DEFAULTS.waterCapacityRange)) {
		if (state.waterCapacityRange[0] > 0) request.minWaterCapacity = state.waterCapacityRange[0];
		if (state.waterCapacityRange[1] < FILTER_DEFAULTS.waterCapacityRange[1]) request.maxWaterCapacity = state.waterCapacityRange[1];
	}

	// Performance ranges
	if (isRangeModified(state.phrfRange, FILTER_DEFAULTS.phrfRange)) {
		if (state.phrfRange[0] > FILTER_DEFAULTS.phrfRange[0]) request.minPHRFRating = state.phrfRange[0];
		if (state.phrfRange[1] < FILTER_DEFAULTS.phrfRange[1]) request.maxPHRFRating = state.phrfRange[1];
	}

	if (isRangeModified(state.hullSpeedRange, FILTER_DEFAULTS.hullSpeedRange)) {
		if (state.hullSpeedRange[0] > FILTER_DEFAULTS.hullSpeedRange[0]) request.minHullSpeed = state.hullSpeedRange[0];
		if (state.hullSpeedRange[1] < FILTER_DEFAULTS.hullSpeedRange[1]) request.maxHullSpeed = state.hullSpeedRange[1];
	}

	if (isRangeModified(state.capsizeScreeningRange, FILTER_DEFAULTS.capsizeScreeningRange)) {
		if (state.capsizeScreeningRange[0] > FILTER_DEFAULTS.capsizeScreeningRange[0]) request.minCapsizeScreening = state.capsizeScreeningRange[0];
		if (state.capsizeScreeningRange[1] < FILTER_DEFAULTS.capsizeScreeningRange[1]) request.maxCapsizeScreening = state.capsizeScreeningRange[1];
	}

	if (isRangeModified(state.sailAreaRange, FILTER_DEFAULTS.sailAreaRange)) {
		if (state.sailAreaRange[0] > FILTER_DEFAULTS.sailAreaRange[0]) request.minSailAreaTotal = state.sailAreaRange[0];
		if (state.sailAreaRange[1] < FILTER_DEFAULTS.sailAreaRange[1]) request.maxSailAreaTotal = state.sailAreaRange[1];
	}

	if (isRangeModified(state.saDisplacementRatioRange, FILTER_DEFAULTS.saDisplacementRatioRange)) {
		if (state.saDisplacementRatioRange[0] > FILTER_DEFAULTS.saDisplacementRatioRange[0]) request.minSADisplacementRatio = state.saDisplacementRatioRange[0];
		if (state.saDisplacementRatioRange[1] < FILTER_DEFAULTS.saDisplacementRatioRange[1]) request.maxSADisplacementRatio = state.saDisplacementRatioRange[1];
	}

	if (isRangeModified(state.unitsBuiltRange, FILTER_DEFAULTS.unitsBuiltRange)) {
		if (state.unitsBuiltRange[0] > FILTER_DEFAULTS.unitsBuiltRange[0]) request.minUnitsBuilt = state.unitsBuiltRange[0];
		if (state.unitsBuiltRange[1] < FILTER_DEFAULTS.unitsBuiltRange[1]) request.maxUnitsBuilt = state.unitsBuiltRange[1];
	}

	// Comfort rating
	if (state.minComfortRating !== null) request.minComfortRatio = state.minComfortRating;
	if (state.maxComfortRating !== null) request.maxComfortRatio = state.maxComfortRating;

	// Accommodations
	if (state.minBerths !== null) request.minBerths = state.minBerths;
	if (state.minCabins !== null) request.minCabins = state.minCabins;
	if (state.minHeads !== null) request.minHeads = state.minHeads;

	// Blue water — specs mode maps the boolean toggle onto a minimum rating
	// threshold (7/10) rather than the generic blueWaterCapable flag, since
	// the specs endpoint ranks boat models by rating.
	if (state.minBlueWaterRating !== null) {
		request.minBluewaterRating = state.minBlueWaterRating;
	} else if (state.blueWater) {
		request.minBluewaterRating = 7;
	}

	return request;
}
