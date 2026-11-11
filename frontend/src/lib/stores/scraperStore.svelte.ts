import { apiService, extractResponseData } from '$lib/services/apiService';
import { signalrService } from '$lib/services/signalrService.svelte';
import { logger } from '$lib/utils/logger';
import { ScraperHubMethods } from '$lib/constants/signalr';
import { scraperMetricsStore } from './scraperMetricsStore.svelte';
import {
	scraperValidationService,
	type ValidateConfigurationRequest,
	type ValidateConfigurationResponse,
	type PythonValidationResult
} from '$lib/services/scraperValidationService';
import type { ScraperTestResult, ScraperPerformanceMetrics } from '$lib/types/scraper';
import type {
	ScraperStatisticsExtended,
	PerformanceTrendsResponse,
	ScraperHealthResponse
} from './scraperMetricsStore.svelte';

const log = logger.scoped('ScraperStore');
import type {
	ScraperConfiguration,
	ScraperRun,
	ScraperRunResult,
	ScraperStatistics,
	ScraperTemplate,
	ScraperRunOptions,
	CreateScraperRequest,
	UpdateScraperRequest,
	ExploreWebsiteOptions,
	ExploreWebsiteResponse
} from '$lib/types/scraper';

// Re-export types for other components
export type { ScraperConfiguration, ScraperRun, ScraperStatistics, ScraperRunResult };

// Re-export types from split modules so existing import sites keep compiling.
// New code should import these directly from their owning module.
export type {
	ScraperStatisticsExtended,
	PerformanceTrendsResponse,
	ScraperTrendData,
	TrendDataPoint,
	AggregateTrendData,
	ScraperHealthResponse,
	HealthIssue
} from './scraperMetricsStore.svelte';
export type {
	ValidateConfigurationRequest,
	ValidateConfigurationResponse,
	PythonValidationResult
} from '$lib/services/scraperValidationService';

export interface ActiveRunInfo {
	runId: number;
	scraperId: number;
	scraperName?: string;
	stage?: string;
	itemsScraped?: number;
	currentUrl?: string;
	progress?: number;
	startTime?: string;
}

// Bulk operation result
export interface BulkOperationResult {
	success: boolean;
	message: string;
	affectedCount: number;
	failedCount: number;
	details?: BulkOperationDetail[];
}

export interface BulkOperationDetail {
	scraperId: number;
	success: boolean;
	message?: string;
}

// Real-time progress tracking for active scrapers (legacy)
export interface ScraperProgress {
	runId: string;
	scraperId: string;
	scraperName: string;
	stage: string;
	itemsScraped: number;
	currentUrl: string;
	progress: number;
	startTime: Date;
	lastUpdate: Date;
}

// Detailed progress event for full scraper visibility
export interface DetailedScraperProgress {
	runId: number;
	scraperId: number;
	scraperName: string;
	timestamp: string;
	phase: string;
	subPhase?: string;
	phaseDisplayName?: string;
	subPhaseDisplayName?: string;
	progressPercentage: number;
	phaseProgress: number;
	itemsFound: number;
	itemsProcessed: number;
	itemsSuccessful: number;
	itemsFailed: number;
	currentUrl?: string;
	currentAction?: string;
	currentElement?: string;
	phaseElapsedMs: number;
	estimatedRemainingMs?: number;
	totalElapsedMs: number;
	averageQualityScore: number;
	extractionConfidence: number;
	pagesLoaded: number;
	bytesDownloaded: number;
	requestsMade: number;
	errorsEncountered: number;
	browserState?: BrowserState;
	discoveryStats?: DiscoveryStats;
	status: string;
	pythonService: boolean;
	startedAt?: string;
	estimatedTimeRemaining?: number | null;
	totalItems?: number;
	pagesProcessed?: number;
	totalPages?: number;
}

export interface BrowserState {
	currentUrl?: string;
	pageTitle?: string;
	isLoading: boolean;
	hasPopups: boolean;
	cookiesAccepted: boolean;
	scrollPosition: number;
	pageHeight: number;
}

export interface DiscoveryStats {
	totalUrlsDiscovered: number;
	sailboatUrlsIdentified: number;
	listingPagesFound: number;
	detailPagesFound: number;
	duplicatesAvoided: number;
	urlsProcessed: number;
	urlsRemaining: number;
	currentDepth: number;
	maxDepth: number;
}

