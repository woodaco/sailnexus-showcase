/**
 * Centralized round-trip between the wire formats the backend stores
 * (BoatListingSearchRequest / BoatModelSearchCriteria) and the filter
 * state / URL parameter representations used by the frontend.
 *
 * All saved-search consumers (save modal, sidebar, dashboard, alerts page)
 * must go through these helpers so that every filter field is preserved
 * end-to-end.
 */

import type { BoatListingSearchRequest, BoatModelSearchCriteria } from '../types/boat';
import type { FilterState } from '../stores/filterStore.svelte';
import { filtersToUrlParams, URL_FILTER_DEFAULTS } from './urlFilterSync';

/**
 * Parse the wire-format `searchCriteria` field (a JSON string) into a typed
 * BoatListingSearchRequest. Returns an empty object on parse failure.
 */
export function parseListingSearchCriteria(
	raw: string | null | undefined
): BoatListingSearchRequest {
	if (!raw) return {};
	try {
		return JSON.parse(raw) as BoatListingSearchRequest;
	} catch {
		return {};
	}
}

/**
 * Parse the wire-format `searchCriteria` field (a JSON string) into a typed
 * BoatModelSearchCriteria. Returns an empty object on parse failure.
 */
export function parseModelSearchCriteria(
	raw: string | null | undefined
): BoatModelSearchCriteria {
	if (!raw) return {};
	try {
		return JSON.parse(raw) as BoatModelSearchCriteria;
	} catch {
		return {};
	}
}

/**
 * Convert a persisted BoatListingSearchRequest back into a partial
 * FilterState suitable for `filterStore.applyPreset()`.
 *
 * The backend wire format uses singular fields (`make`, `hullMaterial`,
 * `rigType`, `keelType`) as well as plural arrays (`makes`, `hullMaterials`,
 * ...). We prefer arrays and fall back to wrapping the singular value.
 */
