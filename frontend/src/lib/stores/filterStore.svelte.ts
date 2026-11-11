/**
 * Single source of truth for all filter state across the application.
 * Handles URL synchronization, mode switching, and provides converters
 * for API request formats.
 */

import { browser } from '$app/environment';
import { goto, replaceState } from '$app/navigation';
import type { BoatListingSearchRequest, BoatModelSearchCriteria, BoatSearchRequest } from '../types/boat';
import {
	computeFilterChips,
	filtersToUrlParams,
	urlParamsToFilters,
	type FilterChip
} from '../utils/urlFilterSync';
import {
	boatModelCriteriaToFilterState,
	listingRequestToFilterState
} from '../utils/savedSearchConversion';
import {
	FILTER_DEFAULTS as DEFAULTS,
	createInitialFilterState as createInitialState,
	isRangeModified,
	toListingSearchRequest as buildListingSearchRequest,
	toSpecsSearchRequest as buildSpecsSearchRequest,
	toBoatModelCriteria as buildBoatModelCriteria,
} from '../services/filterService';

export type FilterMode = 'listings' | 'specifications';

/**
 * Filter state covering both listings and specifications modes
 */
export interface FilterState {
	mode: FilterMode;

	// Common filters
	search: string;
	make: string[];
	model: string;
	lengthRange: [number, number];
	yearRange: [number, number];
	hullMaterial: string[];
	rigType: string[];
	keelType: string[];

	// Listings-only filters
	priceRange: [number, number];
	condition: string[];
	sellerType: string[];
	engineHoursRange: [number, number];
	engineHPRange: [number, number];
	dealsOnly: boolean;
	minDealScore: number | null;
	recentlyReduced: boolean;
	hasImages: boolean | null;
	daysOnMarket: number | null;
	sources: string[];

	// Geographic filters
	latitude: number | null;
	longitude: number | null;
	maxDistance: number | null;
	// Bounding box (for map viewport)
	northLat: number | null;
	southLat: number | null;
	eastLon: number | null;
	westLon: number | null;

	// BlueWater & Technical
	blueWater: boolean;
	minBlueWaterRating: number | null;
	minComfortRating: number | null;
	maxComfortRating: number | null;

	// Accommodations
	minBerths: number | null;
	minCabins: number | null;
	minHeads: number | null;

	// Dimensions
	displacementRange: [number, number];
	draftRange: [number, number];
	beamRange: [number, number];
	fuelCapacityRange: [number, number];
	waterCapacityRange: [number, number];

	// Designer/Builder
	designer: string[];
	builder: string[];

	// Category
	category: string[];

	// Specifications-only (PHRF, hull speed, etc)
	hullType: string[];
	phrfRange: [number, number];
	hullSpeedRange: [number, number];
	capsizeScreeningRange: [number, number];
	sailAreaRange: [number, number];
	saDisplacementRatioRange: [number, number];
	unitsBuiltRange: [number, number];
	buildQuality: string[];
	ceCategory: string[];

	// Fuel type (listings)
	fuelType: string[];

	// Pagination & Sorting
	page: number;
	pageSize: number;
	sortBy: string;
	sortDirection: 'asc' | 'desc';
}

