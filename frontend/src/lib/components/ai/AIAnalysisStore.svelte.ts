import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';

const log = logger.scoped('AIAnalysisStore');

// ────────────────────────────────────────────────────────────────────
// Types
// ────────────────────────────────────────────────────────────────────

export type ComponentKey = 'condition' | 'market' | 'negotiation' | 'authenticity';

export type ComponentStatus = 'never' | 'queued' | 'inFlight' | 'completed' | 'failed';

export interface AnalysisSummary {
	boatId: number;
	hasStoredAnalysis: boolean;
	overallScore: number | null;
	textSummary: string | null;
	keyInsights: string[];
	redFlags: string[];
	conditionScore: number | null;
	authenticityScore: number | null;
	overallCondition: string | null;
	riskLevel: string | null;
	analysisDate: string | null;
	hasCondition: boolean;
	hasMarket: boolean;
	hasNegotiation: boolean;
	hasAuthenticity: boolean;
}

export interface ConditionAnalysisResult {
	overallCondition: string;
	conditionScore: number;
	estimatedMaintenanceCost: number;
	estimatedUpgradeCost: number;
	confidenceScore: number;
	analysisDate: string;
	[key: string]: unknown;
}

export interface MarketPredictionResult {
	boatId: number;
	estimatedMarketValue: number;
	currentListingPrice: number;
	priceDifference: number;
	priceDifferencePercent: number;
	dealScore: number;
	dealRating: string;
	marketPosition: string;
	comparableBoatsCount: number;
	marketTrend: string;
	confidenceScore: number;
	factors: string[];
	analysisDate: string;
	[key: string]: unknown;
}

interface DealAnalysisFromBackend {
	boatId?: number;
	dealScore: number;
	pricePerFoot?: number;
	priceVsMarket?: number;
	hasRecentPriceReduction?: boolean;
	analysis?: string;
	generatedAt?: string;
}

export interface NegotiationStrategyResult {
	targetPrice: number;
	confidence: number;
	walkAwayPrice: number;
	analysisDate: string;
	[key: string]: unknown;
}

export interface AuthenticityScoreResult {
	authenticityScore: number;
	overallAssessment: string;
	riskLevel: string;
	confidence: number;
	analysisDate: string;
	[key: string]: unknown;
}

export interface BoatAnalysisData {
	boatId: number;
	conditionAnalysis?: ConditionAnalysisResult;
	dealAnalysis?: MarketPredictionResult;
	negotiationStrategy?: NegotiationStrategyResult;
	authenticityScore?: AuthenticityScoreResult;
	comparableBoatsCount: number;
	overallScore: number;
	recommendation: string;
	analysisDate: string;
}

export interface ListingAnalysisTicket {
	listingId: number;
	batchId: string;
	status: 'NeverAnalyzed' | 'Queued' | 'InProgress' | 'Completed' | 'PartiallyCompleted' | 'Failed';
	enqueuedAt: string;
}

export type OverallAnalysisStatus = 'completed' | 'partiallyCompleted' | 'failed' | null;

interface AIApiResponse<T> {
	success: boolean;
	data?: T;
	message?: string;
	error?: string;
}

function dealRating(score: number): string {
	if (score >= 80) return 'A';
	if (score >= 60) return 'B';
	if (score >= 40) return 'C';
	if (score >= 20) return 'D';
	return 'F';
}

function marketPositionLabel(score: number): string {
	if (score >= 80) return 'Excellent Deal';
	if (score >= 60) return 'Good Value';
	if (score >= 40) return 'Fair Price';
	if (score >= 20) return 'Above Market';
	return 'Overpriced';
}

/**
 * Adapt the backend's `DealAnalysisResult` shape (what
 * <c>FullDealAnalysis</c> stores) into the card's expected
 * `MarketPredictionResult` shape with derived rating/position labels.
 */
