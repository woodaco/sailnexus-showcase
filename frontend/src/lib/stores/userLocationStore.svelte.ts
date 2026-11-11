/**
 * User Location Store
 * Centralized state management for user's geographic location
 * Used by travel estimator, location intelligence, and map features
 */

import apiService from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import { LocalStorageKeys } from '$lib/constants/localStorage';

const log = logger.scoped('UserLocationStore');

export interface UserLocation {
	latitude: number;
	longitude: number;
	city?: string;
	state?: string;
	country?: string;
	accuracy?: number;
	source: 'geolocation' | 'preferences' | 'manual' | 'cached' | 'default';
	timestamp: number;
}

export interface UserLocationState {
	location: UserLocation | null;
	isLoading: boolean;
	error: string | null;
	permissionStatus: 'prompt' | 'granted' | 'denied' | 'unavailable';
	isInitialized: boolean;
}

const STORAGE_KEY = LocalStorageKeys.UserLocation;
const CACHE_EXPIRY_MS = 24 * 60 * 60 * 1000; // 24 hours

// Default location (center of USA) used as fallback
const DEFAULT_LOCATION: UserLocation = {
	latitude: 39.8283,
	longitude: -98.5795,
	city: 'Geographic Center',
	state: 'KS',
	country: 'USA',
	source: 'default',
	timestamp: Date.now()
};

