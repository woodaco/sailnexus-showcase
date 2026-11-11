import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { MarketAlertDto, WatchlistMoverDto } from './types';

interface SectionState {
	loading: boolean;
	error: string | null;
}

function createPulseStore() {
	let movers = $state<WatchlistMoverDto[]>([]);
	let alerts = $state<MarketAlertDto[]>([]);
	let moverState = $state<SectionState>({ loading: false, error: null });
	let alertState = $state<SectionState>({ loading: false, error: null });
	let lookbackDays = $state(30);

	async function loadMovers(days = lookbackDays) {
		lookbackDays = days;
		moverState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<WatchlistMoverDto>(
				'/api/analytics/watchlist-movers',
				{ days }
			);
			movers = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load watchlist movers';
			logger.error('pulseStore.loadMovers failed', e);
		} finally {
			moverState = { loading: false, error: errMsg };
		}
	}

	async function loadAlerts(limit = 10) {
		alertState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<MarketAlertDto>(
				'/api/analytics/alerts',
				{ limit }
			);
			alerts = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load alerts';
			logger.error('pulseStore.loadAlerts failed', e);
		} finally {
			alertState = { loading: false, error: errMsg };
		}
	}

	async function loadAll() {
		await Promise.all([loadMovers(), loadAlerts()]);
	}

	// SignalR event handlers. Cheapest viable implementation: re-fetch
	// the relevant slice. Movers depend on PriceHistories which the
	// backend updates atomically on the price-drop path, so by the time
	// we re-query, the delta is reflected.
	function applyPriceDrop(_payload: unknown) {
		void loadMovers(lookbackDays);
	}

	function applyWatchedUpdate(_payload: unknown) {
		void loadMovers(lookbackDays);
	}

	return {
		get movers() {
			return movers;
		},
		get alerts() {
			return alerts;
		},
		get moverState() {
			return moverState;
		},
		get alertState() {
			return alertState;
		},
		get lookbackDays() {
			return lookbackDays;
		},
		set lookbackDays(v: number) {
			lookbackDays = v;
		},
		loadMovers,
		loadAlerts,
		loadAll,
		applyPriceDrop,
		applyWatchedUpdate
	};
}

export const pulseStore = createPulseStore();