export function listingRequestToFilterState(
	req: BoatListingSearchRequest | null | undefined
): Partial<FilterState> {
	if (!req) return { mode: 'listings' };

	const state: Partial<FilterState> = { mode: 'listings' };

	// Text search
	if (req.query) state.search = req.query;

	// Multi-selects (plural arrays only — singular alias fields were removed)
	if (req.makes && req.makes.length > 0) state.make = req.makes;
	if (req.model) state.model = req.model;
	if (req.hullMaterials && req.hullMaterials.length > 0) state.hullMaterial = req.hullMaterials;
	if (req.rigTypes && req.rigTypes.length > 0) state.rigType = req.rigTypes;
	if (req.keelTypes && req.keelTypes.length > 0) state.keelType = req.keelTypes;
	if (req.fuelTypes && req.fuelTypes.length > 0) state.fuelType = req.fuelTypes;
	if (req.categories && req.categories.length > 0) state.category = req.categories;
	if (req.designers && req.designers.length > 0) state.designer = req.designers;
	if (req.builders && req.builders.length > 0) state.builder = req.builders;
	if (req.sellerTypes && req.sellerTypes.length > 0) state.sellerType = req.sellerTypes;
	if (req.conditions && req.conditions.length > 0) state.condition = req.conditions;
	if (req.sources && req.sources.length > 0) state.sources = req.sources;

	// Ranges — only set if at least one bound is provided
	if (req.minPrice != null || req.maxPrice != null) {
		state.priceRange = [
			req.minPrice ?? URL_FILTER_DEFAULTS.priceRange[0],
			req.maxPrice ?? URL_FILTER_DEFAULTS.priceRange[1]
		];
	}
	if (req.minLength != null || req.maxLength != null) {
		state.lengthRange = [
			req.minLength ?? URL_FILTER_DEFAULTS.lengthRange[0],
			req.maxLength ?? URL_FILTER_DEFAULTS.lengthRange[1]
		];
	}
	if (req.minYear != null || req.maxYear != null) {
		state.yearRange = [
			req.minYear ?? URL_FILTER_DEFAULTS.yearRange[0],
			req.maxYear ?? URL_FILTER_DEFAULTS.yearRange[1]
		];
	}
	if (req.minEngineHours != null || req.maxEngineHours != null) {
		state.engineHoursRange = [
			req.minEngineHours ?? URL_FILTER_DEFAULTS.engineHoursRange[0],
			req.maxEngineHours ?? URL_FILTER_DEFAULTS.engineHoursRange[1]
		];
	}
	if (req.minEngineHP != null || req.maxEngineHP != null) {
		state.engineHPRange = [
			req.minEngineHP ?? URL_FILTER_DEFAULTS.engineHPRange[0],
			req.maxEngineHP ?? URL_FILTER_DEFAULTS.engineHPRange[1]
		];
	}
	if (req.minDisplacement != null || req.maxDisplacement != null) {
		state.displacementRange = [
			req.minDisplacement ?? URL_FILTER_DEFAULTS.displacementRange[0],
			req.maxDisplacement ?? URL_FILTER_DEFAULTS.displacementRange[1]
		];
	}
	if (req.minDraft != null || req.maxDraft != null) {
		state.draftRange = [
			req.minDraft ?? URL_FILTER_DEFAULTS.draftRange[0],
			req.maxDraft ?? URL_FILTER_DEFAULTS.draftRange[1]
		];
	}
	if (req.minBeam != null || req.maxBeam != null) {
		state.beamRange = [
			req.minBeam ?? URL_FILTER_DEFAULTS.beamRange[0],
			req.maxBeam ?? URL_FILTER_DEFAULTS.beamRange[1]
		];
	}
	if (req.minFuelCapacity != null || req.maxFuelCapacity != null) {
		state.fuelCapacityRange = [
			req.minFuelCapacity ?? URL_FILTER_DEFAULTS.fuelCapacityRange[0],
			req.maxFuelCapacity ?? URL_FILTER_DEFAULTS.fuelCapacityRange[1]
		];
	}
	if (req.minWaterCapacity != null || req.maxWaterCapacity != null) {
		state.waterCapacityRange = [
			req.minWaterCapacity ?? URL_FILTER_DEFAULTS.waterCapacityRange[0],
			req.maxWaterCapacity ?? URL_FILTER_DEFAULTS.waterCapacityRange[1]
		];
	}

	// Booleans / flags
	if (req.bluewaterOnly) state.blueWater = true;
	if (req.minBluewaterRating != null) state.minBlueWaterRating = req.minBluewaterRating;
	if (req.minComfortRating != null) state.minComfortRating = req.minComfortRating;
	if (req.maxComfortRating != null) state.maxComfortRating = req.maxComfortRating;
	if (req.dealsOnly) state.dealsOnly = true;
	if (req.minDealScore != null) state.minDealScore = req.minDealScore;
	if (req.recentlyReduced) state.recentlyReduced = true;
	if (req.hasImages != null) state.hasImages = req.hasImages;
	if (req.daysOnMarket != null) state.daysOnMarket = req.daysOnMarket;

	// Accommodations (the fields that were being dropped on save)
	if (req.minBerths != null) state.minBerths = req.minBerths;
	if (req.minCabins != null) state.minCabins = req.minCabins;
	if (req.minHeads != null) state.minHeads = req.minHeads;

	// Geographic
	if (req.latitude != null) state.latitude = req.latitude;
	if (req.longitude != null) state.longitude = req.longitude;
	if (req.maxDistance != null) state.maxDistance = req.maxDistance;
	if (req.northLat != null) state.northLat = req.northLat;
	if (req.southLat != null) state.southLat = req.southLat;
	if (req.eastLon != null) state.eastLon = req.eastLon;
	if (req.westLon != null) state.westLon = req.westLon;

	// Sorting
	if (req.sortBy) state.sortBy = req.sortBy;
	if (req.sortDirection) state.sortDirection = req.sortDirection;

	return state;
}