function adaptMarketResult(
	listingId: number,
	deal: DealAnalysisFromBackend,
	listingPrice: number
): MarketPredictionResult {
	const score = deal.dealScore ?? 0;
	const priceVsMarket = deal.priceVsMarket ?? 0;
	const estimatedValue = priceVsMarket !== 0
		? Math.round(listingPrice / (1 + priceVsMarket / 100))
		: listingPrice;

	const factors: string[] = [];
	if (deal.pricePerFoot && deal.pricePerFoot > 0)
		factors.push(`Price per foot: $${deal.pricePerFoot.toLocaleString()}`);
	if (priceVsMarket !== 0)
		factors.push(`${priceVsMarket > 0 ? 'Above' : 'Below'} market by ${Math.abs(priceVsMarket).toFixed(1)}%`);
	if (deal.hasRecentPriceReduction) factors.push('Recent price reduction detected');
	if (deal.analysis) factors.push(deal.analysis);

	return {
		boatId: deal.boatId ?? listingId,
		dealScore: score,
		dealRating: dealRating(score),
		marketPosition: marketPositionLabel(score),
		currentListingPrice: listingPrice,
		estimatedMarketValue: estimatedValue,
		priceDifference: listingPrice - estimatedValue,
		priceDifferencePercent: priceVsMarket,
		comparableBoatsCount: 0,
		marketTrend: deal.hasRecentPriceReduction ? 'Declining' : 'Stable',
		confidenceScore: score,
		factors,
		analysisDate: deal.generatedAt ?? new Date().toISOString()
	};
}

const ANALYSIS_ENDPOINTS: Record<ComponentKey, string> = {
	condition: 'condition-analysis',
	market: 'market-prediction',
	negotiation: 'negotiation-strategy',
	authenticity: 'authenticity-check'
};

const ALL_COMPONENTS: readonly ComponentKey[] = ['condition', 'market', 'negotiation', 'authenticity'];

// ────────────────────────────────────────────────────────────────────
// Store factory
// ────────────────────────────────────────────────────────────────────