export interface ProgressHistoryItem {
	timestamp: Date;
	item: string;
	url: string;
}

export interface ScraperState {
	scrapers: ScraperConfiguration[];
	currentScraper: ScraperConfiguration | null;
	loading: boolean;
	error: string | null;
	totalCount: number;
	page: number;
	totalPages: number;
	pageSize: number;
	activeProgress: Map<string, ScraperProgress>;
	detailedProgress: Map<number, DetailedScraperProgress>;
	progressHistory: ProgressHistoryItem[];
}

const initialState: ScraperState = {
	scrapers: [],
	currentScraper: null,
	loading: false,
	error: null,
	totalCount: 0,
	page: 1,
	totalPages: 1,
	pageSize: 50,
	activeProgress: new Map(),
	detailedProgress: new Map(),
	progressHistory: []
};

// Track active run group memberships for SignalR reconnection
const activeRunGroups = new Set<number>();

function createScraperStore() {
	let state = $state<ScraperState>(initialState);
	let loadScrapersAbortController: AbortController | null = null;
	// Track the SignalR handler so reset() can detach it. Without this, the
	// previous user's handler stays bound to the (process-wide) scraper
	// connection and accumulates on every login → logout cycle.
	let scraperStatusHandler: ((scraperId: number, status: ScraperConfiguration['status']) => void) | null = null;

	function updateScraperStatus(scraperId: string, status: ScraperConfiguration['status']): void {
		const id = parseInt(scraperId, 10);
		state.scrapers = state.scrapers.map(s => (s.id === id ? { ...s, status } : s));
		if (state.currentScraper?.id === id) {
			state.currentScraper = { ...state.currentScraper, status };
		}
	}

	function updateScraperResults(scraperId: string, result: ScraperRunResult): void {
		const id = parseInt(scraperId, 10);
		state.scrapers = state.scrapers.map(s => {
			if (s.id === id) {
				const itemsScrapedDelta = (result.itemsAdded || 0) + (result.itemsUpdated || 0);
				return {
					...s,
					status: result.success ? 'Idle' : 'Error',
					totalItemsScraped: (s.totalItemsScraped || 0) + itemsScrapedDelta,
					successfulRuns: result.success ? (s.successfulRuns || 0) + 1 : s.successfulRuns,
					failedRuns: result.success ? s.failedRuns : (s.failedRuns || 0) + 1,
					lastRun: new Date().toISOString()
				};
			}
			return s;
		});

		if (state.currentScraper?.id === id) {
			const updatedScraper = state.scrapers.find(s => s.id === id);
			if (updatedScraper) {
				state.currentScraper = updatedScraper;
			}
		}
	}

	function updateScraperProgress(runId: string, progress: Partial<ScraperProgress>): void {
		if (!runId) return;

		const existing = state.activeProgress.get(runId) || {
			runId,
			scraperId: '',
			scraperName: '',
			stage: 'Starting',
			itemsScraped: 0,
			currentUrl: '',
			progress: 0,
			startTime: new Date(),
			lastUpdate: new Date()
		};

		const updated: ScraperProgress = {
			...existing,
			...progress,
			lastUpdate: new Date()
		};

		const newProgress = new Map(state.activeProgress);
		newProgress.set(runId, updated);
		state.activeProgress = newProgress;

		if (progress.currentUrl && progress.itemsScraped) {
			const historyItem: ProgressHistoryItem = {
				timestamp: new Date(),
				item: `Item #${progress.itemsScraped}`,
				url: progress.currentUrl
			};
			state.progressHistory = [historyItem, ...state.progressHistory.slice(0, 49)];
		}
	}

	function clearScraperProgress(runId: string): void {
		if (!runId) return;
		const newProgress = new Map(state.activeProgress);
		newProgress.delete(runId);
		state.activeProgress = newProgress;
	}

	function clearAllProgress(): void {
		state.activeProgress = new Map();
		state.detailedProgress = new Map();
		state.progressHistory = [];
	}

	function updateDetailedProgress(progress: DetailedScraperProgress): void {
		if (!progress || !progress.runId) return;

		const newDetailedProgress = new Map(state.detailedProgress);
		newDetailedProgress.set(progress.runId, progress);
		state.detailedProgress = newDetailedProgress;

		// Dual-write to legacy `activeProgress` so legacy consumers see the run.
		const legacyProgress: ScraperProgress = {
			runId: String(progress.runId),
			scraperId: String(progress.scraperId),
			scraperName: progress.scraperName,
			stage: progress.phaseDisplayName || progress.phase,
			itemsScraped: progress.itemsProcessed,
			currentUrl: progress.currentUrl || '',
			progress: progress.progressPercentage,
			startTime: progress.startedAt ? new Date(progress.startedAt) : new Date(),
			lastUpdate: new Date()
		};
		const newActiveProgress = new Map(state.activeProgress);
		newActiveProgress.set(String(progress.runId), legacyProgress);
		state.activeProgress = newActiveProgress;

		if (progress.currentUrl || progress.currentAction) {
			const historyItem: ProgressHistoryItem = {
				timestamp: new Date(),
				item: progress.currentAction || `${progress.phase}: ${progress.subPhase || 'processing'}`,
				url: progress.currentUrl || ''
			};
			state.progressHistory = [historyItem, ...state.progressHistory.slice(0, 99)];
		}
	}

	function getDetailedProgress(runId: number): DetailedScraperProgress | undefined {
		return state.detailedProgress.get(runId);
	}

	function clearDetailedProgress(runId: number): void {
		const newDetailedProgress = new Map(state.detailedProgress);
		newDetailedProgress.delete(runId);
		state.detailedProgress = newDetailedProgress;
	}

	return {
		get scrapers() { return state.scrapers; },
		get currentScraper() { return state.currentScraper; },
		get loading() { return state.loading; },
		get error() { return state.error; },
		get totalCount() { return state.totalCount; },
		get page() { return state.page; },
		get totalPages() { return state.totalPages; },
		get pageSize() { return state.pageSize; },
		get activeProgress() { return state.activeProgress; },
		get detailedProgress() { return state.detailedProgress; },
		get progressHistory() { return state.progressHistory; },
		get activeScrapers(): ScraperProgress[] {
			return Array.from(state.activeProgress.values());
		},
		get activeDetailedScrapers(): DetailedScraperProgress[] {
			return Array.from(state.detailedProgress.values());
		},

		updateDetailedProgress,
		getDetailedProgress,
		clearDetailedProgress,

		async loadScrapers(params?: { page?: number; pageSize?: number }): Promise<void> {
			if (loadScrapersAbortController) loadScrapersAbortController.abort();
			loadScrapersAbortController = new AbortController();
			const { signal } = loadScrapersAbortController;

			state.loading = true;
			state.error = null;

			try {
				const paged = await apiService.getPaged<ScraperConfiguration>('/api/scrapers', params, { signal });

				if (signal.aborted) return;

				state.scrapers = paged.items ?? [];
				state.totalCount = paged.totalCount ?? 0;
				state.page = paged.page ?? 1;
				state.totalPages = paged.totalPages ?? 1;
				state.pageSize = paged.pageSize ?? 50;
			} catch (error) {
				if (error instanceof DOMException && error.name === 'AbortError') return;
				log.error('Error loading scrapers', error);
				state.error = 'Network error occurred';
			} finally {
				if (!signal.aborted) state.loading = false;
			}
		},

		async loadScraper(id: number): Promise<void> {
			state.loading = true;
			state.error = null;

			try {
				const response = await apiService.get(`/api/scrapers/${id}`, {
					headers: apiService.getAuthHeaders()
				});

				const scraperData = extractResponseData<ScraperConfiguration>(response);
				if (scraperData) {
					state.currentScraper = scraperData;
				} else {
					state.error = response.error || 'Failed to load scraper';
				}
			} catch (error) {
				log.error('Error loading scraper', error);
				state.error = 'Network error occurred';
			} finally {
				state.loading = false;
			}
		},

		async createScraper(data: CreateScraperRequest): Promise<boolean> {
			state.loading = true;
			state.error = null;

			try {
				const response = await apiService.post<ScraperConfiguration>('/api/scrapers', data, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success && response.data) {
					state.scrapers = [...state.scrapers, response.data];
					return true;
				}
				state.error = response.error || 'Failed to create scraper';
				return false;
			} catch (error) {
				log.error('Error creating scraper', error);
				state.error = 'Network error occurred';
				return false;
			} finally {
				state.loading = false;
			}
		},

		async updateScraper(id: number, data: UpdateScraperRequest): Promise<boolean> {
			state.loading = true;
			state.error = null;

			try {
				const response = await apiService.put<ScraperConfiguration>(`/api/scrapers/${id}`, data, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success && response.data) {
					const updated = response.data;
					state.scrapers = state.scrapers.map(s => (s.id === id ? updated : s));
					state.currentScraper =
						state.currentScraper?.id === id ? updated : state.currentScraper;
					return true;
				}
				state.error = response.error || 'Failed to update scraper';
				return false;
			} catch (error) {
				log.error('Error updating scraper', error, { id });
				state.error = 'Network error occurred';
				return false;
			} finally {
				state.loading = false;
			}
		},

		async deleteScraper(id: number): Promise<boolean> {
			state.loading = true;
			state.error = null;

			try {
				const response = await apiService.delete(`/api/scrapers/${id}`, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success) {
					state.scrapers = state.scrapers.filter(s => s.id !== id);
					state.currentScraper = state.currentScraper?.id === id ? null : state.currentScraper;
					return true;
				}
				state.error = response.error || 'Failed to delete scraper';
				return false;
			} catch (error) {
				log.error('Error deleting scraper', error);
				state.error = 'Network error occurred';
				return false;
			} finally {
				state.loading = false;
			}
		},

		async runScraper(id: number, options?: ScraperRunOptions): Promise<ScraperRunResult | null> {
			try {
				updateScraperStatus(id.toString(), 'Running');

				const response = await apiService.post(
					`/api/scrapers/${id}/run`,
					options ? { options } : null,
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					const result = response.data as ScraperRunResult;
					// Don't reset to Idle — the 200 means the async job was accepted,
					// not completed. Leave as Running; SignalR will push the real status.
					updateScraperResults(id.toString(), result);
					return result;
				}
				updateScraperStatus(id.toString(), 'Error');
				state.error = response.error || 'Failed to run scraper';
				return null;
			} catch (error) {
				log.error('Error running scraper', error);
				updateScraperStatus(id.toString(), 'Error');
				state.error = 'Network error occurred';
				return null;
			}
		},

		async toggleScraper(id: number, isActive: boolean): Promise<boolean> {
			try {
				const response = await apiService.post(
					`/api/scrapers/${id}/toggle`,
					{ isActive },
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					state.scrapers = state.scrapers.map(s => (s.id === id ? { ...s, isActive } : s));
					if (state.currentScraper?.id === id) {
						state.currentScraper = { ...state.currentScraper, isActive };
					}
					return true;
				}
				state.error = response.error || 'Failed to toggle scraper';
				return false;
			} catch (error) {
				log.error('Error toggling scraper', error);
				state.error = 'Network error occurred';
				return false;
			}
		},

		async loadScraperRuns(id: number, page = 1, limit = 50): Promise<ScraperRun[]> {
			try {
				const response = await apiService.get<{ items: ScraperRun[]; totalCount: number; page: number; pageSize: number }>(
					`/api/scrapers/${id}/runs?page=${page}&pageSize=${limit}`,
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success && response.data && Array.isArray(response.data.items)) {
					return response.data.items;
				}
				log.error('Failed to load scraper runs', response.error, { id });
				return [];
			} catch (error) {
				log.error('Error loading scraper runs', error, { id });
				return [];
			}
		},

		clearError(): void {
			state.error = null;
		},

		clearCurrentScraper(): void {
			state.currentScraper = null;
		},

		/**
		 * Reset all cached scraper data. Idempotent — safe to call when
		 * state is already empty (e.g. on logout).
		 */
		reset(): void {
			if (loadScrapersAbortController) {
				loadScrapersAbortController.abort();
				loadScrapersAbortController = null;
			}
			if (scraperStatusHandler && signalrService.scraperConnection) {
				signalrService.scraperConnection.off(
					'ReceiveScraperStatusUpdate',
					scraperStatusHandler
				);
			}
			scraperStatusHandler = null;
			state.scrapers = [];
			state.currentScraper = null;
			state.loading = false;
			state.error = null;
			state.activeProgress = new Map();
			state.detailedProgress = new Map();
			state.progressHistory = [];
			activeRunGroups.clear();
		},

		updateScraperStatus,
		updateScraperResults,
		updateScraperProgress,
		clearScraperProgress,
		clearAllProgress,

		initializeSignalR(): void {
			if (!signalrService.scraperConnection) return;
			// Idempotent: detach any previously-bound handler so re-init does not
			// stack duplicate handlers on the same connection.
			if (scraperStatusHandler) {
				signalrService.scraperConnection.off(
					'ReceiveScraperStatusUpdate',
					scraperStatusHandler
				);
			}
			scraperStatusHandler = (
				scraperId: number,
				status: ScraperConfiguration['status']
			) => {
				updateScraperStatus(scraperId.toString(), status);
			};
			signalrService.scraperConnection.on(
				'ReceiveScraperStatusUpdate',
				scraperStatusHandler
			);
		},

		// Helper getters for dashboard metrics
		get activeScrapersCount(): number {
			return state.scrapers.filter(
				s => s.status === 'Running' || s.status === 'running'
			).length;
		},

		get totalScrapersCount(): number {
			return state.scrapers.length;
		},

		get recentErrorsCount(): number {
			const yesterday = new Date();
			yesterday.setDate(yesterday.getDate() - 1);

			return state.scrapers.filter(
				s =>
					s.status === 'Error' ||
					s.status === 'error' ||
					(s.lastError && s.updatedAt > yesterday.toISOString())
			).length;
		},

		get totalItemsToday(): number {
			const today = new Date();
			today.setHours(0, 0, 0, 0);

			let totalItems = 0;
			state.scrapers.forEach(scraper => {
				if (scraper.scraperRuns) {
					scraper.scraperRuns.forEach(run => {
						const runDate = new Date(run.startTime);
						if (runDate >= today) {
							totalItems += run.itemsProcessed || 0;
						}
					});
				}
			});
			return totalItems;
		},

		async exportConfigurations(): Promise<string | null> {
			try {
				const response = await apiService.get('/api/scrapers/data/export/configurations', {
					headers: apiService.getAuthHeaders()
				});

				if (response.success && response.data) {
					return JSON.stringify(response.data, null, 2);
				}
				state.error = response.error || 'Failed to export configurations';
				return null;
			} catch (error) {
				log.error('Error exporting configurations', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async importConfigurations(jsonData: string): Promise<boolean> {
			try {
				const data = JSON.parse(jsonData);
				const response = await apiService.post(
					'/api/scrapers/data/import/configurations',
					data,
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					await this.loadScrapers();
					return true;
				}
				state.error = response.error || 'Failed to import configurations';
				return false;
			} catch (error) {
				log.error('Error importing configurations', error);
				state.error = 'Invalid JSON data or network error';
				return false;
			}
		},

		async exportRunsToExcel(): Promise<void> {
			try {
				const response = await apiService.get('/api/scrapers/data/export/runs/excel');

				if (response.success && response.data) {
					const blob =
						response.data instanceof Blob
							? response.data
							: new Blob([JSON.stringify(response.data)], {
									type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
								});
					const url = URL.createObjectURL(blob);
					const a = document.createElement('a');
					a.href = url;
					a.download = `scraper-runs-${new Date().toISOString().split('T')[0]}.xlsx`;
					document.body.appendChild(a);
					a.click();
					document.body.removeChild(a);
					URL.revokeObjectURL(url);
				} else {
					state.error = response.error || 'Failed to export runs to Excel';
				}
			} catch (error) {
				log.error('Error exporting runs to Excel', error);
				state.error = 'Network error occurred';
			}
		},

		async getTemplates(): Promise<ScraperTemplate[]> {
			try {
				const response = await apiService.get<ScraperTemplate[]>('/api/scrapers/data/templates', {
					headers: apiService.getAuthHeaders()
				});

				if (response.success && Array.isArray(response.data)) {
					return response.data;
				}
				log.error('Failed to load templates', response.error);
				return [];
			} catch (error) {
				log.error('Error loading templates', error);
				return [];
			}
		},

		async bulkOperation(
			scraperIds: number[],
			operation: 'start' | 'stop' | 'enable' | 'disable' | 'delete'
		): Promise<BulkOperationResult | null> {
			try {
				const response = await apiService.post(
					'/api/scrapers/bulk',
					{
						scraperConfigurationIds: scraperIds,
						operation: operation.charAt(0).toUpperCase() + operation.slice(1)
					},
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					await this.loadScrapers();
					return response.data as BulkOperationResult;
				}
				state.error = response.error || 'Failed to perform bulk operation';
				return null;
			} catch (error) {
				log.error('Error performing bulk operation', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async runAllScrapers(options?: ScraperRunOptions): Promise<BulkOperationResult | null> {
			try {
				const response = await apiService.runAllScrapers(options);

				if (response.success && response.data) {
					await this.loadScrapers();
					// Wire returns ScraperRunResult[]; aggregate into BulkOperationResult
					// shape so callers see a single bulk-style summary.
					const results = response.data;
					const successCount = results.filter((r) => r.success).length;
					const failedCount = results.length - successCount;
					return {
						success: failedCount === 0,
						message:
							failedCount === 0
								? `All ${results.length} scrapers ran successfully`
								: `${successCount} of ${results.length} scrapers succeeded`,
						affectedCount: successCount,
						failedCount,
						details: results.map((r) => ({
							scraperId: r.scraperConfigurationId,
							success: r.success,
							message: r.errorMessage
						}))
					};
				}
				state.error = response.error || 'Failed to run all scrapers';
				return null;
			} catch (error) {
				log.error('Error running all scrapers', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async autoDetectScraper(websiteUrl: string): Promise<ScraperConfiguration | null> {
			try {
				const response = await apiService.post(
					'/api/scrapers/auto-detect',
					{ websiteUrl },
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					const newScraper = extractResponseData<ScraperConfiguration>(response);
					if (newScraper && newScraper.id) {
						state.scrapers = [...state.scrapers, newScraper];
					}
					return newScraper;
				}
				state.error = response.error || 'Failed to auto-detect scraper';
				return null;
			} catch (error) {
				log.error('Error auto-detecting scraper', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async exploreWebsite(
			startingUrl: string,
			options?: ExploreWebsiteOptions
		): Promise<ExploreWebsiteResponse | null> {
			try {
				const requestData = { startingUrl, ...options };

				const response = await apiService.post('/api/scrapers/explore', requestData, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success) {
					return response.data as ExploreWebsiteResponse;
				}
				state.error = response.error || 'Failed to explore website';
				return null;
			} catch (error) {
				log.error('Error exploring website', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async startScraper(id: number): Promise<boolean> {
			try {
				updateScraperStatus(id.toString(), 'Running');

				const response = await apiService.post(
					`/api/scrapers/${id}/run`,
					{ options: {} },
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success) {
					const result = response.data as ScraperRunResult;
					updateScraperResults(id.toString(), result);
					return true;
				}
				updateScraperStatus(id.toString(), 'Error');
				state.error = response.error || 'Failed to start scraper';
				return false;
			} catch (error) {
				log.error('Error starting scraper', error);
				updateScraperStatus(id.toString(), 'Error');
				state.error = 'Network error occurred';
				return false;
			}
		},

		async stopScraper(id: number): Promise<boolean> {
			try {
				const stopResponse = await apiService.post(
					`/api/scrapers/admin/scrapers/${id}/stop`
				);

				if (stopResponse.success) {
					updateScraperStatus(id.toString(), 'Idle');
					state.scrapers = state.scrapers.map(s =>
						s.id === id ? { ...s, status: 'Idle', isActive: false } : s
					);
					if (state.currentScraper?.id === id) {
						state.currentScraper = {
							...state.currentScraper,
							status: 'Idle',
							isActive: false
						};
					}
					return true;
				}
				state.error = stopResponse.error || 'Failed to stop scraper';
				return false;
			} catch (error) {
				log.error('Error stopping scraper', error);
				state.error = 'Network error occurred';
				return false;
			}
		},

		async joinRunGroup(runId: number): Promise<void> {
			const conn = signalrService.scraperConnection;
			if (!conn) return;

			activeRunGroups.add(runId);

			// Wait up to 3s for connection to establish
			for (let i = 0; i < 30 && (conn.state as string) !== 'Connected'; i++) {
				await new Promise(r => setTimeout(r, 100));
			}

			if ((conn.state as string) === 'Connected') {
				try {
					await conn.invoke(ScraperHubMethods.JoinRunGroup, runId);
					log.info(`Joined SignalR run group for run ${runId}`);
				} catch (err) {
					log.error(`Failed to join run group ${runId}:`, err);
				}
			} else {
				log.warn(
					`Cannot join run group ${runId}: connection state is ${conn.state}, will re-join on connect`
				);
			}
		},

		async leaveRunGroup(runId: number): Promise<void> {
			activeRunGroups.delete(runId);

			const conn = signalrService.scraperConnection;
			if (conn?.state === 'Connected') {
				try {
					await conn.invoke(ScraperHubMethods.LeaveRunGroup, runId);
					log.info(`Left SignalR run group for run ${runId}`);
				} catch (err) {
					log.error(`Failed to leave run group ${runId}:`, err);
				}
			}
		},

		// Load active runs from API - used to recover state after page refresh
		async loadActiveRuns(): Promise<void> {
			try {
				const response = await apiService.get('/api/scrapers/active-runs', {
					headers: apiService.getAuthHeaders()
				});

				if (response.success && response.data) {
					const runs = (Array.isArray(response.data) ? response.data : []) as ActiveRunInfo[];
					for (const run of runs) {
						updateDetailedProgress({
							runId: run.runId || 0,
							scraperId: run.scraperId || 0,
							scraperName: run.scraperName || `Scraper ${run.scraperId}`,
							timestamp: new Date().toISOString(),
							phase: run.stage || 'Running',
							phaseDisplayName: run.stage || 'Running',
							subPhase: '',
							progressPercentage: run.progress || 0,
							phaseProgress: 0,
							itemsFound: 0,
							itemsProcessed: run.itemsScraped || 0,
							itemsSuccessful: 0,
							itemsFailed: 0,
							totalItems: 0,
							currentUrl: run.currentUrl || '',
							currentAction: '',
							phaseElapsedMs: 0,
							totalElapsedMs: 0,
							averageQualityScore: 0,
							extractionConfidence: 0,
							pagesLoaded: 0,
							bytesDownloaded: 0,
							requestsMade: 0,
							errorsEncountered: 0,
							startedAt: run.startTime || new Date().toISOString(),
							estimatedTimeRemaining: null,
							pagesProcessed: 0,
							totalPages: 0,
							status: 'Running',
							pythonService: true
						});
					}
				}
			} catch (error) {
				log.error('Error loading active runs (background recovery)', error);
				// Don't set error state - this is a background recovery operation
			}
		},

		async testScraper(id: number, testUrl?: string): Promise<ScraperTestResult | null> {
			const { data, error } = await scraperValidationService.testScraper(id, testUrl);
			if (error) state.error = error;
			return data;
		},

		async validateConfiguration(
			request: ValidateConfigurationRequest
		): Promise<ValidateConfigurationResponse | null> {
			const { data, error } = await scraperValidationService.validateConfiguration(request);
			if (error) state.error = error;
			return data;
		},

		async validatePythonConfiguration(
			configData: Record<string, unknown>
		): Promise<PythonValidationResult | null> {
			const { data, error } =
				await scraperValidationService.validatePythonConfiguration(configData);
			if (error) state.error = error;
			return data;
		},

		get statistics(): ScraperStatisticsExtended | null {
			return scraperMetricsStore.statistics;
		},

		loadScraperStatistics(id: number, days = 30) {
			return scraperMetricsStore.loadScraperStatistics(id, days);
		},

		async getPerformanceMetrics(
			id: number,
			days: number = 30
		): Promise<ScraperPerformanceMetrics | null> {
			scraperMetricsStore.clearError();
			const result = await scraperMetricsStore.getPerformanceMetrics(id, days);
			if (scraperMetricsStore.error) state.error = scraperMetricsStore.error;
			return result;
		},

		async getPerformanceTrends(
			scraperIds: number[],
			days: number = 30
		): Promise<PerformanceTrendsResponse | null> {
			scraperMetricsStore.clearError();
			const result = await scraperMetricsStore.getPerformanceTrends(scraperIds, days);
			if (scraperMetricsStore.error) state.error = scraperMetricsStore.error;
			return result;
		},

		async getScraperHealth(id: number): Promise<ScraperHealthResponse | null> {
			scraperMetricsStore.clearError();
			const result = await scraperMetricsStore.getScraperHealth(id);
			if (scraperMetricsStore.error) state.error = scraperMetricsStore.error;
			return result;
		},

		exportPerformanceToPdf(): Promise<void> {
			return scraperMetricsStore.exportPerformanceToPdf();
		}
	};
}

export const scraperStore = createScraperStore();
