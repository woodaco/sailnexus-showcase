import { apiService } from '$lib/services/apiService';
import { logger } from '$lib/utils/logger';
import type { ScraperStatistics, ScraperPerformanceMetrics } from '$lib/types/scraper';

const log = logger.scoped('ScraperMetricsStore');

// Extended ScraperStatistics for store (includes additional fields from backend)
export interface ScraperStatisticsExtended extends ScraperStatistics {
	totalItemsAdded?: number;
	totalItemsUpdated?: number;
	totalRunTime?: {
		totalMinutes: number;
		totalSeconds: number;
		totalMilliseconds: number;
	};
}

export interface PerformanceTrendsResponse {
	scraperTrends: ScraperTrendData[];
	aggregateTrends: AggregateTrendData;
}

export interface ScraperTrendData {
	scraperId: number;
	scraperName: string;
	dataPoints: TrendDataPoint[];
}

export interface TrendDataPoint {
	date: string;
	successRate: number;
	itemsScraped: number;
	averageRunTime: number;
	errorCount: number;
}

export interface AggregateTrendData {
	totalItems: number;
	averageSuccessRate: number;
	totalErrors: number;
	periodStart: string;
	periodEnd: string;
}

// Scraper health response
export interface ScraperHealthResponse {
	scraperId: number;
	scraperName: string;
	status: 'healthy' | 'degraded' | 'unhealthy' | 'unknown';
	lastSuccessfulRun?: string;
	consecutiveFailures: number;
	errorRate: number;
	issues: HealthIssue[];
	recommendations: string[];
}

export interface HealthIssue {
	type: string;
	severity: 'low' | 'medium' | 'high' | 'critical';
	message: string;
	occurredAt: string;
}

interface MetricsState {
	statistics: ScraperStatisticsExtended | null;
	error: string | null;
}

function createScraperMetricsStore() {
	const state = $state<MetricsState>({
		statistics: null,
		error: null
	});

	return {
		get statistics() {
			return state.statistics;
		},
		get error() {
			return state.error;
		},

		clearError(): void {
			state.error = null;
		},

		reset(): void {
			state.statistics = null;
			state.error = null;
		},

		async loadScraperStatistics(
			id: number,
			days = 30
		): Promise<ScraperStatisticsExtended | null> {
			try {
				const response = await apiService.get<ScraperStatisticsExtended>(
					`/api/scrapers/${id}/statistics?days=${days}`,
					{ headers: apiService.getAuthHeaders() }
				);

				if (response.success && response.data) {
					state.statistics = response.data;
					return response.data;
				}
				log.error('Failed to load scraper statistics', response.error, { id });
				return null;
			} catch (error) {
				log.error('Error loading scraper statistics', error, { id });
				return null;
			}
		},

		async getPerformanceMetrics(
			id: number,
			days: number = 30
		): Promise<ScraperPerformanceMetrics | null> {
			try {
				const response = await apiService.get(`/api/scrapers/${id}/metrics?days=${days}`, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success) {
					return response.data as ScraperPerformanceMetrics;
				}
				state.error = response.error || 'Failed to get performance metrics';
				return null;
			} catch (error) {
				log.error('Error getting performance metrics', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async getPerformanceTrends(
			scraperIds: number[],
			days: number = 30
		): Promise<PerformanceTrendsResponse | null> {
			try {
				const response = await apiService.post(
					'/api/scrapers/performance/trends',
					{
						scraperIds,
						days
					},
					{
						headers: apiService.getAuthHeaders()
					}
				);

				if (response.success) {
					return response.data as PerformanceTrendsResponse;
				}
				state.error = response.error || 'Failed to load performance trends';
				return null;
			} catch (error) {
				log.error('Error loading performance trends', error);
				state.error = 'Network error occurred';
				return null;
			}
		},

		async getScraperHealth(id: number): Promise<ScraperHealthResponse | null> {
			try {
				const response = await apiService.get(`/api/scrapers/${id}/health`, {
					headers: apiService.getAuthHeaders()
				});

				if (response.success) {
					return response.data as ScraperHealthResponse;
				}
				state.error = response.error || 'Failed to get scraper health';
				return null;
			} catch (error) {
				log.error('Error getting scraper health', error, { id });
				state.error = 'Network error occurred';
				return null;
			}
		},

		async exportPerformanceToPdf(): Promise<void> {
			try {
				const response = await apiService.get('/api/scrapers/data/export/performance/pdf');

				if (response.success && response.data) {
					const blob =
						response.data instanceof Blob
							? response.data
							: new Blob([JSON.stringify(response.data)], { type: 'application/pdf' });
					const url = URL.createObjectURL(blob);
					const a = document.createElement('a');
					a.href = url;
					a.download = `scraper-performance-${new Date().toISOString().split('T')[0]}.pdf`;
					document.body.appendChild(a);
					a.click();
					document.body.removeChild(a);
					URL.revokeObjectURL(url);
				} else {
					state.error = response.error || 'Failed to export performance to PDF';
				}
			} catch (error) {
				log.error('Error exporting performance to PDF', error);
				state.error = 'Network error occurred';
			}
		}
	};
}

export const scraperMetricsStore = createScraperMetricsStore();
