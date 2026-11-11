import { apiService, ApiError } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { MarketHotspotDto, SeasonalLocationInsightsDto } from '$lib/types/locationIntelligence';

interface SectionState {
	loading: boolean;
	error: string | null;
}

interface NearbyBoat {
	boatListingId: number;
	title?: string;
	make?: string;
	model?: string;
	year?: number;
	price: number;
	distanceMiles?: number;
	city?: string;
	state?: string;
	primaryImageUrl?: string | null;
	dealScore?: number | null;
}

const RADIUS_STORAGE_KEY = 'sailnexus.nearme.radiusMiles';
const ALLOWED_RADII = [25, 50, 100, 200] as const;
const DEFAULT_RADIUS = 50;

function readStoredRadius(): number {
	if (typeof localStorage === 'undefined') return DEFAULT_RADIUS;
	try {
		const raw = localStorage.getItem(RADIUS_STORAGE_KEY);
		if (!raw) return DEFAULT_RADIUS;
		const n = Number(raw);
		return ALLOWED_RADII.includes(n as (typeof ALLOWED_RADII)[number]) ? n : DEFAULT_RADIUS;
	} catch {
		return DEFAULT_RADIUS;
	}
}

function persistRadius(value: number) {
	if (typeof localStorage === 'undefined') return;
	try {
		localStorage.setItem(RADIUS_STORAGE_KEY, String(value));
	} catch {
		// Best-effort persistence — ignore quota/permission errors.
	}
}

function createNearMeStore() {
	let userLat = $state<number | null>(null);
	let userLon = $state<number | null>(null);
	let radiusMiles = $state(readStoredRadius());
	let hotspots = $state<MarketHotspotDto[]>([]);
	let nearbyBoats = $state<NearbyBoat[]>([]);
	let seasonal = $state<SeasonalLocationInsightsDto | null>(null);

	let hotspotState = $state<SectionState>({ loading: false, error: null });
	let nearbyState = $state<SectionState>({ loading: false, error: null });
	let seasonalState = $state<SectionState>({ loading: false, error: null });

	function setLocation(lat: number, lon: number) {
		userLat = lat;
		userLon = lon;
	}

	async function loadHotspots() {
		if (userLat == null || userLon == null) return;
		hotspotState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			// Backend binds [FromQuery] decimal? latitude / longitude — using
			// short `lat`/`lon` here silently drops the location scope and
			// returns global hotspots. T-0450.
			const result = await apiService.getPaged<MarketHotspotDto>(
				'/api/locationintelligence/market-hotspots',
				{ latitude: userLat, longitude: userLon, radiusMiles }
			);
			hotspots = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load market hotspots';
			logger.error('nearMeStore.loadHotspots failed', e);
		} finally {
			hotspotState = { loading: false, error: errMsg };
		}
	}

	async function loadNearbyBoats() {
		if (userLat == null || userLon == null) return;
		nearbyState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const radiusKm = Math.round(radiusMiles * 1.609);
			// Backend binds [FromQuery] decimal latitude / longitude. T-0450.
			const response = await apiService.get<NearbyBoat[]>(
				`/api/locationintelligence/nearby-boats?latitude=${userLat}&longitude=${userLon}&radiusKm=${radiusKm}`
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			nearbyBoats = response.data ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load nearby boats';
			logger.error('nearMeStore.loadNearbyBoats failed', e);
		} finally {
			nearbyState = { loading: false, error: errMsg };
		}
	}

	async function loadSeasonal() {
		if (userLat == null || userLon == null) return;
		seasonalState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const response = await apiService.get<SeasonalLocationInsightsDto>(
				`/api/locationintelligence/seasonal-insights?latitude=${userLat}&longitude=${userLon}`
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			seasonal = response.data ?? null;
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load seasonal insights';
			logger.error('nearMeStore.loadSeasonal failed', e);
		} finally {
			seasonalState = { loading: false, error: errMsg };
		}
	}

	async function loadAll() {
		await Promise.all([loadHotspots(), loadNearbyBoats(), loadSeasonal()]);
	}

	return {
		get userLat() {
			return userLat;
		},
		get userLon() {
			return userLon;
		},
		get radiusMiles() {
			return radiusMiles;
		},
		set radiusMiles(v: number) {
			radiusMiles = v;
			persistRadius(v);
		},
		get radiusOptions() {
			return ALLOWED_RADII;
		},
		get hotspots() {
			return hotspots;
		},
		get nearbyBoats() {
			return nearbyBoats;
		},
		get seasonal() {
			return seasonal;
		},
		get hotspotState() {
			return hotspotState;
		},
		get nearbyState() {
			return nearbyState;
		},
		get seasonalState() {
			return seasonalState;
		},
		setLocation,
		loadHotspots,
		loadNearbyBoats,
		loadSeasonal,
		loadAll
	};
}

export const nearMeStore = createNearMeStore();