function createUserLocationStore() {
	let state = $state<UserLocationState>({
		location: null,
		isLoading: false,
		error: null,
		permissionStatus: 'prompt',
		isInitialized: false
	});

	/**
	 * Load cached location from localStorage
	 */
	function loadFromCache(): UserLocation | null {
		if (typeof window === 'undefined') return null;

		try {
			const cached = localStorage.getItem(STORAGE_KEY);
			if (!cached) return null;

			const parsed = JSON.parse(cached) as UserLocation;

			if (Date.now() - parsed.timestamp > CACHE_EXPIRY_MS) {
				localStorage.removeItem(STORAGE_KEY);
				return null;
			}

			return { ...parsed, source: 'cached' };
		} catch (e) {
			log.error('Failed to load cached location from localStorage', e);
			return null;
		}
	}

	/**
	 * Save location to localStorage
	 */
	function saveToCache(location: UserLocation): void {
		if (typeof window === 'undefined') return;

		try {
			localStorage.setItem(STORAGE_KEY, JSON.stringify(location));
		} catch (e) {
			log.error('Failed to cache location to localStorage', e);
		}
	}

	/**
	 * Request browser geolocation
	 */
	async function requestGeolocation(): Promise<UserLocation | null> {
		if (typeof window === 'undefined' || !navigator.geolocation) {
			state.permissionStatus = 'unavailable';
			return null;
		}

		return new Promise((resolve) => {
			navigator.geolocation.getCurrentPosition(
				(position) => {
					state.permissionStatus = 'granted';
					const location: UserLocation = {
						latitude: position.coords.latitude,
						longitude: position.coords.longitude,
						accuracy: position.coords.accuracy,
						source: 'geolocation',
						timestamp: Date.now()
					};
					resolve(location);
				},
				(error) => {
					if (error.code === error.PERMISSION_DENIED) {
						state.permissionStatus = 'denied';
					} else {
						log.warn('Geolocation request failed', { code: error.code, message: error.message });
					}
					resolve(null);
				},
				{
					enableHighAccuracy: false,
					timeout: 10000,
					maximumAge: CACHE_EXPIRY_MS
				}
			);
		});
	}

	/**
	 * Load location preferences from backend
	 */
	async function loadFromPreferences(): Promise<UserLocation | null> {
		try {
			const response = await apiService.getUserLocationPreferences();
			if (response.success && response.data) {
				const prefs = response.data;
				if (prefs.homeLatitude && prefs.homeLongitude) {
					return {
						latitude: prefs.homeLatitude,
						longitude: prefs.homeLongitude,
						city: prefs.homeCity,
						state: prefs.homeState,
						country: prefs.homeCountry || 'USA',
						source: 'preferences',
						timestamp: Date.now()
					};
				}
			}
		} catch (e) {
			log.error('Failed to load location preferences from backend', e);
		}
		return null;
	}

	return {
		get location() { return state.location; },
		get isLoading() { return state.isLoading; },
		get error() { return state.error; },
		get permissionStatus() { return state.permissionStatus; },
		get isInitialized() { return state.isInitialized; },
		get hasLocation() { return state.location !== null; },
		get state() { return state; },

		// Convenience getters for components
		get latitude() { return state.location?.latitude ?? null; },
		get longitude() { return state.location?.longitude ?? null; },
		get coords() {
			if (!state.location) return null;
			return { lat: state.location.latitude, lon: state.location.longitude };
		},

		/**
		 * Initialize the store - call this on app startup
		 * Tries: 1. Cache -> 2. Preferences -> 3. Default
		 * Does NOT call geolocation on app startup to avoid triggering the Google
		 * geolocation API. Users can call requestPermission() to opt into geolocation.
		 */
		initialize: async () => {
			if (state.isInitialized) return;

			state.isLoading = true;
			state.error = null;

			try {
				// 1. Try loading from cache first (fastest)
				let location = loadFromCache();
				if (location) {
					state.location = location;
					state.isInitialized = true;
					state.isLoading = false;
					return;
				}

				// 2. Try user preferences from backend
				location = await loadFromPreferences();
				if (location) {
					state.location = location;
					saveToCache(location);
					state.isInitialized = true;
					state.isLoading = false;
					return;
				}

				// 3. Use default location
				state.location = DEFAULT_LOCATION;
				state.isInitialized = true;

			} catch (e) {
				log.error('Failed to initialize user location', e);
				state.error = e instanceof Error ? e.message : 'Failed to get location';
				state.location = DEFAULT_LOCATION;
				state.isInitialized = true;
			} finally {
				state.isLoading = false;
			}
		},

		/**
		 * Request geolocation permission and update location
		 */
		requestPermission: async () => {
			state.isLoading = true;
			state.error = null;

			try {
				const location = await requestGeolocation();
				if (location) {
					state.location = location;
					saveToCache(location);
					return true;
				}
				return false;
			} catch (e) {
				state.error = e instanceof Error ? e.message : 'Failed to get location';
				return false;
			} finally {
				state.isLoading = false;
			}
		},

		/**
		 * Manually set location
		 */
		setLocation: (lat: number, lon: number, city?: string, stateCode?: string, country?: string) => {
			const location: UserLocation = {
				latitude: lat,
				longitude: lon,
				city,
				state: stateCode,
				country: country || 'USA',
				source: 'manual',
				timestamp: Date.now()
			};
			state.location = location;
			saveToCache(location);
		},

		/**
		 * Clear stored location
		 */
		clear: () => {
			state.location = null;
			state.error = null;
			state.isInitialized = false;
			if (typeof window !== 'undefined') {
				localStorage.removeItem(STORAGE_KEY);
			}
		},

		/**
		 * Reset all cached location data. Idempotent — safe to call when
		 * state is already empty (e.g. on logout). Mirrors clear() and also
		 * resets the loading flag so the next user starts from a clean slate.
		 */
		reset: () => {
			state.location = null;
			state.error = null;
			state.isInitialized = false;
			state.isLoading = false;
			if (typeof window !== 'undefined') {
				localStorage.removeItem(STORAGE_KEY);
			}
		},

		/**
		 * Force refresh location from geolocation
		 */
		refresh: async () => {
			state.isLoading = true;
			state.error = null;

			try {
				const location = await requestGeolocation();
				if (location) {
					state.location = location;
					saveToCache(location);
				}
			} catch (e) {
				state.error = e instanceof Error ? e.message : 'Failed to refresh location';
			} finally {
				state.isLoading = false;
			}
		}
	};
}

export const userLocationStore = createUserLocationStore();
