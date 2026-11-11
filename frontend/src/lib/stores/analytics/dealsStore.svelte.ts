import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { TopDealDto, DealsResponse, DealSummary } from './types';
import type { SemanticRecommendationItemDto } from '$lib/types/semanticIntelligence';

interface SectionState {
	loading: boolean;
	error: string | null;
}

function createDealsStore() {
	let leaderboard = $state<TopDealDto[]>([]);
	let recommendations = $state<SemanticRecommendationItemDto[]>([]);
	let analyticsDeals = $state<DealSummary[]>([]);
	let analyticsDealsLastUpdated = $state<string | null>(null);
	let leaderboardState = $state<SectionState>({ loading: false, error: null });
	let recommendationState = $state<SectionState>({ loading: false, error: null });
	let analyticsDealsState = $state<SectionState>({
		loading: false,
		error: null
	});

	async function loadLeaderboard(limit = 20, minScore?: number) {
		leaderboardState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const params: Record<string, string | number> = { limit };
			if (minScore != null) params.minScore = minScore;
			const result = await apiService.getPaged<TopDealDto>(
				'/api/listings/top-deals',
				params
			);
			leaderboard = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load top deals';
			logger.error('dealsStore.loadLeaderboard failed', e);
		} finally {
			leaderboardState = { loading: false, error: errMsg };
		}
	}

	async function loadRecommendations(maxResults = 12) {
		recommendationState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			interface RecommendationsPayload {
				items?: SemanticRecommendationItemDto[];
			}
			const response = await apiService.post<
				SemanticRecommendationItemDto[] | RecommendationsPayload
			>(
				'/api/SemanticIntelligence/recommendations/personalized',
				{ maxRecommendations: maxResults }
			);
			if (!response.success) {
				throw new Error(response.error ?? 'Failed to load recommendations');
			}
			const payload = response.data;
			if (Array.isArray(payload)) {
				recommendations = payload;
			} else if (payload && Array.isArray(payload.items)) {
				recommendations = payload.items;
			} else {
				recommendations = [];
			}
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load recommendations';
			logger.error('dealsStore.loadRecommendations failed', e);
		} finally {
			recommendationState = { loading: false, error: errMsg };
		}
	}

	async function loadAnalyticsDeals(limit = 20, savedSearchId?: number) {
		analyticsDealsState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const qs = new URLSearchParams({ limit: String(limit) });
			if (savedSearchId != null) qs.set('savedSearchId', String(savedSearchId));
			const res = await apiService.get<DealsResponse>(`/api/analytics/deals?${qs.toString()}`);
			if (!res.success) {
				throw new Error(res.error ?? 'Failed to load deals');
			}
			const payload = res.data;
			analyticsDeals = payload?.deals ?? [];
			analyticsDealsLastUpdated = payload?.lastUpdated ?? null;
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load deals';
			logger.error('dealsStore.loadAnalyticsDeals failed', e);
		} finally {
			analyticsDealsState = { loading: false, error: errMsg };
		}
	}

	async function loadAll() {
		await Promise.all([loadLeaderboard(), loadRecommendations()]);
	}

	// SignalR handlers — cheapest viable: re-fetch the leaderboard.
	// Backend persists DealScore before broadcasting, so by the time we
	// re-query the new ranking is live.
	function applyHotDealsUpdate(_payload: unknown) {
		void loadLeaderboard();
	}

	function applyHotDealAlert(_payload: unknown) {
		void loadLeaderboard();
	}

	return {
		get leaderboard() {
			return leaderboard;
		},
		get recommendations() {
			return recommendations;
		},
		get leaderboardState() {
			return leaderboardState;
		},
		get recommendationState() {
			return recommendationState;
		},
		get analyticsDeals() {
			return analyticsDeals;
		},
		get analyticsDealsLastUpdated() {
			return analyticsDealsLastUpdated;
		},
		get analyticsDealsState() {
			return analyticsDealsState;
		},
		loadLeaderboard,
		loadRecommendations,
		loadAnalyticsDeals,
		loadAll,
		applyHotDealsUpdate,
		applyHotDealAlert
	};
}

export const dealsStore = createDealsStore();
