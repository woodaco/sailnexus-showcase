/**
 * LLM Usage tracking types for cost analytics and monitoring
 */

/**
 * Individual usage record for an LLM API call
 */
export interface LlmUsageRecord {
	id: number;
	providerId: number;
	providerName?: string;
	providerType?: string;
	modelId: string;
	operationType: string;
	promptTokens: number;
	completionTokens: number;
	totalTokens: number;
	inputCost: number;
	outputCost: number;
	totalCost: number;
	durationMs: number;
	success: boolean;
	errorMessage?: string;
	requestId?: string;
	userId?: number;
	inputCostPer1kAtTime?: number;
	outputCostPer1kAtTime?: number;
	createdAt: string;
}

/**
 * Summary statistics for usage data
 */
export interface UsageSummary {
	totalRequests: number;
	successfulRequests: number;
	failedRequests: number;
	successRate: number;
	totalPromptTokens: number;
	totalCompletionTokens: number;
	totalTokens: number;
	totalInputCost: number;
	totalOutputCost: number;
	totalCost: number;
	averageDurationMs: number;
	averageCostPerRequest: number;
}

/**
 * Usage summary grouped by provider
 */
export interface ProviderUsageSummary extends UsageSummary {
	providerId: number;
	providerName: string;
	providerType: string;
}

/**
 * Usage summary grouped by model
 */
export interface ModelUsageSummary extends UsageSummary {
	providerId: number;
	providerName: string;
	modelId: string;
}

/**
 * Daily aggregated usage data for trend charts
 */
export interface DailyUsage {
	date: string;
	requests: number;
	successfulRequests: number;
	failedRequests: number;
	promptTokens: number;
	completionTokens: number;
	totalTokens: number;
	inputCost: number;
	outputCost: number;
	totalCost: number;
}

/**
 * Complete usage analytics response from the API
 */
export interface UsageAnalyticsResponse {
	summary: UsageSummary;
	byProvider: ProviderUsageSummary[];
	byModel: ModelUsageSummary[];
	dailyUsage: DailyUsage[];
	startDate: string;
	endDate: string;
}

/**
 * Query parameters for usage analytics endpoint
 */
export interface UsageQueryParams {
	startDate?: string;
	endDate?: string;
	providerId?: number;
	modelId?: string;
	operationType?: string;
}

/**
 * Token distribution by provider (for pie charts)
 */
export interface TokenDistribution {
	providerId: number;
	providerName: string;
	providerType: string;
	promptTokens: number;
	completionTokens: number;
	totalTokens: number;
	percentage: number;
}

/**
 * Cost distribution by provider (for pie charts)
 */
export interface CostDistribution {
	providerId: number;
	providerName: string;
	providerType: string;
	inputCost: number;
	outputCost: number;
	totalCost: number;
	percentage: number;
}

/**
 * Helper to format currency values
 */
export function formatCurrency(value: number, decimals: number = 4): string {
	if (value === 0) return '$0.00';
	if (value < 0.01) return `$${value.toFixed(decimals)}`;
	if (value < 1) return `$${value.toFixed(4)}`;
	return `$${value.toFixed(2)}`;
}

/**
 * Helper to format large numbers with K/M suffixes
 */
export function formatTokenCount(value: number): string {
	if (value >= 1_000_000) return `${(value / 1_000_000).toFixed(1)}M`;
	if (value >= 1_000) return `${(value / 1_000).toFixed(1)}K`;
	return value.toLocaleString();
}

/**
 * Date range presets for quick selection
 */
export const DATE_RANGE_PRESETS = {
	'7d': { label: 'Last 7 days', days: 7 },
	'30d': { label: 'Last 30 days', days: 30 },
	'90d': { label: 'Last 90 days', days: 90 },
	'year': { label: 'This year', days: 365 }
} as const;

export type DateRangePreset = keyof typeof DATE_RANGE_PRESETS;

/**
 * Get date range from preset
 */
export function getDateRangeFromPreset(preset: DateRangePreset): { startDate: string; endDate: string } {
	const endDate = new Date();
	const startDate = new Date();
	startDate.setDate(endDate.getDate() - DATE_RANGE_PRESETS[preset].days);

	return {
		startDate: startDate.toISOString().split('T')[0],
		endDate: endDate.toISOString().split('T')[0]
	};
}