export function createAIAnalysisStore(boatId: number) {
	let _boatId = $state(boatId);
	let summary = $state<AnalysisSummary | null>(null);
	let condition = $state<ConditionAnalysisResult | null>(null);
	let market = $state<MarketPredictionResult | null>(null);
	let negotiation = $state<NegotiationStrategyResult | null>(null);
	let authenticity = $state<AuthenticityScoreResult | null>(null);

	let status = $state<Record<ComponentKey, ComponentStatus>>({
		condition: 'never',
		market: 'never',
		negotiation: 'never',
		authenticity: 'never'
	});

	let componentError = $state<Record<ComponentKey, string | null>>({
		condition: null,
		market: null,
		negotiation: null,
		authenticity: null
	});

	let error = $state<string | null>(null);
	let ensuring = $state(false);
	let overallStatus = $state<OverallAnalysisStatus>(null);
	// True once the user has triggered a run (or stored analysis already
	// exists). Drives the section's idle "Run AI analysis" gate so we never
	// auto-fire the LLM on mount and show a failed state before the user asks.
	let started = $state(false);

	const isAnyLoading = $derived(
		ensuring ||
		ALL_COMPONENTS.some(c => status[c] === 'queued' || status[c] === 'inFlight')
	);

	const allCompleted = $derived(ALL_COMPONENTS.every(c => status[c] === 'completed'));

	const succeededCount = $derived(ALL_COMPONENTS.filter(c => status[c] === 'completed').length);
	const failedCount = $derived(ALL_COMPONENTS.filter(c => status[c] === 'failed').length);
	const isTerminal = $derived(ALL_COMPONENTS.every(c => status[c] === 'completed' || status[c] === 'failed'));
	const isPartiallyCompleted = $derived(isTerminal && succeededCount > 0 && failedCount > 0);
	const isFullyFailed = $derived(isTerminal && succeededCount === 0);

	const overallScore = $derived.by(() => {
		if (!allCompleted) return null;
		const scores: number[] = [];
		if (condition?.conditionScore != null) scores.push(condition.conditionScore);
		if (market?.dealScore != null) scores.push(market.dealScore);
		if (authenticity?.authenticityScore != null) scores.push(authenticity.authenticityScore);
		if (scores.length === 0) return null;
		return Math.round(scores.reduce((a, b) => a + b, 0) / scores.length);
	});

	function setComponentData(component: ComponentKey, data: unknown): void {
		switch (component) {
			case 'condition':
				condition = data as ConditionAnalysisResult;
				break;
			case 'market':
				market = adaptMarketResult(_boatId, data as DealAnalysisFromBackend, market?.currentListingPrice ?? 0);
				break;
			case 'negotiation':
				negotiation = data as NegotiationStrategyResult;
				break;
			case 'authenticity':
				authenticity = data as AuthenticityScoreResult;
				break;
		}
	}

	// ────────────────────────────────────────────────────────────────
	// Public methods
	// ────────────────────────────────────────────────────────────────

	/**
	 * Lightweight mount-time read. Loads the stored summary and, if the boat
	 * already has analysis, hydrates and shows it immediately. Does NOT fire
	 * the LLM — a boat with no analysis stays in the idle state until the user
	 * clicks "Run AI analysis". This is what replaced the auto-fire that made
	 * fresh listings show a failed condition tab on first visit.
	 */
	async function loadSummary(): Promise<void> {
		try {
			const summaryResp = await apiService.get(
				`/api/boats/${_boatId}/analysis-summary`
			) as AIApiResponse<AnalysisSummary>;

			if (summaryResp.success && summaryResp.data) {
				summary = summaryResp.data;
				if (summary.hasStoredAnalysis) {
					started = true;
					await hydrateFromBundle();
				}
			}
		} catch (err) {
			// Non-fatal: leave the section idle so the user can trigger a run.
			log.error('Error loading analysis summary:', err);
		}
	}

	/**
	 * User-triggered run ("Run AI analysis"). Reads the stored summary; if
	 * everything is already completed, hydrates from the stored bundle.
	 * Otherwise enqueues a fresh comprehensive run and lets SignalR
	 * ComponentCompleted events drive hydration.
	 */
	async function ensureAnalysis(): Promise<void> {
		if (ensuring) return;
		started = true;
		ensuring = true;
		error = null;
		try {
			const summaryResp = await apiService.get(
				`/api/boats/${_boatId}/analysis-summary`
			) as AIApiResponse<AnalysisSummary>;

			if (summaryResp.success && summaryResp.data) {
				summary = summaryResp.data;
			}

			const haveAll = summary?.hasStoredAnalysis
				&& summary.hasCondition && summary.hasMarket
				&& summary.hasNegotiation && summary.hasAuthenticity;

			if (haveAll) {
				await hydrateFromBundle();
				return;
			}

			// Mark whichever components are missing as queued; SignalR will
			// flip them to completed/failed as the orchestrator runs.
			const missing: ComponentKey[] = [];
			if (!summary?.hasCondition)    { status.condition    = 'queued'; missing.push('condition'); }
			if (!summary?.hasMarket)       { status.market       = 'queued'; missing.push('market'); }
			if (!summary?.hasNegotiation)  { status.negotiation  = 'queued'; missing.push('negotiation'); }
			if (!summary?.hasAuthenticity) { status.authenticity = 'queued'; missing.push('authenticity'); }

			// Fire-and-forget queue — orchestrator dedupes if a job is in flight.
			const ticketResp = await apiService.post(
				`/api/boats/${_boatId}/analysis/queue`
			) as AIApiResponse<ListingAnalysisTicket>;

			if (!ticketResp.success) {
				error = ticketResp.error || ticketResp.message || 'Failed to queue analysis';
				for (const c of missing) status[c] = 'failed';
			}
		} catch (err) {
			log.error('Error ensuring analysis:', err);
			error = err instanceof Error ? err.message : 'Failed to ensure analysis';
		} finally {
			ensuring = false;
		}
	}

	async function hydrateFromBundle(): Promise<void> {
		const resp = await apiService.get(
			`/api/boats/${_boatId}/comprehensive-analysis`
		) as AIApiResponse<BoatAnalysisData>;

		if (!resp.success || !resp.data) {
			throw new Error(resp.error || resp.message || 'Failed to load comprehensive analysis');
		}

		const data = resp.data;
		if (data.conditionAnalysis)    { condition    = data.conditionAnalysis;    status.condition    = 'completed'; }
		if (data.dealAnalysis)         {
			market = adaptMarketResult(_boatId, data.dealAnalysis as unknown as DealAnalysisFromBackend, market?.currentListingPrice ?? 0);
			status.market = 'completed';
		}
		if (data.negotiationStrategy)  { negotiation  = data.negotiationStrategy;  status.negotiation  = 'completed'; }
		if (data.authenticityScore)    { authenticity = data.authenticityScore;    status.authenticity = 'completed'; }
	}

	/**
	 * Triggered by the user's "Regenerate" button. Invalidates the stored
	 * bundle and enqueues a fresh comprehensive run.
	 */
	async function regenerate(): Promise<void> {
		started = true;
		ensuring = true;
		error = null;
		try {
			condition = null; market = null; negotiation = null; authenticity = null;
			for (const c of ALL_COMPONENTS) { status[c] = 'queued'; componentError[c] = null; }

			const resp = await apiService.post(
				`/api/boats/${_boatId}/analysis/regenerate`
			) as AIApiResponse<ListingAnalysisTicket>;

			if (!resp.success) {
				error = resp.error || resp.message || 'Failed to regenerate analysis';
				for (const c of ALL_COMPONENTS) status[c] = 'failed';
			}
		} catch (err) {
			log.error('Error regenerating analysis:', err);
			error = err instanceof Error ? err.message : 'Failed to regenerate analysis';
		} finally {
			ensuring = false;
		}
	}

	/**
	 * Single-component retry — used by the per-tab "Retry" button after a
	 * component failure.
	 */
	async function retryComponent(component: ComponentKey): Promise<void> {
		status[component] = 'queued';
		componentError[component] = null;
		try {
			const endpoint = ANALYSIS_ENDPOINTS[component];
			const resp = await apiService.post(
				`/api/boats/${_boatId}/${endpoint}`
			) as AIApiResponse<unknown>;

			// 200 → stored data already present (apiService treats 202 as
			// success too — the orchestrator-enqueued path lands its result
			// via SignalR ComponentCompleted).
			if (resp.success && resp.data && typeof resp.data === 'object'
				&& !('batchId' in (resp.data as object))) {
				setComponentData(component, resp.data);
				status[component] = 'completed';
			}
		} catch (err) {
			log.error(`Error retrying ${component} analysis:`, err);
			status[component] = 'failed';
			componentError[component] = err instanceof Error ? err.message : `Failed to retry ${component}`;
		}
	}

	// ────────────────────────────────────────────────────────────────
	// SignalR event handlers — wired up from signalrService when the
	// store registers itself for this boatId.
	// ────────────────────────────────────────────────────────────────

	function onComponentStarted(component: ComponentKey): void {
		status[component] = 'inFlight';
		componentError[component] = null;
	}

	function onComponentCompleted(component: ComponentKey, result: unknown): void {
		setComponentData(component, result);
		status[component] = 'completed';
		componentError[component] = null;
	}

	function onComponentFailed(component: ComponentKey, errorMessage: string): void {
		status[component] = 'failed';
		componentError[component] = errorMessage;
	}

	function onAnalysisCompleted(finalStatus: string): void {
		switch (finalStatus) {
			case 'Completed':
				overallStatus = 'completed';
				break;
			case 'PartiallyCompleted':
				overallStatus = 'partiallyCompleted';
				break;
			case 'Failed':
				overallStatus = 'failed';
				break;
			default:
				overallStatus = null;
		}
	}

	// Public surface
	return {
		get boatId() { return _boatId; },
		get summary() { return summary; },
		get condition() { return condition; },
		get market() { return market; },
		get negotiation() { return negotiation; },
		get authenticity() { return authenticity; },
		get status() { return status; },
		get componentError() { return componentError; },
		get error() { return error; },
		get isAnyLoading() { return isAnyLoading; },
		get allCompleted() { return allCompleted; },
		get overallScore() { return overallScore; },
		get overallStatus() { return overallStatus; },
		get isPartiallyCompleted() { return isPartiallyCompleted; },
		get isFullyFailed() { return isFullyFailed; },
		get succeededCount() { return succeededCount; },
		get failedCount() { return failedCount; },
		get hasStarted() { return started; },

		loadSummary,
		ensureAnalysis,
		regenerate,
		retryComponent,

		// SignalR plumbing (called by signalrService)
		onComponentStarted,
		onComponentCompleted,
		onComponentFailed,
		onAnalysisCompleted
	};
}

export type AIAnalysisStore = ReturnType<typeof createAIAnalysisStore>;
