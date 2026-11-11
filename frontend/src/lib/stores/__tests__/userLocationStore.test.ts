/**
 * Tests for userLocationStore
 *
 * Since the store is a module-level singleton using Svelte 5 $state runes,
 * we use vi.importActual / dynamic import with module cache invalidation
 * to get fresh store instances per test group where needed.
 */

// Mock the apiService dependency before any imports
vi.mock('$lib/services/apiService', () => ({
	default: {
		getUserLocationPreferences: vi.fn()
	}
}));

// Setup geolocation mock on navigator
const mockGetCurrentPosition = vi.fn();
const mockWatchPosition = vi.fn();
const mockClearWatch = vi.fn();

const mockGeolocation = {
	getCurrentPosition: mockGetCurrentPosition,
	watchPosition: mockWatchPosition,
	clearWatch: mockClearWatch
};

Object.defineProperty(navigator, 'geolocation', {
	value: mockGeolocation,
	writable: true,
	configurable: true
});

import type { UserLocation } from '../userLocationStore.svelte';

const STORAGE_KEY = 'user_location';
const CACHE_EXPIRY_MS = 24 * 60 * 60 * 1000; // 24 hours

/**
 * Helper to dynamically import a fresh store instance.
 * We reset the module registry so each call returns a brand-new singleton.
 */
async function getFreshStore() {
	vi.resetModules();
	const mod = await import('../userLocationStore.svelte');
	return mod.userLocationStore;
}

/**
 * Helper: create a valid cached location JSON string
 */
function makeCachedLocation(overrides: Partial<UserLocation> = {}): string {
	const base: UserLocation = {
		latitude: 40.7128,
		longitude: -74.006,
		city: 'New York',
		state: 'NY',
		country: 'USA',
		source: 'geolocation',
		timestamp: Date.now(),
		...overrides
	};
	return JSON.stringify(base);
}

// Tests

