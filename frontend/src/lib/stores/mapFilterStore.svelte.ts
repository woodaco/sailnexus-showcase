/**
 * Map Filter Store
 *
 * Manages map-specific filter state including viewport bounds,
 * drawing mode, and sync preferences.
 */

export interface MapBounds {
	north: number;
	south: number;
	east: number;
	west: number;
}

export interface MapFilterState {
	// Current viewport bounds
	viewport: MapBounds | null;

	// Whether to automatically sync viewport with search
	syncViewportWithSearch: boolean;

	// Show "Search this area" button when viewport changes
	showSearchAreaButton: boolean;

	// Viewport has changed since last search
	viewportChanged: boolean;

	// Drawing mode for area selection
	drawingMode: 'none' | 'rectangle' | 'polygon';

	// User-drawn shape bounds
	drawnShape: MapBounds | null;

	// Estimated count for "Search this area" button
	estimatedCount: number | null;

	// Map is loading/fetching data
	isLoading: boolean;
}

const initialState: MapFilterState = {
	viewport: null,
	syncViewportWithSearch: false,
	showSearchAreaButton: false,
	viewportChanged: false,
	drawingMode: 'none',
	drawnShape: null,
	estimatedCount: null,
	isLoading: false,
};

function createMapFilterStore() {
	let state = $state<MapFilterState>({ ...initialState });

	return {
		get state() { return state; },
		get viewport() { return state.viewport; },
		get syncViewportWithSearch() { return state.syncViewportWithSearch; },
		get showSearchAreaButton() { return state.showSearchAreaButton; },
		get viewportChanged() { return state.viewportChanged; },
		get drawingMode() { return state.drawingMode; },
		get drawnShape() { return state.drawnShape; },
		get estimatedCount() { return state.estimatedCount; },
		get isLoading() { return state.isLoading; },

		// Get the active bounds (drawn shape takes priority over viewport)
		get activeBounds(): MapBounds | null {
			return state.drawnShape ?? state.viewport;
		},

		/**
		 * Update viewport bounds (called on map move/zoom)
		 */
		setViewport(bounds: MapBounds) {
			const changed = !state.viewport ||
				bounds.north !== state.viewport.north ||
				bounds.south !== state.viewport.south ||
				bounds.east !== state.viewport.east ||
				bounds.west !== state.viewport.west;

			state = {
				...state,
				viewport: bounds,
				viewportChanged: changed,
				showSearchAreaButton: changed && !state.syncViewportWithSearch,
			};
		},

		/**
		 * Clear viewport changed flag (after search)
		 */
		clearViewportChanged() {
			state = {
				...state,
				viewportChanged: false,
				showSearchAreaButton: false,
			};
		},

		/**
		 * Toggle sync mode
		 */
		setSyncViewportWithSearch(sync: boolean) {
			state = {
				...state,
				syncViewportWithSearch: sync,
				showSearchAreaButton: !sync && state.viewportChanged,
			};
		},

		/**
		 * Set drawing mode
		 */
		setDrawingMode(mode: 'none' | 'rectangle' | 'polygon') {
			state = {
				...state,
				drawingMode: mode,
				drawnShape: mode === 'none' ? null : state.drawnShape,
			};
		},

		/**
		 * Set drawn shape bounds
		 */
		setDrawnShape(bounds: MapBounds | null) {
			state = {
				...state,
				drawnShape: bounds,
				drawingMode: 'none',
			};
		},

		/**
		 * Clear drawn shape
		 */
		clearDrawnShape() {
			state = {
				...state,
				drawnShape: null,
			};
		},

		/**
		 * Set estimated count for search area button
		 */
		setEstimatedCount(count: number | null) {
			state = {
				...state,
				estimatedCount: count,
			};
		},

		/**
		 * Set loading state
		 */
		setLoading(loading: boolean) {
			state = {
				...state,
				isLoading: loading,
			};
		},

		/**
		 * Reset to initial state
		 */
		reset() {
			state = { ...initialState };
		},

		/**
		 * Check if bounds contain a point
		 */
		boundsContainPoint(lat: number, lon: number): boolean {
			const bounds = this.activeBounds;
			if (!bounds) return true; // No bounds = all points valid

			return lat >= bounds.south &&
				lat <= bounds.north &&
				lon >= bounds.west &&
				lon <= bounds.east;
		},

		/**
		 * Calculate center of active bounds
		 */
		getBoundsCenter(): { lat: number; lon: number } | null {
			const bounds = this.activeBounds;
			if (!bounds) return null;

			return {
				lat: (bounds.north + bounds.south) / 2,
				lon: (bounds.east + bounds.west) / 2,
			};
		},

		/**
		 * Calculate approximate area in square miles
		 */
		getBoundsAreaSqMi(): number | null {
			const bounds = this.activeBounds;
			if (!bounds) return null;

			// Approximate using flat Earth assumption (good enough for UI purposes)
			const latMiles = (bounds.north - bounds.south) * 69; // ~69 miles per degree lat
			const avgLat = (bounds.north + bounds.south) / 2;
			const lonMiles = (bounds.east - bounds.west) * 69 * Math.cos(avgLat * Math.PI / 180);

			return Math.abs(latMiles * lonMiles);
		},
	};
}

export const mapFilterStore = createMapFilterStore();