function createFilterStore() {
	let state = $state<FilterState>(createInitialState('listings'));
	let isUpdatingUrl = false;
	let isInitialized = false;
	let popstateListenerAttached = false;

	// AI-search interpretation chip exclusions, scoped per search query.
	// Lives outside the URL-synced FilterState so the set survives popstate
	// rehydration and AI-search fallback (where the page may flip back to
	// standard search and rerun). Cleared explicitly via
	// clearExcludedExtractedFields(), reset(), or when the query context
	// changes.
	let excludedExtractedFields = $state<Set<string>>(new Set());
	let excludedFieldsQueryContext = $state<string>('');

	/**
	 * Re-hydrate filter state from the current `window.location` search
	 * params. Wired to the browser popstate event so back/forward
	 * navigation resyncs the store to whatever filters the URL encodes.
	 */
	function rehydrateFromCurrentUrl() {
		if (!browser || isUpdatingUrl) return;
		const url = new URL(window.location.href);
		const parsed = urlParamsToFilters(url.searchParams, state.mode);
		isUpdatingUrl = true;
		try {
			state = { ...createInitialState(state.mode), ...parsed, mode: state.mode };
		} finally {
			isUpdatingUrl = false;
		}
	}

	function ensurePopstateListener() {
		if (!browser || popstateListenerAttached) return;
		window.addEventListener('popstate', rehydrateFromCurrentUrl);
		popstateListenerAttached = true;
	}

	const filterCount = $derived.by(() => {
		let count = 0;

		if (state.search) count++;
		if (state.make.length > 0) count++;
		if (state.model) count++;
		if (isRangeModified(state.lengthRange, DEFAULTS.lengthRange)) count++;
		if (isRangeModified(state.yearRange, DEFAULTS.yearRange)) count++;
		if (state.hullMaterial.length > 0) count++;
		if (state.rigType.length > 0) count++;
		if (state.keelType.length > 0) count++;
		if (state.category.length > 0) count++;
		if (state.designer.length > 0) count++;
		if (state.builder.length > 0) count++;
		if (state.blueWater) count++;
		if (state.minBlueWaterRating !== null) count++;
		if (state.minComfortRating !== null || state.maxComfortRating !== null) count++;
		if (state.minBerths !== null) count++;
		if (state.minCabins !== null) count++;
		if (state.minHeads !== null) count++;
		if (isRangeModified(state.displacementRange, DEFAULTS.displacementRange)) count++;
		if (isRangeModified(state.draftRange, DEFAULTS.draftRange)) count++;
		if (isRangeModified(state.beamRange, DEFAULTS.beamRange)) count++;
		if (isRangeModified(state.fuelCapacityRange, DEFAULTS.fuelCapacityRange)) count++;
		if (isRangeModified(state.waterCapacityRange, DEFAULTS.waterCapacityRange)) count++;

		if (state.mode === 'listings') {
			if (isRangeModified(state.priceRange, DEFAULTS.priceRange)) count++;
			if (state.condition.length > 0) count++;
			if (state.sellerType.length > 0) count++;
			if (isRangeModified(state.engineHoursRange, DEFAULTS.engineHoursRange)) count++;
			if (isRangeModified(state.engineHPRange, DEFAULTS.engineHPRange)) count++;
			if (state.dealsOnly) count++;
			if (state.minDealScore !== null) count++;
			if (state.recentlyReduced) count++;
			if (state.hasImages !== null) count++;
			if (state.daysOnMarket !== null) count++;
			if (state.sources.length > 0) count++;
			if (state.fuelType.length > 0) count++;
			if (state.maxDistance !== null && state.latitude !== null) count++;
			if (state.northLat !== null) count++; // Bounding box active
		}

		if (state.mode === 'specifications') {
			if (state.hullType.length > 0) count++;
			if (isRangeModified(state.phrfRange, DEFAULTS.phrfRange)) count++;
			if (isRangeModified(state.hullSpeedRange, DEFAULTS.hullSpeedRange)) count++;
			if (isRangeModified(state.capsizeScreeningRange, DEFAULTS.capsizeScreeningRange)) count++;
			if (isRangeModified(state.sailAreaRange, DEFAULTS.sailAreaRange)) count++;
			if (isRangeModified(state.saDisplacementRatioRange, DEFAULTS.saDisplacementRatioRange)) count++;
			if (isRangeModified(state.unitsBuiltRange, DEFAULTS.unitsBuiltRange)) count++;
			if (state.buildQuality.length > 0) count++;
			if (state.ceCategory.length > 0) count++;
		}

		return count;
	});

	// Compute active filter chips for UI display (delegated to the pure
	// computeFilterChips helper in urlFilterSync.ts so the same logic can
	// be reused against saved-search snapshots in the Save Search modal).
	const activeChips = $derived.by((): FilterChip[] => computeFilterChips(state));

	// Convert state to BoatListingSearchRequest for API calls (delegated
	// to the pure mapper in filterService so it can be unit-tested in
	// isolation and shared with mapFilterStore).
	const toListingSearchRequest = $derived.by((): BoatListingSearchRequest =>
		buildListingSearchRequest(state)
	);

	/**
	 * Convert state to a BoatModelSearchCriteria (the shape used for
	 * persisting saved searches in specifications mode). This is a
	 * narrower subset than `toSpecsSearchRequest` — the backend stores
	 * it verbatim in the SavedSearch.SearchCriteria JSON blob.
	 */
	const toBoatModelCriteria = $derived.by((): BoatModelSearchCriteria =>
		buildBoatModelCriteria(state)
	);

	// Convert state to BoatSearchRequest for specs API calls (delegated
	// to filterService.toSpecsSearchRequest).
	const toSpecsSearchRequest = $derived.by((): BoatSearchRequest =>
		buildSpecsSearchRequest(state)
	);

	return {
		get state() { return state; },
		get mode() { return state.mode; },
		get filterCount() { return filterCount; },
		get activeChips() { return activeChips; },
		get toListingSearchRequest() { return toListingSearchRequest; },
		get toSpecsSearchRequest() { return toSpecsSearchRequest; },
		get toBoatModelCriteria() { return toBoatModelCriteria; },
		get isInitialized() { return isInitialized; },
		get defaults() { return DEFAULTS; },
		get excludedExtractedFields() { return excludedExtractedFields; },
		get excludedFieldsQueryContext() { return excludedFieldsQueryContext; },

		/**
		 * Add an AI-interpretation field name to the exclusion set, scoped to
		 * the given query. If the query context changes, the prior set is
		 * dropped first so a brand-new question starts fresh. Survives
		 * popstate rehydration and AI-search fallback.
		 */
		addExcludedExtractedField(field: string, queryContext: string) {
			if (excludedFieldsQueryContext !== queryContext) {
				excludedExtractedFields = new Set([field]);
				excludedFieldsQueryContext = queryContext;
			} else {
				excludedExtractedFields = new Set([...excludedExtractedFields, field]);
			}
		},

		/**
		 * Reset chip exclusions when the active query changes. Idempotent —
		 * a no-op when the context already matches.
		 */
		syncExcludedFieldsQueryContext(queryContext: string) {
			if (excludedFieldsQueryContext !== queryContext) {
				excludedExtractedFields = new Set();
				excludedFieldsQueryContext = queryContext;
			}
		},

		/**
		 * Clear AI-interpretation chip exclusions explicitly (e.g. when the
		 * user toggles AI search off or clears the query).
		 */
		clearExcludedExtractedFields() {
			excludedExtractedFields = new Set();
			excludedFieldsQueryContext = '';
		},

		/**
		 * Initialize from URL params
		 */
		initFromUrl(url: URL, mode: FilterMode = 'listings') {
			const parsed = urlParamsToFilters(url.searchParams, mode);
			state = { ...createInitialState(mode), ...parsed, mode };
			isInitialized = true;
			ensurePopstateListener();
		},

		/**
		 * Set filter mode
		 */
		setMode(mode: FilterMode) {
			if (state.mode !== mode) {
				const sortBy = mode === 'listings' ? 'updated' : 'name';
				state = { ...state, mode, sortBy, page: 1 };
			}
		},

		/**
		 * Set a single filter value
		 */
		setFilter<K extends keyof FilterState>(key: K, value: FilterState[K]) {
			state = { ...state, [key]: value, page: 1 };
		},

		/**
		 * Set multiple filter values at once
		 */
		setFilters(updates: Partial<FilterState>) {
			state = { ...state, ...updates, page: 1 };
		},

		/**
		 * Update pagination without resetting page
		 */
		setPage(page: number) {
			state = { ...state, page };
		},

		/**
		 * Set sorting
		 */
		setSort(sortBy: string, sortDirection: 'asc' | 'desc' = 'desc') {
			state = { ...state, sortBy, sortDirection, page: 1 };
		},

		/**
		 * Set geographic location for distance-based search
		 */
		setLocation(lat: number, lon: number, maxDistance?: number) {
			state = {
				...state,
				latitude: lat,
				longitude: lon,
				maxDistance: maxDistance ?? state.maxDistance,
				page: 1
			};
		},

		/**
		 * Clear geographic location
		 */
		clearLocation() {
			state = {
				...state,
				latitude: null,
				longitude: null,
				maxDistance: null,
				page: 1
			};
		},

		/**
		 * Set bounding box for map viewport filtering
		 */
		setBoundingBox(bounds: { north: number; south: number; east: number; west: number }) {
			state = {
				...state,
				northLat: bounds.north,
				southLat: bounds.south,
				eastLon: bounds.east,
				westLon: bounds.west,
				page: 1
			};
		},

		/**
		 * Clear bounding box
		 */
		clearBoundingBox() {
			state = {
				...state,
				northLat: null,
				southLat: null,
				eastLon: null,
				westLon: null,
				page: 1
			};
		},

		/**
		 * Remove a filter by chip ID
		 */
		removeFilter(chipId: string) {
			// Handle array-type filters (format: "key:value")
			if (chipId.includes(':')) {
				const [key, value] = chipId.split(':');
				const arrayKey = key as keyof FilterState;
				const currentValue = state[arrayKey];
				if (Array.isArray(currentValue)) {
					state = {
						...state,
						[arrayKey]: currentValue.filter(v => v !== value),
						page: 1
					};
				}
				return;
			}

			// Handle specific filter types
			switch (chipId) {
				case 'search':
					state = { ...state, search: '', page: 1 };
					break;
				case 'model':
					state = { ...state, model: '', page: 1 };
					break;
				case 'priceRange':
					state = { ...state, priceRange: [...DEFAULTS.priceRange], page: 1 };
					break;
				case 'yearRange':
					state = { ...state, yearRange: [...DEFAULTS.yearRange], page: 1 };
					break;
				case 'lengthRange':
					state = { ...state, lengthRange: [...DEFAULTS.lengthRange], page: 1 };
					break;
				case 'blueWater':
					state = { ...state, blueWater: false, page: 1 };
					break;
				case 'minBlueWaterRating':
					state = { ...state, minBlueWaterRating: null, page: 1 };
					break;
				case 'dealsOnly':
					state = { ...state, dealsOnly: false, page: 1 };
					break;
				case 'recentlyReduced':
					state = { ...state, recentlyReduced: false, page: 1 };
					break;
				case 'daysOnMarket':
					state = { ...state, daysOnMarket: null, page: 1 };
					break;
				case 'hasImages':
					state = { ...state, hasImages: null, page: 1 };
					break;
				case 'location':
					this.clearLocation();
					break;
				case 'boundingBox':
					this.clearBoundingBox();
					break;
				case 'minBerths':
					state = { ...state, minBerths: null, page: 1 };
					break;
				case 'minCabins':
					state = { ...state, minCabins: null, page: 1 };
					break;
				case 'minHeads':
					state = { ...state, minHeads: null, page: 1 };
					break;
			}
		},

		/**
		 * Reset all filters to defaults
		 */
		resetFilters() {
			const mode = state.mode;
			state = createInitialState(mode);
		},

		/**
		 * Reset cached filter state to defaults. Idempotent — safe to
		 * call when state already matches defaults. Alias for
		 * resetFilters() so authStore.logout() can call reset() on
		 * every store with a consistent contract.
		 */
		reset() {
			const mode = state.mode;
			state = createInitialState(mode);
			// AI-search chip exclusions are wiped on full reset (logout, etc.)
			// but explicitly preserved across popstate rehydration since they
			// live outside FilterState.
			excludedExtractedFields = new Set();
			excludedFieldsQueryContext = '';
			// Idempotent teardown of the popstate listener so a logout fully
			// detaches us from the window. ensurePopstateListener() will
			// reattach next time filters are touched.
			if (browser && popstateListenerAttached) {
				window.removeEventListener('popstate', rehydrateFromCurrentUrl);
				popstateListenerAttached = false;
			}
		},

		/**
		 * Apply a preset filter configuration
		 */
		applyPreset(preset: Partial<FilterState>) {
			const mode = state.mode;
			state = { ...createInitialState(mode), ...preset, mode, page: 1 };
		},

		/**
		 * Apply a saved BoatListingSearchRequest to the store (used by the
		 * Apply Saved Search flow). Fully replaces the current filter state
		 * with a fresh initial state + the saved criteria, ensuring that
		 * every field the user saved is restored and nothing from the
		 * previous session leaks through.
		 */
		applyListingSearchRequest(request: BoatListingSearchRequest | null | undefined) {
			const parsed = listingRequestToFilterState(request);
			state = { ...createInitialState('listings'), ...parsed, mode: 'listings', page: 1 };
		},

		/**
		 * Apply a saved BoatModelSearchCriteria to the store (specifications mode).
		 */
		applyBoatModelCriteria(criteria: BoatModelSearchCriteria | null | undefined) {
			const parsed = boatModelCriteriaToFilterState(criteria);
			state = { ...createInitialState('specifications'), ...parsed, mode: 'specifications', page: 1 };
		},

		/**
		 * Sync current filters to URL
		 */
		syncToUrl(baseUrl?: string) {
			if (!browser || isUpdatingUrl) return;

			isUpdatingUrl = true;
			const params = filtersToUrlParams(state);
			const newUrl = params.toString()
				? `${baseUrl ?? window.location.pathname}?${params.toString()}`
				: baseUrl ?? window.location.pathname;

			// Use SvelteKit's replaceState to avoid conflict with router
			replaceState(newUrl, {});
			isUpdatingUrl = false;
		},

		/**
		 * Navigate to a new URL with current filters
		 */
		async navigateWithFilters(path: string) {
			if (!browser) return;

			const params = filtersToUrlParams(state);
			const newUrl = params.toString() ? `${path}?${params.toString()}` : path;
			await goto(newUrl);
		},
	};
}

export const filterStore = createFilterStore();

// Export defaults for external use
export { DEFAULTS as FILTER_DEFAULTS };
