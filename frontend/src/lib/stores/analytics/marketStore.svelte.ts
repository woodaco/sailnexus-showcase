import { apiService, ApiError } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import { notifications } from '$lib/stores/toastStore.svelte';
import type {
	BoatResearchRequest,
	BoatResearchResponse,
	GrowthForecastDto,
	MarketContextDto,
	MarketInsightDto,
	PricePredictionDto,
	PricePredictionRequest,
	SavedSearchSummary,
	SeasonalPatternsDto,
	TopPerformerDto
} from './types';

interface SectionState {
	loading: boolean;
	error: string | null;
}

interface DailyMetricPoint {
	date: string;
	averagePrice: number;
	totalListings: number;
	newListings: number;
	priceChanges: number;
	averageLength?: number;
}

function createMarketStore() {
	let dailyMetrics = $state<DailyMetricPoint[]>([]);
	let topPerformers = $state<TopPerformerDto[]>([]);
	let insights = $state<MarketInsightDto[]>([]);
	let growthForecast = $state<GrowthForecastDto | null>(null);
	let savedSearches = $state<SavedSearchSummary[]>([]);
	let selectedSegmentId = $state<string>('all');
	let prediction = $state<PricePredictionDto | null>(null);
	let research = $state<BoatResearchResponse | null>(null);
	let narrative = $state<MarketContextDto | null>(null);
	let seasonal = $state<SeasonalPatternsDto | null>(null);

	let metricsState = $state<SectionState>({ loading: false, error: null });
	let performersState = $state<SectionState>({ loading: false, error: null });
	let insightsState = $state<SectionState>({ loading: false, error: null });
	let forecastState = $state<SectionState>({ loading: false, error: null });
	let segmentsState = $state<SectionState>({ loading: false, error: null });
	let predictionState = $state<SectionState>({ loading: false, error: null });
	let researchState = $state<SectionState>({ loading: false, error: null });
	let narrativeState = $state<SectionState>({ loading: false, error: null });
	let seasonalState = $state<SectionState>({ loading: false, error: null });

	function segmentQuery(): string {
		return selectedSegmentId !== 'all' ? `&savedSearchId=${selectedSegmentId}` : '';
	}

	function segmentParam(): Record<string, string> {
		return selectedSegmentId !== 'all' ? { savedSearchId: selectedSegmentId } : {};
	}

	async function loadDailyMetrics(days = 90) {
		metricsState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<DailyMetricPoint>(
				'/api/analytics/daily-metrics',
				{ days, ...segmentParam() }
			);
			dailyMetrics = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load price trends';
			logger.error('marketStore.loadDailyMetrics failed', e);
		} finally {
			metricsState = { loading: false, error: errMsg };
		}
	}

	async function loadTopPerformers(limit = 5, daysBack = 30) {
		performersState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<TopPerformerDto>(
				'/api/analytics/top-performers',
				{ limit, daysBack, ...segmentParam() }
			);
			topPerformers = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load top performers';
			logger.error('marketStore.loadTopPerformers failed', e);
		} finally {
			performersState = { loading: false, error: errMsg };
		}
	}

	async function loadInsights(limit = 5) {
		insightsState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<MarketInsightDto>(
				'/api/analytics/insights',
				{ limit, ...segmentParam() }
			);
			insights = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load insights';
			logger.error('marketStore.loadInsights failed', e);
		} finally {
			insightsState = { loading: false, error: errMsg };
		}
	}

	async function loadGrowthForecast(timeframe = '12m') {
		forecastState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const response = await apiService.get<GrowthForecastDto>(
				`/api/analytics/growth-forecast?timeframe=${timeframe}${segmentQuery()}`
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			growthForecast = response.data ?? null;
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load forecast';
			logger.error('marketStore.loadGrowthForecast failed', e);
		} finally {
			forecastState = { loading: false, error: errMsg };
		}
	}

	async function loadSavedSearches() {
		segmentsState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const result = await apiService.getPaged<SavedSearchSummary>('/api/saved-searches');
			savedSearches = result.items ?? [];
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Failed to load saved searches';
			logger.error('marketStore.loadSavedSearches failed', e);
		} finally {
			segmentsState = { loading: false, error: errMsg };
		}
	}

	async function predictPrice(request: PricePredictionRequest) {
		predictionState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			// MarketController wraps prediction in its own ApiResponse<T> AS the response body,
			// so the apiService unwrap gives us that ApiResponse<PricePredictionDto>.
			const response = await apiService.post<{ data?: PricePredictionDto } | PricePredictionDto>(
				'/api/market/price-predictions',
				request
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			const inner = response.data;
			prediction = (inner as { data?: PricePredictionDto })?.data ?? (inner as PricePredictionDto);
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Could not generate prediction';
			logger.error('marketStore.predictPrice failed', e);
			// Surface a toast in addition to inline messaging so the failure is
			// never silent (T-0443/T-0445/T-0446/T-0450 — no more "calculate
			// did nothing" UX bugs).
			notifications.add({
				type: 'error',
				title: 'Could not estimate fair price',
				message: errMsg
			});
		} finally {
			predictionState = { loading: false, error: errMsg };
		}
	}

	async function loadSeasonalPatterns() {
		seasonalState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			type Wrapped = { data?: SeasonalPatternsDto };
			const response = await apiService.get<Wrapped | SeasonalPatternsDto>(
				'/api/market/seasonal-patterns?years=3'
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			const inner = response.data;
			seasonal =
				(inner as Wrapped)?.data ?? ((inner as SeasonalPatternsDto | undefined) ?? null);
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Could not load seasonal patterns';
			logger.error('marketStore.loadSeasonalPatterns failed', e);
		} finally {
			seasonalState = { loading: false, error: errMsg };
		}
	}

	async function runResearch(request: BoatResearchRequest) {
		researchState = { loading: true, error: null };
		research = null;
		let errMsg: string | null = null;
		try {
			const response = await apiService.post<BoatResearchResponse>(
				'/api/market/research-boat',
				request
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			research = response.data ?? null;
			if (research && !research.success && research.error) {
				errMsg = research.error;
			}
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Deeper research failed';
			logger.error('marketStore.runResearch failed', e);
		} finally {
			researchState = { loading: false, error: errMsg };
		}
	}

	function clearResearch() {
		research = null;
		researchState = { loading: false, error: null };
	}

	async function loadNarrative() {
		narrativeState = { loading: true, error: null };
		let errMsg: string | null = null;
		try {
			const body =
				selectedSegmentId !== 'all' ? { savedSearchId: Number(selectedSegmentId) } : {};
			const response = await apiService.post<MarketContextDto>(
				'/api/market/context-narrative',
				body
			);
			if (!response.success) {
				throw ApiError.fromResponse(response);
			}
			narrative = response.data ?? null;
		} catch (e) {
			errMsg = e instanceof Error ? e.message : 'Could not generate market narrative';
			logger.error('marketStore.loadNarrative failed', e);
		} finally {
			narrativeState = { loading: false, error: errMsg };
		}
	}

	async function selectSegment(id: string) {
		selectedSegmentId = id;
		// Refetch every segment-aware dataset so the charts reflect the new scope.
		await Promise.all([
			loadDailyMetrics(),
			loadTopPerformers(),
			loadInsights(),
			loadGrowthForecast(),
			loadNarrative()
		]);
	}

	function currentSegmentName(): string | null {
		if (selectedSegmentId === 'all') return null;
		const id = Number(selectedSegmentId);
		return savedSearches.find((s) => s.id === id)?.name ?? null;
	}

	// SignalR hook — semantic analysis finished on the backend, so the
	// persisted insights rows are stale. Re-fetch the current scope.
	function invalidateInsights() {
		void loadInsights();
		void loadNarrative();
	}

	async function loadAll() {
		await Promise.all([
			loadDailyMetrics(),
			loadTopPerformers(),
			loadInsights(),
			loadGrowthForecast(),
			loadSavedSearches(),
			loadNarrative(),
			loadSeasonalPatterns()
		]);
	}

	return {
		get dailyMetrics() {
			return dailyMetrics;
		},
		get topPerformers() {
			return topPerformers;
		},
		get insights() {
			return insights;
		},
		get growthForecast() {
			return growthForecast;
		},
		get savedSearches() {
			return savedSearches;
		},
		get selectedSegmentId() {
			return selectedSegmentId;
		},
		get prediction() {
			return prediction;
		},
		get research() {
			return research;
		},
		get researchState() {
			return researchState;
		},
		get narrative() {
			return narrative;
		},
		get narrativeState() {
			return narrativeState;
		},
		get seasonal() {
			return seasonal;
		},
		get seasonalState() {
			return seasonalState;
		},
		get metricsState() {
			return metricsState;
		},
		get performersState() {
			return performersState;
		},
		get insightsState() {
			return insightsState;
		},
		get forecastState() {
			return forecastState;
		},
		get segmentsState() {
			return segmentsState;
		},
		get predictionState() {
			return predictionState;
		},
		loadDailyMetrics,
		loadTopPerformers,
		loadInsights,
		loadGrowthForecast,
		loadSavedSearches,
		loadNarrative,
		loadSeasonalPatterns,
		predictPrice,
		runResearch,
		clearResearch,
		selectSegment,
		currentSegmentName,
		invalidateInsights,
		loadAll
	};
}

export const marketStore = createMarketStore();