/**
 * Convert a persisted BoatModelSearchCriteria back into a partial
 * FilterState for the specifications mode.
 */
export function boatModelCriteriaToFilterState(
	criteria: BoatModelSearchCriteria | null | undefined
): Partial<FilterState> {
	if (!criteria) return { mode: 'specifications' };

	const state: Partial<FilterState> = { mode: 'specifications' };

	if (criteria.query) state.search = criteria.query;

	if (criteria.makes && criteria.makes.length > 0) state.make = criteria.makes;

	if (criteria.model) state.model = criteria.model;

	if (criteria.hullTypes && criteria.hullTypes.length > 0) state.hullType = criteria.hullTypes;
	if (criteria.rigTypes && criteria.rigTypes.length > 0) state.rigType = criteria.rigTypes;
	if (criteria.keelTypes && criteria.keelTypes.length > 0) state.keelType = criteria.keelTypes;

	if (criteria.designers && criteria.designers.length > 0) state.designer = criteria.designers;
	if (criteria.builders && criteria.builders.length > 0) state.builder = criteria.builders;
	if (criteria.categories && criteria.categories.length > 0) state.category = criteria.categories;

	if (criteria.minLength != null || criteria.maxLength != null) {
		state.lengthRange = [
			criteria.minLength ?? URL_FILTER_DEFAULTS.lengthRange[0],
			criteria.maxLength ?? URL_FILTER_DEFAULTS.lengthRange[1]
		];
	}
	if (criteria.minYear != null || criteria.maxYear != null) {
		state.yearRange = [
			criteria.minYear ?? URL_FILTER_DEFAULTS.yearRange[0],
			criteria.maxYear ?? URL_FILTER_DEFAULTS.yearRange[1]
		];
	}
	if (criteria.minDisplacement != null || criteria.maxDisplacement != null) {
		state.displacementRange = [
			criteria.minDisplacement ?? URL_FILTER_DEFAULTS.displacementRange[0],
			criteria.maxDisplacement ?? URL_FILTER_DEFAULTS.displacementRange[1]
		];
	}
	if (criteria.minDraft != null || criteria.maxDraft != null) {
		state.draftRange = [
			criteria.minDraft ?? URL_FILTER_DEFAULTS.draftRange[0],
			criteria.maxDraft ?? URL_FILTER_DEFAULTS.draftRange[1]
		];
	}
	if (criteria.minBeam != null || criteria.maxBeam != null) {
		state.beamRange = [
			criteria.minBeam ?? URL_FILTER_DEFAULTS.beamRange[0],
			criteria.maxBeam ?? URL_FILTER_DEFAULTS.beamRange[1]
		];
	}

	if (criteria.minComfortRatio != null) state.minComfortRating = criteria.minComfortRatio;
	if (criteria.blueWaterCapable) state.blueWater = true;
	if (criteria.minBerths != null) state.minBerths = criteria.minBerths;
	if (criteria.minCabins != null) state.minCabins = criteria.minCabins;

	if (criteria.sortBy) state.sortBy = criteria.sortBy;
	if (criteria.sortDirection) state.sortDirection = criteria.sortDirection;

	return state;
}

/**
 * Build URL parameters for navigating to the boat-listings page with a
 * saved search applied. Routes through the shared filter state so every
 * field round-trips through the same `filtersToUrlParams` serializer that
 * the page uses on initial load.
 */
export function listingRequestToUrlParams(
	req: BoatListingSearchRequest | null | undefined
): URLSearchParams {
	return filtersToUrlParams(listingRequestToFilterState(req));
}

/**
 * Build URL parameters for navigating to the boats (specifications) page
 * with a saved model search applied.
 */
export function boatModelCriteriaToUrlParams(
	criteria: BoatModelSearchCriteria | null | undefined
): URLSearchParams {
	return filtersToUrlParams(boatModelCriteriaToFilterState(criteria));
}