describe('userLocationStore', () => {
	describe('initial state', () => {
		it('has null location initially', async () => {
			const store = await getFreshStore();
			expect(store.location).toBeNull();
		});

		it('is not initialized initially', async () => {
			const store = await getFreshStore();
			expect(store.isInitialized).toBe(false);
		});

		it('has "prompt" permission status initially', async () => {
			const store = await getFreshStore();
			expect(store.permissionStatus).toBe('prompt');
		});

		it('is not loading initially', async () => {
			const store = await getFreshStore();
			expect(store.isLoading).toBe(false);
		});

		it('has no error initially', async () => {
			const store = await getFreshStore();
			expect(store.error).toBeNull();
		});

		it('hasLocation is false initially', async () => {
			const store = await getFreshStore();
			expect(store.hasLocation).toBe(false);
		});

		it('latitude is null initially', async () => {
			const store = await getFreshStore();
			expect(store.latitude).toBeNull();
		});

		it('longitude is null initially', async () => {
			const store = await getFreshStore();
			expect(store.longitude).toBeNull();
		});

		it('coords is null initially', async () => {
			const store = await getFreshStore();
			expect(store.coords).toBeNull();
		});
	});

	describe('loadFromCache (via initialize)', () => {
		it('loads valid cached location and sets source to "cached"', async () => {
			const now = Date.now();
			const cached: UserLocation = {
				latitude: 34.0522,
				longitude: -118.2437,
				city: 'Los Angeles',
				state: 'CA',
				country: 'USA',
				source: 'geolocation',
				timestamp: now
			};
			localStorage.setItem(STORAGE_KEY, JSON.stringify(cached));

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location).not.toBeNull();
			expect(store.location!.latitude).toBe(34.0522);
			expect(store.location!.longitude).toBe(-118.2437);
			expect(store.location!.source).toBe('cached');
			expect(store.isInitialized).toBe(true);
		});

		it('returns null for expired cache and removes storage entry', async () => {
			const expiredTimestamp = Date.now() - CACHE_EXPIRY_MS - 1000;
			const cached: UserLocation = {
				latitude: 34.0522,
				longitude: -118.2437,
				source: 'geolocation',
				timestamp: expiredTimestamp
			};
			localStorage.setItem(STORAGE_KEY, JSON.stringify(cached));

			// Geolocation also fails so we fall through to default
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			// Mock apiService to return no preferences
			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			// Expired cache should be removed from localStorage
			expect(localStorage.removeItem).toHaveBeenCalledWith(STORAGE_KEY);
			// Falls through to default location
			expect(store.location!.source).toBe('default');
		});

		it('returns null for missing cache', async () => {
			// localStorage has no entry for STORAGE_KEY (cleared in afterEach)
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			// Should fall through to default location
			expect(store.location!.source).toBe('default');
			expect(store.location!.latitude).toBe(39.8283);
		});

		it('returns null on JSON parse error and does not throw', async () => {
			localStorage.setItem(STORAGE_KEY, 'not-valid-json{{{');

			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			const consoleSpy = vi.spyOn(console, 'error').mockImplementation(() => {});

			await store.initialize();

			// Scoped logger prefixes messages with a timestamp + "ERROR [scope]:"
			// label before delegating to console.error, so assert on a substring.
			expect(consoleSpy).toHaveBeenCalledWith(
				expect.stringContaining('ERROR [UserLocationStore]'),
				expect.stringContaining('Failed to load cached location from localStorage')
			);
			// Falls through to default
			expect(store.location!.source).toBe('default');
			consoleSpy.mockRestore();
		});
	});

	describe('saveToCache (via setLocation)', () => {
		it('serializes location to localStorage when setLocation is called', async () => {
			const store = await getFreshStore();
			store.setLocation(42.3601, -71.0589, 'Boston', 'MA', 'USA');

			expect(localStorage.setItem).toHaveBeenCalledWith(
				STORAGE_KEY,
				expect.any(String)
			);

			const saved = JSON.parse(
				(localStorage.setItem as ReturnType<typeof vi.fn>).mock.calls[0][1]
			);
			expect(saved.latitude).toBe(42.3601);
			expect(saved.longitude).toBe(-71.0589);
			expect(saved.city).toBe('Boston');
			expect(saved.state).toBe('MA');
			expect(saved.country).toBe('USA');
			expect(saved.source).toBe('manual');
		});

		it('does not throw when localStorage.setItem throws', async () => {
			vi.mocked(localStorage.setItem).mockImplementation(() => {
				throw new Error('QuotaExceededError');
			});

			const store = await getFreshStore();
			const consoleSpy = vi.spyOn(console, 'error').mockImplementation(() => {});

			// Should not throw
			expect(() => store.setLocation(0, 0)).not.toThrow();

			expect(consoleSpy).toHaveBeenCalledWith(
				expect.stringContaining('ERROR [UserLocationStore]'),
				expect.stringContaining('Failed to cache location to localStorage')
			);
			consoleSpy.mockRestore();
		});
	});

	describe('requestGeolocation (via requestPermission)', () => {
		it('sets location and permission to "granted" on success', async () => {
			mockGetCurrentPosition.mockImplementation(
				(success: PositionCallback) => {
					success({
						coords: {
							latitude: 47.6062,
							longitude: -122.3321,
							accuracy: 50,
							altitude: null,
							altitudeAccuracy: null,
							heading: null,
							speed: null
						},
						timestamp: Date.now()
					} as GeolocationPosition);
				}
			);

			const store = await getFreshStore();
			const result = await store.requestPermission();

			expect(result).toBe(true);
			expect(store.permissionStatus).toBe('granted');
			expect(store.location).not.toBeNull();
			expect(store.location!.latitude).toBe(47.6062);
			expect(store.location!.longitude).toBe(-122.3321);
			expect(store.location!.accuracy).toBe(50);
			expect(store.location!.source).toBe('geolocation');
		});

		it('saves to cache on successful geolocation', async () => {
			mockGetCurrentPosition.mockImplementation(
				(success: PositionCallback) => {
					success({
						coords: {
							latitude: 47.6062,
							longitude: -122.3321,
							accuracy: 50,
							altitude: null,
							altitudeAccuracy: null,
							heading: null,
							speed: null
						},
						timestamp: Date.now()
					} as GeolocationPosition);
				}
			);

			const store = await getFreshStore();
			await store.requestPermission();

			expect(localStorage.setItem).toHaveBeenCalledWith(
				STORAGE_KEY,
				expect.any(String)
			);
		});

		it('sets permissionStatus to "denied" on PERMISSION_DENIED error', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'User denied Geolocation',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const store = await getFreshStore();
			const result = await store.requestPermission();

			expect(result).toBe(false);
			expect(store.permissionStatus).toBe('denied');
			expect(store.location).toBeNull();
		});

		it('resolves null on non-denial geolocation error without changing permissionStatus', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 3,
						message: 'Timeout',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const store = await getFreshStore();
			const result = await store.requestPermission();

			expect(result).toBe(false);
			// permissionStatus should remain 'prompt' since it's not a PERMISSION_DENIED error
			expect(store.permissionStatus).toBe('prompt');
		});

		it('sets permissionStatus to "unavailable" when navigator.geolocation is absent', async () => {
			// Temporarily remove geolocation
			const originalGeo = navigator.geolocation;
			Object.defineProperty(navigator, 'geolocation', {
				value: undefined,
				writable: true,
				configurable: true
			});

			const store = await getFreshStore();
			const result = await store.requestPermission();

			expect(result).toBe(false);
			expect(store.permissionStatus).toBe('unavailable');

			// Restore geolocation
			Object.defineProperty(navigator, 'geolocation', {
				value: originalGeo,
				writable: true,
				configurable: true
			});
		});

		it('sets isLoading to false after requestPermission completes', async () => {
			mockGetCurrentPosition.mockImplementation(
				(success: PositionCallback) => {
					success({
						coords: {
							latitude: 0,
							longitude: 0,
							accuracy: 100,
							altitude: null,
							altitudeAccuracy: null,
							heading: null,
							speed: null
						},
						timestamp: Date.now()
					} as GeolocationPosition);
				}
			);

			const store = await getFreshStore();
			await store.requestPermission();

			expect(store.isLoading).toBe(false);
		});
	});

	describe('setLocation (manual)', () => {
		it('sets location with "manual" source', async () => {
			const store = await getFreshStore();
			store.setLocation(25.7617, -80.1918, 'Miami', 'FL', 'USA');

			expect(store.location).not.toBeNull();
			expect(store.location!.latitude).toBe(25.7617);
			expect(store.location!.longitude).toBe(-80.1918);
			expect(store.location!.city).toBe('Miami');
			expect(store.location!.state).toBe('FL');
			expect(store.location!.country).toBe('USA');
			expect(store.location!.source).toBe('manual');
		});

		it('saves to cache when setLocation is called', async () => {
			const store = await getFreshStore();
			store.setLocation(25.7617, -80.1918);

			expect(localStorage.setItem).toHaveBeenCalledWith(
				STORAGE_KEY,
				expect.any(String)
			);
		});

		it('defaults country to "USA" when not provided', async () => {
			const store = await getFreshStore();
			store.setLocation(25.7617, -80.1918, 'Miami', 'FL');

			expect(store.location!.country).toBe('USA');
		});

		it('sets timestamp on manual location', async () => {
			const now = Date.now();
			vi.setSystemTime(now);

			const store = await getFreshStore();
			store.setLocation(25.7617, -80.1918);

			expect(store.location!.timestamp).toBe(now);

			vi.useRealTimers();
		});

		it('updates convenience getters after setLocation', async () => {
			const store = await getFreshStore();
			store.setLocation(33.749, -84.388, 'Atlanta', 'GA');

			expect(store.latitude).toBe(33.749);
			expect(store.longitude).toBe(-84.388);
			expect(store.coords).toEqual({ lat: 33.749, lon: -84.388 });
			expect(store.hasLocation).toBe(true);
		});
	});

	describe('initialize', () => {
		it('loads from cache if available and sets isInitialized', async () => {
			const cached: UserLocation = {
				latitude: 41.8781,
				longitude: -87.6298,
				city: 'Chicago',
				state: 'IL',
				country: 'USA',
				source: 'geolocation',
				timestamp: Date.now()
			};
			localStorage.setItem(STORAGE_KEY, JSON.stringify(cached));

			const store = await getFreshStore();
			await store.initialize();

			expect(store.isInitialized).toBe(true);
			expect(store.location!.latitude).toBe(41.8781);
			expect(store.location!.source).toBe('cached');
			expect(store.isLoading).toBe(false);
		});

		it('falls back to preferences when no cache exists', async () => {
			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: true,
				data: {
					homeLatitude: 37.7749,
					homeLongitude: -122.4194,
					homeCity: 'San Francisco',
					homeState: 'CA',
					homeCountry: 'USA'
				}
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.latitude).toBe(37.7749);
			expect(store.location!.longitude).toBe(-122.4194);
			expect(store.location!.source).toBe('preferences');
			expect(store.isInitialized).toBe(true);
		});

		it('falls back to default when no cache and preferences fails', async () => {
			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.latitude).toBe(39.8283);
			expect(store.location!.longitude).toBe(-98.5795);
			expect(store.location!.source).toBe('default');
			expect(store.isInitialized).toBe(true);
		});

		it('falls back to default location when all sources fail', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.latitude).toBe(39.8283);
			expect(store.location!.longitude).toBe(-98.5795);
			expect(store.location!.source).toBe('default');
			expect(store.isInitialized).toBe(true);
		});

		it('does not re-initialize if already initialized', async () => {
			const cached: UserLocation = {
				latitude: 41.8781,
				longitude: -87.6298,
				source: 'geolocation',
				timestamp: Date.now()
			};
			localStorage.setItem(STORAGE_KEY, JSON.stringify(cached));

			const store = await getFreshStore();
			await store.initialize();
			const firstLocation = store.location;

			// Modify cache to prove second initialize doesn't reload
			localStorage.setItem(
				STORAGE_KEY,
				JSON.stringify({ ...cached, latitude: 99.9999 })
			);

			await store.initialize();
			expect(store.location).toBe(firstLocation);
		});

		it('sets isLoading false in finally block even on error', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockRejectedValue(
				new Error('Network error')
			);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.isLoading).toBe(false);
			// Should still get a location (default) because of the catch block
			expect(store.location).not.toBeNull();
			expect(store.isInitialized).toBe(true);
		});

		it('falls back to default when preferences API throws', async () => {
			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockRejectedValue(
				new Error('API connection failed')
			);

			const store = await getFreshStore();
			await store.initialize();

			// Preferences error is caught internally and returns null, so we get default location
			expect(store.error).toBeNull();
			expect(store.location!.source).toBe('default');
			expect(store.location!.latitude).toBe(39.8283);
			expect(store.isInitialized).toBe(true);
		});

		it('caches preferences result during initialization', async () => {
			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: true,
				data: {
					homeLatitude: 37.7749,
					homeLongitude: -122.4194,
					homeCity: 'San Francisco',
					homeState: 'CA',
					homeCountry: 'USA'
				}
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(localStorage.setItem).toHaveBeenCalledWith(
				STORAGE_KEY,
				expect.any(String)
			);
		});
	});

	describe('default location', () => {
		it('uses center of USA coordinates (39.8283, -98.5795)', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.latitude).toBe(39.8283);
			expect(store.location!.longitude).toBe(-98.5795);
		});

		it('default location has source "default"', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.source).toBe('default');
		});

		it('default location has state "KS" and country "USA"', async () => {
			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 1,
						message: 'denied',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			const { default: apiService } = await import('$lib/services/apiService');
			vi.mocked(apiService.getUserLocationPreferences).mockResolvedValue({
				success: false,
				data: null
			} as any);

			const store = await getFreshStore();
			await store.initialize();

			expect(store.location!.state).toBe('KS');
			expect(store.location!.country).toBe('USA');
		});
	});

	describe('clear', () => {
		it('resets location to null', async () => {
			const store = await getFreshStore();
			store.setLocation(40.0, -74.0);
			expect(store.location).not.toBeNull();

			store.clear();
			expect(store.location).toBeNull();
		});

		it('resets isInitialized to false', async () => {
			const cached: UserLocation = {
				latitude: 40.0,
				longitude: -74.0,
				source: 'geolocation',
				timestamp: Date.now()
			};
			localStorage.setItem(STORAGE_KEY, JSON.stringify(cached));

			const store = await getFreshStore();
			await store.initialize();
			expect(store.isInitialized).toBe(true);

			store.clear();
			expect(store.isInitialized).toBe(false);
		});

		it('resets error to null', async () => {
			// Use refresh() to set an error state, since it has a direct
			// error path when getCurrentPosition throws synchronously
			mockGetCurrentPosition.mockImplementation(() => {
				throw new Error('Geolocation crashed');
			});

			const store = await getFreshStore();
			await store.refresh();
			expect(store.error).not.toBeNull();

			store.clear();
			expect(store.error).toBeNull();
		});

		it('removes location from localStorage', async () => {
			const store = await getFreshStore();
			store.setLocation(40.0, -74.0);
			store.clear();

			expect(localStorage.removeItem).toHaveBeenCalledWith(STORAGE_KEY);
		});
	});

	describe('refresh', () => {
		it('updates location from geolocation on refresh', async () => {
			const store = await getFreshStore();
			store.setLocation(0, 0);

			mockGetCurrentPosition.mockImplementation(
				(success: PositionCallback) => {
					success({
						coords: {
							latitude: 51.5074,
							longitude: -0.1278,
							accuracy: 10,
							altitude: null,
							altitudeAccuracy: null,
							heading: null,
							speed: null
						},
						timestamp: Date.now()
					} as GeolocationPosition);
				}
			);

			await store.refresh();

			expect(store.location!.latitude).toBe(51.5074);
			expect(store.location!.longitude).toBe(-0.1278);
			expect(store.location!.source).toBe('geolocation');
		});

		it('keeps existing location when refresh geolocation fails', async () => {
			const store = await getFreshStore();
			store.setLocation(40.0, -74.0, 'NYC', 'NY');

			mockGetCurrentPosition.mockImplementation(
				(_success: PositionCallback, error: PositionErrorCallback) => {
					error({
						code: 3,
						message: 'Timeout',
						PERMISSION_DENIED: 1,
						POSITION_UNAVAILABLE: 2,
						TIMEOUT: 3
					} as GeolocationPositionError);
				}
			);

			await store.refresh();

			// Should still have original location
			expect(store.location!.latitude).toBe(40.0);
			expect(store.location!.source).toBe('manual');
		});

		it('sets isLoading false after refresh completes', async () => {
			mockGetCurrentPosition.mockImplementation(
				(success: PositionCallback) => {
					success({
						coords: {
							latitude: 0,
							longitude: 0,
							accuracy: 100,
							altitude: null,
							altitudeAccuracy: null,
							heading: null,
							speed: null
						},
						timestamp: Date.now()
					} as GeolocationPosition);
				}
			);

			const store = await getFreshStore();
			await store.refresh();

			expect(store.isLoading).toBe(false);
		});

		it('sets error when refresh throws', async () => {
			// Temporarily remove geolocation to cause a specific path,
			// or we make getCurrentPosition throw
			mockGetCurrentPosition.mockImplementation(() => {
				throw new Error('Geolocation crashed');
			});

			const store = await getFreshStore();
			await store.refresh();

			expect(store.error).toBe('Geolocation crashed');
			expect(store.isLoading).toBe(false);
		});
	});

	describe('state getter', () => {
		it('returns the full state object', async () => {
			const store = await getFreshStore();
			const fullState = store.state;

			expect(fullState).toEqual({
				location: null,
				isLoading: false,
				error: null,
				permissionStatus: 'prompt',
				isInitialized: false
			});
		});
	});
});
